using MediatR;

namespace MGH.Core.Application.Events.EntityLifecycle;

public sealed record EntityCreated<TEntity>(TEntity Entity) : INotification where TEntity : class;
public sealed record EntityUpdated<TEntity>(TEntity Entity) : INotification where TEntity : class;
public sealed record EntityDeleted<TEntity>(TEntity Entity) : INotification where TEntity : class;

public interface IEntityCreatedHandler<TEntity> : INotificationHandler<EntityCreated<TEntity>>
    where TEntity : class;

public interface IEntityUpdatedHandler<TEntity> : INotificationHandler<EntityUpdated<TEntity>>
    where TEntity : class;

public interface IEntityDeletedHandler<TEntity> : INotificationHandler<EntityDeleted<TEntity>>
    where TEntity : class;
