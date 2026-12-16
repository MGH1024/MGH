namespace MGH.Core.Domain.Abstractions.Entities;

public interface IAggregateRoot : IEntity
{
    int Version { get; }
}

public interface IAggregateRoot<T> : IAggregateRoot, IEntity<T>
{
}
