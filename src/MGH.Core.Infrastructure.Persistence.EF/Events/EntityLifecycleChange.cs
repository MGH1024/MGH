namespace MGH.Core.Infrastructure.Persistence.EF.Events;

public enum EntityChangeKind
{
    Created,
    Updated,
    Deleted
}

public sealed record EntityLifecycleChange(object Entity, Type EntityType, EntityChangeKind Kind);
