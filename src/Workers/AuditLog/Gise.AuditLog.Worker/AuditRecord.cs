namespace Gise.AuditLog.Worker;

// Tablo yalnızca eklenir (tek silme saklama süresi); satırın tamamı kanıt olarak Payload'da.
public sealed class AuditRecord
{
    public long Id { get; set; }

    public string KafkaTopic { get; set; } = string.Empty;
    public int KafkaPartition { get; set; }
    public long KafkaOffset { get; set; }

    // Keycloak olaylarında event.start, diğerlerinde satırın zamanı.
    public DateTime OccurredAt { get; set; }

    public DateTime LoggedAt { get; set; }

    public string? Service { get; set; }

    // E-posta ve ad hiç saklanmaz.
    public string? ActorId { get; set; }

    public string[] ActorRoles { get; set; } = [];

    public string? Action { get; set; }

    public string? Outcome { get; set; }

    public string? ErrorCode { get; set; }

    public int? StatusCode { get; set; }

    // X-Forwarded-For'un ilki: uydurulabilir, yetki kararında kullanılmaz.
    public string? ClientIp { get; set; }

    public string? TraceId { get; set; }

    public string Targets { get; set; } = "{}";

    public string Message { get; set; } = string.Empty;

    public string Payload { get; set; } = "{}";

    public DateTime CreatedAt { get; set; }
}
