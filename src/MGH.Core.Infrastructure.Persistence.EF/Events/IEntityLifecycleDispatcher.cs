namespace MGH.Core.Infrastructure.Persistence.EF.Events;

public interface IEntityLifecycleDispatcher
{
    void Dispatch(IReadOnlyList<EntityLifecycleChange> changes);
    Task DispatchAsync(IReadOnlyList<EntityLifecycleChange> changes, CancellationToken cancellationToken);
}
