using System.Runtime.CompilerServices;
using System.Text.Json;
using MGH.Core.Domain.Entities;
using MGH.Core.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MGH.Core.Infrastructure.Persistence.EF.Interceptors;

public class OutboxEntityInterceptor : SaveChangesInterceptor
{
    private readonly ConditionalWeakTable<DbContext, PendingOutbox> _pending = new();

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        AddOutboxMessages(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        AddOutboxMessages(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        Complete(eventData.Context);
        return base.SavedChanges(eventData, result);
    }

    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        Complete(eventData.Context);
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

    private void AddOutboxMessages(DbContext? context)
    {
        if (context is null || _pending.TryGetValue(context, out _))
            return;

        var aggregates = context.ChangeTracker.Entries<AggregateRoot<Guid>>()
            .Select(entry => entry.Entity)
            .Where(aggregate => aggregate.DomainEvents.Count > 0)
            .ToList();
        if (aggregates.Count == 0)
            return;

        var messages = aggregates.SelectMany(aggregate => aggregate.DomainEvents.Select(domainEvent => new OutboxMessage
        {
            Id = Guid.NewGuid(),
            Type = domainEvent.GetType().FullName!,
            Payload = JsonSerializer.Serialize(domainEvent, domainEvent.GetType()),
            OccurredOn = domainEvent.OccurredOn
        })).ToList();

        context.Set<OutboxMessage>().AddRange(messages);
        _pending.Add(context, new PendingOutbox(aggregates, messages));
    }

    private void Complete(DbContext? context)
    {
        if (context is null || !_pending.TryGetValue(context, out var pending))
            return;

        foreach (var aggregate in pending.Aggregates)
            aggregate.ClearDomainEvents();
        _pending.Remove(context);
    }

    private void Discard(DbContext? context)
    {
        if (context is null || !_pending.TryGetValue(context, out var pending))
            return;

        foreach (var message in pending.Messages)
            context.Entry(message).State = EntityState.Detached;
        _pending.Remove(context);
    }

    private sealed record PendingOutbox(List<AggregateRoot<Guid>> Aggregates, List<OutboxMessage> Messages);
}
