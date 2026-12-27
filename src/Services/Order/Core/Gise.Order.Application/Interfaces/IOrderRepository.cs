namespace Gise.Order.Application.Interfaces;

public interface IOrderRepository
{
    Task AddAsync(Domain.Entities.Order order, CancellationToken cancellationToken);

    Task<Domain.Entities.Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<Domain.Entities.Order?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Domain.Entities.Order>> GetCompletedByEventForUpdateAsync(Guid eventId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Domain.Entities.Order>> GetByCustomerAsync(string customerId, CancellationToken cancellationToken);
}
