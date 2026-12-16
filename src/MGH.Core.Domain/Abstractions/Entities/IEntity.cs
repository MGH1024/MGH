namespace MGH.Core.Domain.Abstractions.Entities;

public interface IEntity<T> : IEntity
{
    T Id { get; }
}

public interface IEntity
{
}
