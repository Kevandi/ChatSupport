
using ChatSupport.Api.Enums;
using ChatSupport.Test.Helpers;
using FluentAssertions;

namespace ChatSupport.Test;

public class AgentTests
{
    // efficiency multipliers
    [Theory]
    [InlineData(AgentLevel.Junior, 0.4)]
    [InlineData(AgentLevel.MidLevel, 0.6)]
    [InlineData(AgentLevel.Senior, 0.8)]
    [InlineData(AgentLevel.TeamLead, 0.5)]
    public void EfficiencyMultiplier_ReturnsCorrectValue(AgentLevel level, double expected)
    {
        var agent = TestFactory.MakeAgent(level);
        agent.EfficiencyMultiplier.Should().BeApproximately(expected, 0.001);
    }

    // concurrency capacity (floor of base × multiplier)
    [Theory]
    [InlineData(AgentLevel.Junior, 4)]  // floor(10 × 0.4)
    [InlineData(AgentLevel.MidLevel, 6)]  // floor(10 × 0.6)
    [InlineData(AgentLevel.Senior, 8)]  // floor(10 × 0.8)
    [InlineData(AgentLevel.TeamLead, 5)]  // floor(10 × 0.5)
    public void ConcurrencyCapacity_IsFlooredCorrectly(AgentLevel level, int expected)
    {
        var agent = TestFactory.MakeAgent(level);
        agent.ConcurrencyCapacity.Should().Be(expected);
    }

    // available slots
    [Fact]
    public void AvailableSlots_WhenNoChatsAssigned_EqualsFullCapacity()
    {
        var agent = TestFactory.MakeAgent(AgentLevel.MidLevel); // cap = 6
        agent.AvailableSlots.Should().Be(6);
    }

    [Fact]
    public void AvailableSlots_DecreasesAsChatsAssigned()
    {
        var agent = TestFactory.MakeAgent(AgentLevel.MidLevel); // cap = 6
        agent.AssignedChatIds.Add(Guid.NewGuid());
        agent.AssignedChatIds.Add(Guid.NewGuid());
        agent.AvailableSlots.Should().Be(4);
    }

    [Fact]
    public void AvailableSlots_IsZeroWhenAtCapacity()
    {
        var agent = TestFactory.MakeAgent(AgentLevel.Junior); // cap = 4
        for (int i = 0; i < 4; i++) agent.AssignedChatIds.Add(Guid.NewGuid());
        agent.AvailableSlots.Should().Be(0);
    }

    [Fact]
    public void AvailableSlots_IsZeroWhenShiftInactive_EvenIfUnderCapacity()
    {
        var agent = TestFactory.MakeAgent(AgentLevel.Senior, isShiftActive: false); // cap = 8
        agent.AvailableSlots.Should().Be(0);
    }

    // IsAvailable
    [Fact]
    public void IsAvailable_TrueWhenShiftActiveAndHasSlots()
    {
        var agent = TestFactory.MakeAgent(AgentLevel.Junior, isShiftActive: true);
        agent.IsAvailable.Should().BeTrue();
    }

    [Fact]
    public void IsAvailable_FalseWhenShiftInactive()
    {
        var agent = TestFactory.MakeAgent(AgentLevel.Junior, isShiftActive: false);
        agent.IsAvailable.Should().BeFalse();
    }

    [Fact]
    public void IsAvailable_FalseWhenAtCapacity()
    {
        var agent = TestFactory.MakeAgent(AgentLevel.Junior, isShiftActive: true); // cap = 4
        for (int i = 0; i < 4; i++) agent.AssignedChatIds.Add(Guid.NewGuid());
        agent.IsAvailable.Should().BeFalse();
    }

    // ActiveChatCount
    [Fact]
    public void ActiveChatCount_ReflectsAssignedChatIds()
    {
        var agent = TestFactory.MakeAgent(AgentLevel.Senior);
        agent.ActiveChatCount.Should().Be(0);

        var id1 = Guid.NewGuid();
        var id2 = Guid.NewGuid();
        agent.AssignedChatIds.Add(id1);
        agent.AssignedChatIds.Add(id2);

        agent.ActiveChatCount.Should().Be(2);
    }
}
