using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using MGH.Core.Infrastructure.Persistence.Entities;
using MGH.Core.Infrastructure.Public;

namespace MGH.Core.Infrastructure.Persistence.EF.Interceptors;

public class AuditEntityInterceptor(IDateTime dateTime, IHttpContextAccessor httpContextAccessor)
    : SaveChangesInterceptor
{
    private readonly ConditionalWeakTable<DbContext, List<AuditLog>> _pending = new();

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        AddAuditLogs(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        AddAuditLogs(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        if (eventData.Context is not null)
            _pending.Remove(eventData.Context);
        return base.SavedChanges(eventData, result);
    }

    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
            _pending.Remove(eventData.Context);
        return base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        Discard(eventData.Context);
        base.SaveChangesFailed(eventData);
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        Discard(eventData.Context);
        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    private void Discard(DbContext? context)
    {
        if (context is null || !_pending.TryGetValue(context, out var logs))
            return;

        foreach (var log in logs)
            context.Entry(log).State = EntityState.Detached;
        _pending.Remove(context);
    }

    private void AddAuditLogs(DbContext? context)
    {
        if (context is null || _pending.TryGetValue(context, out _))
            return;

        var auditLogs = new List<AuditLog>();
        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.Entity is AuditLog || entry.State is EntityState.Detached or EntityState.Unchanged)
                continue;

            var auditLog = new AuditLog
            {
                Id = Guid.NewGuid(),
                TableName = entry.Entity.GetType().Name,
                Action = entry.State.ToString(),
                Username = httpContextAccessor.HttpContext?.User?.Identity?.Name ?? string.Empty,
                Timestamp = dateTime.UtcNow
            };

            if (entry.State == EntityState.Modified)
            {
                auditLog.BeforeData = JsonSerializer.Serialize(entry.OriginalValues.Properties.ToDictionary(
                    property => property.Name, property => entry.OriginalValues[property]?.ToString()));
                auditLog.AfterData = JsonSerializer.Serialize(entry.CurrentValues.Properties.ToDictionary(
                    property => property.Name, property => entry.CurrentValues[property]?.ToString()));
            }
            else if (entry.State == EntityState.Added)
            {
                auditLog.AfterData = JsonSerializer.Serialize(entry.CurrentValues.Properties.ToDictionary(
                    property => property.Name, property => entry.CurrentValues[property]?.ToString()));
            }
            else if (entry.State == EntityState.Deleted)
            {
                auditLog.BeforeData = JsonSerializer.Serialize(entry.OriginalValues.Properties.ToDictionary(
                    property => property.Name, property => entry.OriginalValues[property]?.ToString()));
            }

            auditLogs.Add(auditLog);
        }

        context.AddRange(auditLogs);
        if (auditLogs.Count > 0)
            _pending.Add(context, auditLogs);
    }
}
