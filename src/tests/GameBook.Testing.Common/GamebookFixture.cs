using AutoFixture;
using Bogus;
using Gamebook.Domain;
using Gamebook.Domain.Ids;
using GameBook.Testing.Common.Logging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace GameBook.Testing.Common;

public class GamebookFixture : Fixture
{
    private const int GenerationSeed = 20261117;

    public GamebookFixture()
    {
        Customizations.Add(new NullLoggerSpecimenBuilder());
        var fixture = (IFixture)this;
        fixture.Inject<ILoggerFactory>(NullLoggerFactory.Instance);
        fixture.Register(() => Data.Lorem.Word());
        fixture.Register(() => new ActId(Data.Commerce.Department()));
        fixture.Register(() => new ChapterId(Data.Lorem.Word()));
        fixture.Register(() => new SceneId(Data.Address.City()));
        fixture.Register(() => new EntryCode(Data.Random.Guid().ToString("N")));
        fixture.Register(() => new EntryId(fixture.Create<ActId>(), fixture.Create<ChapterId>(), fixture.Create<SceneId>(), fixture.Create<EntryCode>()));
        fixture.Register(() => new Paragraph(Data.Lorem.Sentence()));
        fixture.Register(() => NameColor.FromRgb(Data.Random.Byte(), Data.Random.Byte(), Data.Random.Byte()));
        fixture.Register(() => CharacterName.Create(Data.Name.FullName()).Match(name => name, error => throw new InvalidOperationException(error.Message)));
        fixture.Register(() => new Character(fixture.Create<CharacterName>(), fixture.Create<NameColor>()));
        fixture.Register(() => new Entry(fixture.Create<EntryId>(), [fixture.Create<Paragraph>()], []));
    }

    public Faker Data { get; } = new() { Random = new Randomizer(GenerationSeed) };
}
