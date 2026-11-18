namespace Gamebook.Domain.Foundation;

public readonly struct Unit : IEquatable<Unit>
{
    public static Unit Value => default;

    public static bool operator ==(Unit left, Unit right) => true;

    public static bool operator !=(Unit left, Unit right) => false;

    public bool Equals(Unit other) => true;

    public override bool Equals(object? obj) => obj is Unit;

    public override int GetHashCode() => 0;
}
