using Gamebook.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gamebook.Infrastructure.Persistence.Configuration;

internal sealed class CharacterEntityConfiguration : IEntityTypeConfiguration<CharacterEntity>
{
    private const int NameMaxLength = 100;
    private const int ColorMaxLength = 7;

    public void Configure(EntityTypeBuilder<CharacterEntity> builder)
    {
        builder.ToTable("Characters");

        builder.HasKey(character => character.Name);

        builder.Property(character => character.Name)
            .HasMaxLength(NameMaxLength)
            .UseCollation("NOCASE")
            .IsRequired();

        builder.Property(character => character.NameColor)
            .HasMaxLength(ColorMaxLength)
            .IsRequired();
    }
}
