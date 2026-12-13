using Gise.Catalog.Domain.Entities;
using Gise.Catalog.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gise.Catalog.Persistence.Configurations;

public sealed class SectionConfiguration : IEntityTypeConfiguration<Section>
{
    public void Configure(EntityTypeBuilder<Section> builder)
    {
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.Name).HasMaxLength(100).IsRequired();
        builder.Property(s => s.Zone).HasConversion<string>().HasMaxLength(20).HasDefaultValue(SectionZone.Center);
        builder.Property(s => s.Level).HasDefaultValue(0);

        builder.HasMany(s => s.Seats).WithOne().HasForeignKey(seat => seat.SectionId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(s => new { s.VenueId, s.Name }).IsUnique();
    }
}
