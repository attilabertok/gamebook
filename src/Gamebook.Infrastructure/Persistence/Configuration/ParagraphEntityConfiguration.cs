using Gamebook.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gamebook.Infrastructure.Persistence.Configuration;

internal sealed class ParagraphEntityConfiguration : IEntityTypeConfiguration<ParagraphEntity>
{
    private const int IdentifierMaxLength = 64;
    private const int CodeMaxLength = 32;
    private const int ParagraphTextMaxLength = 4000;

    public void Configure(EntityTypeBuilder<ParagraphEntity> builder)
    {
        builder.ToTable("Paragraphs");

        builder.HasKey(paragraph => new
        {
            paragraph.Act,
            paragraph.Chapter,
            paragraph.Scene,
            paragraph.EntryCode,
            paragraph.Ordinal
        });

        builder.Property(paragraph => paragraph.Act)
            .HasMaxLength(IdentifierMaxLength)
            .IsRequired();

        builder.Property(paragraph => paragraph.Chapter)
            .HasMaxLength(IdentifierMaxLength)
            .IsRequired();

        builder.Property(paragraph => paragraph.Scene)
            .HasMaxLength(IdentifierMaxLength)
            .IsRequired();

        builder.Property(paragraph => paragraph.EntryCode)
            .HasMaxLength(CodeMaxLength)
            .IsRequired();

        builder.Property(paragraph => paragraph.Ordinal)
            .IsRequired();

        builder.Property(paragraph => paragraph.Text)
            .HasMaxLength(ParagraphTextMaxLength)
            .IsRequired();
    }
}
