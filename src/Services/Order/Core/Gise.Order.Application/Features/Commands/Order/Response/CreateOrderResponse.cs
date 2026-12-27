namespace Gise.Order.Application.Features.Commands.Order.Response;

public sealed class CreateOrderResponse
{
    public Guid OrderId { get; set; }

    // Hep "Pending": koltuklar arkada tutulur.
    public string Status { get; set; } = string.Empty;
}
