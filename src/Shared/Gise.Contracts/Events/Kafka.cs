namespace Gise.Contracts.Events;

public static class Kafka
{
    // Topic'i yayan servis açılışta oluşturur; dinleyenler yalnızca abone olur.
    public const string CatalogEventsTopic = "catalog.events";
    public const string TicketEventsTopic = "ticket.events";
    public const string CampaignEventsTopic = "campaign.events";

    // Alan taraf tekrarı mesaj kimliğiyle yakalar.
    public const string TypeHeader = "type";
    public const string MessageIdHeader = "message-id";
    public const string TraceParentHeader = "traceparent";
}
