using Microsoft.EntityFrameworkCore;

namespace Gise.AuditLog.Worker;

public sealed class AuditDbContext(DbContextOptions<AuditDbContext> options) : DbContext(options)
{
    public DbSet<AuditRecord> AuditRecords => Set<AuditRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuditRecord>(entity =>
        {
            entity.ToTable("audit_records");
            entity.HasKey(r => r.Id);

            entity.Property(r => r.KafkaTopic).HasMaxLength(200).IsRequired();
            entity.Property(r => r.Service).HasMaxLength(100);
            entity.Property(r => r.ActorId).HasMaxLength(100);
            entity.Property(r => r.Action).HasMaxLength(100);
            entity.Property(r => r.Outcome).HasMaxLength(20);
            entity.Property(r => r.ErrorCode).HasMaxLength(100);
            entity.Property(r => r.ClientIp).HasMaxLength(100);
            entity.Property(r => r.TraceId).HasMaxLength(64);
            entity.Property(r => r.Targets).HasColumnType("jsonb");
            entity.Property(r => r.Payload).HasColumnType("jsonb");

            // ON CONFLICT DO NOTHING bu tekil indekse dayanır.
            entity.HasIndex(r => new { r.KafkaTopic, r.KafkaPartition, r.KafkaOffset }).IsUnique();

            entity.HasIndex(r => new { r.ActorId, r.OccurredAt });
            entity.HasIndex(r => r.OccurredAt);
            entity.HasIndex(r => new { r.Action, r.OccurredAt });
        });
    }
}
