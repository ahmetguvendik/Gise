namespace Gise.Payment.Application.Interfaces;

// Geçici hatada exception fırlatır; deneme kimliği idempotency anahtarıdır.
public interface IPaymentProvider
{
    Task<PaymentProviderResult> ChargeAsync(Guid paymentId, decimal amount, string cardLast4, CancellationToken cancellationToken);

    Task RefundAsync(Guid paymentId, decimal amount, CancellationToken cancellationToken);
}

public sealed record PaymentProviderResult(PaymentProviderOutcome Outcome, string? DeclineReason = null);

public enum PaymentProviderOutcome
{
    Approved,
    Declined,

    // Para çekildi mi bilinmiyor.
    NoResponse
}
