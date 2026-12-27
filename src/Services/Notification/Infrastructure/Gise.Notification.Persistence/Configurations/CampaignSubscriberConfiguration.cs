using Gise.Notification.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gise.Notification.Persistence.Configurations;

public sealed class CampaignSubscriberConfiguration : IEntityTypeConfiguration<CampaignSubscriber>
{
    public void Configure(EntityTypeBuilder<CampaignSubscriber> builder)
    {
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.CustomerId).HasMaxLength(64).IsRequired();
        builder.Property(s => s.Email).HasMaxLength(320).IsRequired();
        builder.Property(s => s.UnsubscribeToken).HasMaxLength(64).IsRequired();

        builder.HasIndex(s => s.CustomerId).IsUnique();
        builder.HasIndex(s => s.UnsubscribeToken).IsUnique();
    }
}
