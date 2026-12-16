using System.Runtime.CompilerServices;
using MGH.Core.Domain.Abstractions.Entities;
using MGH.Core.Infrastructure.Caching.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;

namespace MGH.Core.Infrastructure.Persistence.EF.Interceptors;

public class RemoveCacheInterceptor(ICachingService<IEntityType> cachingService) : SaveChangesInterceptor
{
    private readonly ConditionalWeakTable<DbContext, PendingInvalidation> _pending = new();

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Collect(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Collect(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        Invalidate(eventData.Context);
        return base.SavedChanges(eventData, result);
    }

    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        Invalidate(eventData.Context);
        return base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        if (eventData.Context is not null)
            _pending.Remove(eventData.Context);
        base.SaveChangesFailed(eventData);
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
            _pending.Remove(eventData.Context);
        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    private void Collect(DbContext? context)
    {
        if (context is null)
            return;

        var pending = new PendingInvalidation();
        foreach (var entry in context.ChangeTracker.Entries<IEntity>())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                continue;

            var entityType = entry.Metadata;
            pending.Patterns.Add($"GetList_{entityType.ClrType.Name}");
            if (entry.State == EntityState.Added)
                pending.Added.Add((entityType, entry.Entity));
            else
                pending.Keys.Add(GenerateSpecificKey(entityType, entry));
        }

        _pending.Remove(context);
        _pending.Add(context, pending);
    }

    private void Invalidate(DbContext? context)
    {
        if (context is null || !_pending.TryGetValue(context, out var pending))
            return;

        _pending.Remove(context);
        foreach (var (entityType, entity) in pending.Added)
            pending.Keys.Add(GenerateSpecificKey(entityType, context.Entry(entity)));
        foreach (var key in pending.Keys)
            cachingService.Remove(key);
        foreach (var pattern in pending.Patterns)
            cachingService.RemoveByPattern(pattern);
    }

    private static string GenerateSpecificKey(IEntityType entityType, EntityEntry entry)
    {
        var key = entityType.FindPrimaryKey();
        if (key is null)
            return entityType.ClrType.Name;

        var values = key.Properties.Select(property => entry.Property(property.Name).CurrentValue).ToArray();
        return $"{entityType.ClrType.Name}_Id:{string.Join("_", values)}";
    }

    private sealed class PendingInvalidation
    {
        public HashSet<string> Keys { get; } = [];
        public HashSet<string> Patterns { get; } = [];
        public List<(IEntityType EntityType, IEntity Entity)> Added { get; } = [];
    }
}
