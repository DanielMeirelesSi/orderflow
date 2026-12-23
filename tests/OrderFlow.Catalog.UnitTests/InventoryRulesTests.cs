using OrderFlow.Modules.Inventory;

namespace OrderFlow.Catalog.UnitTests;

public sealed class InventoryRulesTests
{
    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void Nonpositive_or_missing_units_are_invalid(int? quantity)
        => Assert.Equal(400, Assert.Throws<InventoryFault>(() => InventoryRules.Quantity(quantity)).Status);

    [Theory]
    [InlineData(1)]
    [InlineData(int.MaxValue)]
    public void Positive_int32_units_are_preserved(int quantity) => Assert.Equal(quantity, InventoryRules.Quantity(quantity));

    [Theory]
    [InlineData("active", "confirmed", true)]
    [InlineData("active", "cancelled", true)]
    [InlineData("confirmed", "confirmed", false)]
    [InlineData("cancelled", "cancelled", false)]
    public void Terminal_action_changes_once_or_replays(string current, string target, bool changes)
        => Assert.Equal(changes, InventoryRules.Transition(current, target));

    [Theory]
    [InlineData("confirmed", "cancelled")]
    [InlineData("cancelled", "confirmed")]
    [InlineData("active", "active")]
    public void Incompatible_transitions_are_conflicts(string current, string target)
        => Assert.Equal(409, Assert.Throws<InventoryFault>(() => InventoryRules.Transition(current, target)).Status);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("with space")]
    [InlineData("a/b")]
    [InlineData("ação")]
    [InlineData("a\0b")]
    public void Invalid_keys_are_rejected_without_normalizing(string? key)
        => Assert.Equal(400, Assert.Throws<InventoryFault>(() => InventoryRules.Key(key)).Status);

    [Fact]
    public void Key_limits_preserve_identity_and_reject_oversize()
    {
        Assert.Equal("Ab9._:-", InventoryRules.Key("Ab9._:-"));
        Assert.Equal(new string('a', 128), InventoryRules.Key(new string('a', 128)));
        Assert.Equal(400, Assert.Throws<InventoryFault>(() => InventoryRules.Key(new string('a', 129))).Status);
    }
}
