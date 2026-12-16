using MGH.Core.Domain.Events;
using MGH.Core.Domain.Entities.Base;
using MGH.Core.Domain.Abstractions.Events;
using System.Runtime.CompilerServices;
using System.ComponentModel.DataAnnotations;
using MGH.Core.Domain.Abstractions.Entities;

namespace MGH.Core.Domain.Entities;

public abstract class AggregateRoot<T> :
    FullAuditable<T>,
    IAggregateRoot<T>,
    IHasDomainEvent<T>,
    IHasIntegrationEvent<T>,
    IHasPendingEvents
{
    private long _nextEventOrder;
    private readonly List<IEventMetadata> _pendingEvents = new();
    private readonly List<DomainEvent<T>> _domainEvents = new();
    public IReadOnlyList<DomainEvent<T>> DomainEvents
        => _domainEvents.AsReadOnly();

    public virtual IEnumerable<DomainEvent<T>> GetDomainEvents()
    {
        return _domainEvents.ToList();
    }

    protected void AddDomainEvent(DomainEvent<T> domainEvent)
    {
        if (domainEvent is null)
            throw new ArgumentNullException(nameof(domainEvent));

        if (_domainEvents.Any(existing => ReferenceEquals(existing, domainEvent)))
            throw new InvalidOperationException(
                "The same domain event instance cannot be added more than once.");
        if (domainEvent.EventOrder != 0)
            throw new InvalidOperationException("The domain event is already assigned to an aggregate.");

        domainEvent.EventOrder = checked(++_nextEventOrder);
        _domainEvents.Add(domainEvent);
        _pendingEvents.Add(domainEvent);
    }

    public virtual void ClearDomainEvents()
    {
        _domainEvents.Clear();
        _pendingEvents.RemoveAll(e => e is DomainEvent<T>);
    }

    private readonly List<IntegrationEvent<T>> _integrationEvents = new();

    public IReadOnlyList<IntegrationEvent<T>> IntegrationEvent
        => _integrationEvents.AsReadOnly();

    public virtual IEnumerable<IntegrationEvent<T>> GetIntegrationEvents()
    {
        return _integrationEvents.ToList();
    }

    protected void AddIntegrationEvent(IntegrationEvent<T> integrationEvent)
    {
        if (integrationEvent is null)
            throw new ArgumentNullException(nameof(integrationEvent));

        if (_integrationEvents.Any(existing => ReferenceEquals(existing, integrationEvent)))
            throw new InvalidOperationException(
                "The same integration event instance cannot be added more than once.");
        if (integrationEvent.EventOrder != 0)
            throw new InvalidOperationException("The integration event is already assigned to an aggregate.");

        integrationEvent.EventOrder = checked(++_nextEventOrder);
        _integrationEvents.Add(integrationEvent);
        _pendingEvents.Add(integrationEvent);
    }

    public virtual void ClearIntegrationEvents()
    {
        _integrationEvents.Clear();
        _pendingEvents.RemoveAll(e => e is IntegrationEvent<T>);
    }

    public IReadOnlyList<IEventMetadata> GetPendingEvents() => _pendingEvents.ToArray();

    public void ClearPendingEvents()
    {
        _domainEvents.Clear();
        _integrationEvents.Clear();
        _pendingEvents.Clear();
    }

    [ConcurrencyCheck]
    public int Version { get; protected set; }

    protected void IncrementVersion() => Version++;
    protected void SetVersion(int version) => Version = version;

    public override bool Equals(object? obj)
    {
        if (ReferenceEquals(this, obj))
            return true;

        if (obj is not AggregateRoot<T> other || GetType() != other.GetType())
            return false;

        if (EqualityComparer<T>.Default.Equals(Id, default!) ||
            EqualityComparer<T>.Default.Equals(other.Id, default!))
            return false;

        return EqualityComparer<T>.Default.Equals(Id, other.Id);
    }

    public override int GetHashCode()
    {
        return EqualityComparer<T>.Default.Equals(Id, default!)
            ? RuntimeHelpers.GetHashCode(this)
            : HashCode.Combine(GetType(), Id);
    }

    public static bool operator ==(AggregateRoot<T>? left, AggregateRoot<T>? right)
    {
        if (left is null && right is null)
            return true;
        if (left is null || right is null)
            return false;
        return left.Equals(right);
    }

    public static bool operator !=(AggregateRoot<T>? left, AggregateRoot<T>? right)
        => !(left == right);
}
