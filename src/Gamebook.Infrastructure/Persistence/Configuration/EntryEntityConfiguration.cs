using Gamebook.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gamebook.Infrastructure.Persistence.Configuration;

internal sealed class EntryEntityConfiguration : IEntityTypeConfiguration<EntryEntity>
{
    private const int IdentifierMaxLength = 64;
    private const int CodeMaxLength = 32;

    public void Configure(EntityTypeBuilder<EntryEntity> builder)
    {
        builder.ToTable("Entries");

        builder.HasKey(entry => new
        {
            entry.Act,
            entry.Chapter,
            entry.Scene,
            entry.Code,
        });

        builder.Property(entry => entry.Act)
            .HasMaxLength(IdentifierMaxLength)
            .IsRequired();

        builder.Property(entry => entry.Chapter)
            .HasMaxLength(IdentifierMaxLength)
            .IsRequired();

        builder.Property(entry => entry.Scene)
            .HasMaxLength(IdentifierMaxLength)
            .IsRequired();

        builder.Property(entry => entry.Code)
            .HasMaxLength(CodeMaxLength)
            .IsRequired();

        builder.HasMany(entry => entry.Paragraphs)
            .WithOne(paragraph => paragraph.Entry)
            .HasForeignKey(paragraph => new
            {
                paragraph.Act,
                paragraph.Chapter,
                paragraph.Scene,
                paragraph.EntryCode,
            })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(entry => entry.SourceChoices)
            .WithOne(choice => choice.SourceEntry)
            .HasForeignKey(choice => new
            {
                choice.SourceAct,
                choice.SourceChapter,
                choice.SourceScene,
                choice.SourceEntryCode,
            })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(entry => entry.TargetChoices)
            .WithOne(choice => choice.TargetEntry)
            .HasForeignKey(choice => new
            {
                choice.TargetAct,
                choice.TargetChapter,
                choice.TargetScene,
                choice.TargetEntryCode,
            })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(entry => entry.ConfiguredStarts)
            .WithOne(configuration => configuration.StartEntry)
            .HasForeignKey(configuration => new
            {
                configuration.StartAct,
                configuration.StartChapter,
                configuration.StartScene,
                configuration.StartEntryCode,
            })
            .OnDelete(DeleteBehavior.ClientNoAction);
    }
}
