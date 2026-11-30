using Gamebook.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gamebook.Infrastructure.Persistence.Configuration;

internal sealed class GamebookConfigurationEntityConfiguration : IEntityTypeConfiguration<GamebookConfigurationEntity>
{
    private const int IdentifierMaxLength = 64;
    private const int CodeMaxLength = 32;
    private const string StartEntryCheck =
        """("StartAct" IS NULL AND "StartChapter" IS NULL AND "StartScene" IS NULL AND "StartEntryCode" IS NULL) """
        + """OR ("StartAct" IS NOT NULL AND "StartChapter" IS NOT NULL AND "StartScene" IS NOT NULL AND "StartEntryCode" IS NOT NULL)""";

    public void Configure(EntityTypeBuilder<GamebookConfigurationEntity> builder)
    {
        builder.ToTable(
            "GamebookConfiguration",
            tableBuilder =>
            {
                tableBuilder.HasCheckConstraint(
                    "CK_GamebookConfiguration_Singleton",
                    "\"Id\" = 1");
                tableBuilder.HasCheckConstraint("CK_GamebookConfiguration_StartEntry", StartEntryCheck);
            });

        builder.HasKey(configuration => configuration.Id);

        builder.Property(configuration => configuration.Id)
            .ValueGeneratedNever();

        builder.Property(configuration => configuration.StartAct)
            .HasMaxLength(IdentifierMaxLength);

        builder.Property(configuration => configuration.StartChapter)
            .HasMaxLength(IdentifierMaxLength);

        builder.Property(configuration => configuration.StartScene)
            .HasMaxLength(IdentifierMaxLength);

        builder.Property(configuration => configuration.StartEntryCode)
            .HasMaxLength(CodeMaxLength);
    }
}
