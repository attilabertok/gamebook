using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;

namespace Gamebook.Domain.Characters;

public sealed class CharacterName : IEquatable<CharacterName>
{
    public const int MaxLength = 100;

    private CharacterName(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static Result<CharacterName, InvalidCharacterName> Create(string? text)
    {
        var value = text?.Trim();

        if (string.IsNullOrEmpty(value))
        {
            return Fail("Character name must not be empty.");
        }

        if (value.Length > MaxLength)
        {
            return Fail($"Character name must not exceed {MaxLength} characters.");
        }

        if (value.AsSpan().IndexOfAny("[]\r\n") >= 0)
        {
            return Fail("Character name must not contain '[', ']' or line breaks.");
        }

        return Result<CharacterName, InvalidCharacterName>.Success(new CharacterName(value));
    }

    public bool Equals(CharacterName? other) =>
        other is not null && string.Equals(Value, other.Value, StringComparison.OrdinalIgnoreCase);

    public override bool Equals(object? obj) => Equals(obj as CharacterName);

    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Value);

    public override string ToString() => Value;

    private static Result<CharacterName, InvalidCharacterName> Fail(string message) =>
        Result<CharacterName, InvalidCharacterName>.Failure(new InvalidCharacterName(message));
}
