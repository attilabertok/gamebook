using AutoFixture;
using Bogus;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Testing.Common.Logging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Testing.Common.AutoData;

internal sealed class GamebookCustomization(Faker data) : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Customizations.Add(new NullLoggerSpecimenBuilder());
        fixture.Inject(data);
        fixture.Inject<ILoggerFactory>(NullLoggerFactory.Instance);
        fixture.Register(() => data.Lorem.Word());
        fixture.Register(() => new ActId(data.Commerce.Department()));
        fixture.Register(() => new ChapterId(data.Lorem.Word()));
        fixture.Register(() => new SceneId(data.Address.City()));
        fixture.Register(() => new EntryCode(data.Random.Guid().ToString("N")));
        fixture.Register(() => new EntryId(fixture.Create<ActId>(), fixture.Create<ChapterId>(), fixture.Create<SceneId>(), fixture.Create<EntryCode>()));
        fixture.Register(() => new Paragraph(data.Lorem.Sentence()));
        fixture.Register(() => NameColor.FromRgb(data.Random.Byte(), data.Random.Byte(), data.Random.Byte()));
        fixture.Register(() => CharacterName.Create(data.Name.FullName()).Match(name => name, error => throw new InvalidOperationException(error.Message)));
        fixture.Register(() => new Character(fixture.Create<CharacterName>(), fixture.Create<NameColor>()));
        fixture.Register(() => new Entry(fixture.Create<EntryId>(), [fixture.Create<Paragraph>()], []));
    }
}
