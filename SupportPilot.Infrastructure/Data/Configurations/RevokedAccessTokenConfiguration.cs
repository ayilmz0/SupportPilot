using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SupportPilot.Core.Entities;

namespace SupportPilot.Infrastructure.Data.Configurations;

public sealed class RevokedAccessTokenConfiguration
    : IEntityTypeConfiguration<RevokedAccessToken>
{
    public void Configure(EntityTypeBuilder<RevokedAccessToken> builder)
    {
        builder.ToTable("RevokedAccessTokens");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.TokenId)
            .IsRequired()
            .HasMaxLength(100);

        builder.HasIndex(x => x.TokenId)
            .IsUnique();

        builder.Property(x => x.ExpiresAtUtc)
            .IsRequired();

        builder.HasIndex(x => x.ExpiresAtUtc);

        builder.Property(x => x.RevokedAtUtc)
            .IsRequired();
    }
}
