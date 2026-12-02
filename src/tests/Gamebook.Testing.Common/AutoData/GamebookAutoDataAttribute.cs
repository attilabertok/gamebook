using AutoFixture.Xunit3;

namespace Gamebook.Testing.Common.AutoData;

public sealed class GamebookAutoDataAttribute()
    : AutoDataAttribute(static () => new GamebookFixture());
