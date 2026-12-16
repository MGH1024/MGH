namespace MGH.Core.Domain.Abstractions;

public interface IEntity<T> : IEntity
{
    T Id { get; }
}

public interface IEntity
{
}
