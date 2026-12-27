namespace Gise.Payment.Application.Interfaces;

public interface IPaymentRepository
{
    Task AddAsync(Domain.Entities.Payment payment, CancellationToken cancellationToken);

    Task<Domain.Entities.Payment?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Domain.Entities.Payment>> GetByOrderIdForUpdateAsync(Guid orderId, CancellationToken cancellationToken);
}
