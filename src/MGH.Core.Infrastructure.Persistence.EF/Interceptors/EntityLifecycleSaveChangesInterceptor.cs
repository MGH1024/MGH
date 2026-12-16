using System.Runtime.CompilerServices;
using MGH.Core.Infrastructure.Persistence.EF.Events;
using MGH.Core.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;

namespace MGH.Core.Infrastructure.Persistence.EF.Interceptors;

public sealed class EntityLifecycleSaveChangesInterceptor(
    IEntityLifecycleDispatcher dispatcher,
    ILogger<EntityLifecycleSaveChangesInterceptor> logger) : SaveChangesInterceptor
{
    private readonly ConditionalWeakTable<DbContext, List<EntityLifecycleChange>> _pending = new();

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Capture(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Capture(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        if (Take(eventData.Context) is { } changes)
        {
            try { dispatcher.Dispatch(changes); }
            catch (Exception exception) { logger.LogError(exception, "Entity lifecycle dispatch failed after save."); }
        }
        return base.SavedChanges(eventData, result);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        if (Take(eventData.Context) is { } changes)
        {
            try { await dispatcher.DispatchAsync(changes, CancellationToken.None); }
            catch (Exception exception) { logger.LogError(exception, "Entity lifecycle dispatch failed after save."); }
        }
        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        Take(eventData.Context);
        base.SaveChangesFailed(eventData);
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        Take(eventData.Context);
        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    public override void SaveChangesCanceled(DbContextEventData eventData)
    {
        Take(eventData.Context);
        base.SaveChangesCanceled(eventData);
    }

    public override Task SaveChangesCanceledAsync(DbContextEventData eventData, CancellationToken cancellationToken = default)
    {
        Take(eventData.Context);
        return base.SaveChangesCanceledAsync(eventData, cancellationToken);
    }

    private void Capture(DbContext? context)
    {
        if (context is null || _pending.TryGetValue(context, out _))
            return;

        context.ChangeTracker.DetectChanges();
        var changes = context.ChangeTracker.Entries()
            .Where(entry => entry.Entity is not OutboxMessage and not AuditLog && !entry.Metadata.IsOwned())
            .Select(entry => new { entry.Entity, entry.Metadata.ClrType, entry.State })
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Select(entry => new EntityLifecycleChange(
                entry.Entity,
                entry.ClrType,
                entry.State switch
                {
                    EntityState.Added => EntityChangeKind.Created,
                    EntityState.Modified => EntityChangeKind.Updated,
                    _ => EntityChangeKind.Deleted
                }))
            .ToList();

        if (changes.Count > 0)
            _pending.Add(context, changes);
    }

    private List<EntityLifecycleChange>? Take(DbContext? context)
    {
        if (context is null || !_pending.TryGetValue(context, out var changes))
            return null;

        _pending.Remove(context);
        return changes;
    }
}
