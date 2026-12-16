using MGH.Core.Domain.Abstractions.Events;

namespace MGH.Core.Domain.Events;

public class DomainEvent<TAggregateId> : IDomainEvent
{
    protected DomainEvent()
    {
        Id = Guid.NewGuid();
        OccurredOn = DateTime.UtcNow;
    }

    protected DomainEvent(TAggregateId aggregateId) : this()
    {
        AggregateId = aggregateId ?? throw new ArgumentNullException(nameof(aggregateId));
    }


    public Guid Id { get; }
    public long EventOrder { get; internal set; }
    public DateTime OccurredOn { get; }
    public TAggregateId AggregateId { get; protected set; } = default!;
}
