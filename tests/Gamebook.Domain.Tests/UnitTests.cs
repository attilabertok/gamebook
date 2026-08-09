namespace Gamebook.Domain.Tests;

public sealed class UnitTests
{
    [Fact]
    public void UnitValue_InstancesCompareEqual_AndHaveStableHashCode()
    {
        var first = Unit.Value;
        var second = Unit.Value;

        Assert.Equal(first, second);
        Assert.True(first == second);
        Assert.False(first != second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }

    [Fact]
    public void Unit_EqualsObject_ReturnsTrueForUnitInstance()
    {
        var unit = Unit.Value;
        object otherUnit = Unit.Value;
        object nonUnit = new object();

        Assert.True(unit.Equals(otherUnit));
        Assert.False(unit.Equals(nonUnit));
        Assert.False(unit.Equals(null));
    }
}
