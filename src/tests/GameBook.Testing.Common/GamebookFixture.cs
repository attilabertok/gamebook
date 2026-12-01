using AutoFixture;
using Bogus;
using GameBook.Testing.Common.AutoData;

namespace GameBook.Testing.Common;

public class GamebookFixture : Fixture
{
    private const int GenerationSeed = 20261117;

    public GamebookFixture() => Customize(new GamebookCustomization(Data));

    public Faker Data { get; } = new() { Random = new Randomizer(GenerationSeed) };
}
