using MGH.Core.Domain.Abstractions.Events;
using System.Text.Json.Serialization;

namespace MGH.Core.Domain.Events;

public class IntegrationEvent<TAggregateId> : IIntegrationEvent, IEventMetadataHydration
{
    protected IntegrationEvent()
    {
        Id = Guid.NewGuid();
        OccurredOn = DateTime.UtcNow;
    }

    protected IntegrationEvent(TAggregateId aggregateId) : this()
    {
        AggregateId = aggregateId ?? throw new ArgumentNullException(nameof(aggregateId));
    }

    [JsonInclude]
    public Guid Id { get; private set; }
    [JsonInclude]
    public long EventOrder { get; internal set; }
    [JsonInclude]
    public DateTime OccurredOn { get; private set; }
    public string EventType => GetType().Name;
    [JsonInclude]
    public TAggregateId AggregateId { get; protected set; } = default!;

    void IEventMetadataHydration.RestoreMetadata(Guid id, DateTime occurredOn, long eventOrder)
    {
        if (id == Guid.Empty) throw new ArgumentException("Event ID cannot be empty.", nameof(id));
        if (occurredOn == default) throw new ArgumentException("Occurrence time is required.", nameof(occurredOn));
        if (eventOrder < 0) throw new ArgumentOutOfRangeException(nameof(eventOrder));
        Id = id;
        OccurredOn = occurredOn;
        EventOrder = eventOrder;
    }
}
