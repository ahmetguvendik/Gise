namespace Gise.Contracts.Commands;

public static class Queues
{
    public const string ReserveSeats = "reserve-seats";
    public const string ReleaseSeats = "release-seats";
    public const string ConfirmSeats = "confirm-seats";
    public const string ProcessPayment = "process-payment";
    public const string RefundPayment = "refund-payment";
    public const string IssueTickets = "issue-tickets";
}
