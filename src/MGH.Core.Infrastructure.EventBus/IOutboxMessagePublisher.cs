using MGH.Core.Infrastructure.Persistence.Entities;

namespace MGH.Core.Infrastructure.EventBus;

public interface IOutboxMessagePublisher
{
    Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken = default);
}
