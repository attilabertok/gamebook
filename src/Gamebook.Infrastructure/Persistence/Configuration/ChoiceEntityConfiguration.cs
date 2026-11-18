using Gamebook.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gamebook.Infrastructure.Persistence.Configuration;

internal sealed class ChoiceEntityConfiguration : IEntityTypeConfiguration<ChoiceEntity>
{
    private const int IdentifierMaxLength = 64;
    private const int CodeMaxLength = 32;
    private const int ChoiceTextMaxLength = 512;

    public void Configure(EntityTypeBuilder<ChoiceEntity> builder)
    {
        builder.ToTable("Choices");

        builder.HasKey(choice => new
        {
            choice.SourceAct,
            choice.SourceChapter,
            choice.SourceScene,
            choice.SourceEntryCode,
            choice.Ordinal,
        });

        builder.Property(choice => choice.SourceAct)
            .HasMaxLength(IdentifierMaxLength)
            .IsRequired();

        builder.Property(choice => choice.SourceChapter)
            .HasMaxLength(IdentifierMaxLength)
            .IsRequired();

        builder.Property(choice => choice.SourceScene)
            .HasMaxLength(IdentifierMaxLength)
            .IsRequired();

        builder.Property(choice => choice.SourceEntryCode)
            .HasMaxLength(CodeMaxLength)
            .IsRequired();

        builder.Property(choice => choice.Ordinal)
            .IsRequired();

        builder.Property(choice => choice.Text)
            .HasMaxLength(ChoiceTextMaxLength)
            .IsRequired();

        builder.Property(choice => choice.TargetAct)
            .HasMaxLength(IdentifierMaxLength)
            .IsRequired();

        builder.Property(choice => choice.TargetChapter)
            .HasMaxLength(IdentifierMaxLength)
            .IsRequired();

        builder.Property(choice => choice.TargetScene)
            .HasMaxLength(IdentifierMaxLength)
            .IsRequired();

        builder.Property(choice => choice.TargetEntryCode)
            .HasMaxLength(CodeMaxLength)
            .IsRequired();

        builder.HasIndex(choice => new
        {
            choice.TargetAct,
            choice.TargetChapter,
            choice.TargetScene,
            choice.TargetEntryCode,
        });
    }
}
