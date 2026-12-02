using AutoFixture.Xunit3;

namespace Gamebook.Testing.Common.AutoData;

public sealed class GamebookInlineAutoDataAttribute(params object?[] values)
    : InlineAutoDataAttribute(static () => new GamebookFixture(), values);
