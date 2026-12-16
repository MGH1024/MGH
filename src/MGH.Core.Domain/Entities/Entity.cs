using MGH.Core.Domain.Abstractions.Entities;

namespace MGH.Core.Domain.Entities;

public abstract class Entity<T> : IEntity<T>
{
    protected Entity() { }

    protected Entity(T id) => Id = id ?? throw new ArgumentNullException(nameof(id));

    public T Id { get; protected set; } = default!;
}
