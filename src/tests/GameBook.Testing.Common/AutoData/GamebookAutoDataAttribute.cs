using AutoFixture.Xunit3;

namespace GameBook.Testing.Common.AutoData;

public sealed class GamebookAutoDataAttribute()
    : AutoDataAttribute(static () => new GamebookFixture());
