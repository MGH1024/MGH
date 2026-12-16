using MediatR;
using MGH.Core.Infrastructure.Persistence.EF.Events;
using Microsoft.Extensions.Logging;

namespace MGH.Core.Application.Events.EntityLifecycle;

public sealed class MediatREntityLifecycleDispatcher(
    IPublisher publisher,
    ILogger<MediatREntityLifecycleDispatcher> logger) : IEntityLifecycleDispatcher
{
    public void Dispatch(IReadOnlyList<EntityLifecycleChange> changes) =>
        Task.Run(() => DispatchAsync(changes, CancellationToken.None)).GetAwaiter().GetResult();

    public async Task DispatchAsync(IReadOnlyList<EntityLifecycleChange> changes, CancellationToken cancellationToken)
    {
        foreach (var change in changes)
        {
            var notificationType = change.Kind switch
            {
                EntityChangeKind.Created => typeof(EntityCreated<>),
                EntityChangeKind.Updated => typeof(EntityUpdated<>),
                EntityChangeKind.Deleted => typeof(EntityDeleted<>),
                _ => throw new ArgumentOutOfRangeException(nameof(change.Kind))
            };

            try
            {
                var notification = (INotification)Activator.CreateInstance(
                    notificationType.MakeGenericType(change.EntityType), change.Entity)!;
                await publisher.Publish(notification, cancellationToken);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Failed to handle {ChangeKind} event for {EntityType}.",
                    change.Kind, change.EntityType);
            }
        }
    }
}
