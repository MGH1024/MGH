namespace MGH.Core.Domain.Abstractions.Events;

public interface IHasPendingEvents
{
    IReadOnlyList<IEventMetadata> GetPendingEvents();
    void ClearPendingEvents();
}
