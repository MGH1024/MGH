namespace MGH.Core.Domain.Abstractions.Events;

public interface IEventMetadataHydration
{
    void RestoreMetadata(Guid id, DateTime occurredOn, long eventOrder);
}
