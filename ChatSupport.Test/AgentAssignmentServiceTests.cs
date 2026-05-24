
using ChatSupport.Api.Enums;
using ChatSupport.Api.Models;
using ChatSupport.Test.Helpers;
using FluentAssertions;

namespace ChatSupport.Test;

/// <summary>
/// Tests AgentAssignmentService assignment order, round-robin behaviour,
/// capacity limits, and the two spec examples explicitly.
/// </summary>
public class AgentAssignmentServiceTests
{
    private static ChatSession NewSession(bool isOverflow = false) =>
        TestFactory.MakeSession(isOverflow: isOverflow);

    // ─── Spec Example 1 ──────────────────────────────────────────────────────
    // 1 Senior (cap 8) + 1 Junior (cap 4), 5 chats arrive.
    // Expected: Junior gets 4, Senior gets 1.

    [Fact]
    public void SpecExample1_5Chats_1Senior1Junior_JuniorGets4_SeniorGets1()
    {
        var junior = TestFactory.MakeAgent(AgentLevel.Junior, isShiftActive: true);  // cap 4
        var senior = TestFactory.MakeAgent(AgentLevel.Senior, isShiftActive: true);  // cap 8

        var svc = TestFactory.CreateAssignmentService([junior, senior]);

        var assignments = Enumerable.Range(0, 5)
            .Select(_ => svc.AssignSession(NewSession()))
            .ToList();

        var juniorCount  = assignments.Count(a => a!.Id == junior.Id);
        var seniorCount  = assignments.Count(a => a!.Id == senior.Id);

        juniorCount.Should().Be(4, "junior fills to capacity before senior is touched");
        seniorCount.Should().Be(1);

        junior.ActiveChatCount.Should().Be(4);
        senior.ActiveChatCount.Should().Be(1);
    }

    // ─── Spec Example 2 ──────────────────────────────────────────────────────
    // 2 Junior + 1 Mid, 6 chats arrive.
    // Expected: each junior gets 3, mid gets 0.

    [Fact]
    public void SpecExample2_6Chats_2Junior1Mid_JuniorsGet3Each_MidGets0()
    {
        var junior1 = TestFactory.MakeAgent(AgentLevel.Junior,   isShiftActive: true); // cap 4
        var junior2 = TestFactory.MakeAgent(AgentLevel.Junior,   isShiftActive: true); // cap 4
        var mid     = TestFactory.MakeAgent(AgentLevel.MidLevel, isShiftActive: true); // cap 6

        var svc = TestFactory.CreateAssignmentService([junior1, junior2, mid]);

        for (int i = 0; i < 6; i++) svc.AssignSession(NewSession());

        junior1.ActiveChatCount.Should().Be(3);
        junior2.ActiveChatCount.Should().Be(3);
        mid.ActiveChatCount.Should().Be(0, "juniors have combined cap 8, only 6 chats arrive");
    }

    // ─── Junior-first priority ────────────────────────────────────────────────

    [Fact]
    public void Assignment_PrefersJuniorOverMidLevel()
    {
        var junior = TestFactory.MakeAgent(AgentLevel.Junior,   isShiftActive: true);
        var mid    = TestFactory.MakeAgent(AgentLevel.MidLevel, isShiftActive: true);

        var svc    = TestFactory.CreateAssignmentService([junior, mid]);
        var agent  = svc.AssignSession(NewSession());

        agent!.Id.Should().Be(junior.Id);
    }

    [Fact]
    public void Assignment_PrefersJuniorOverSenior()
    {
        var junior = TestFactory.MakeAgent(AgentLevel.Junior, isShiftActive: true);
        var senior = TestFactory.MakeAgent(AgentLevel.Senior, isShiftActive: true);

        var svc   = TestFactory.CreateAssignmentService([junior, senior]);
        var agent = svc.AssignSession(NewSession());

        agent!.Id.Should().Be(junior.Id);
    }

    [Fact]
    public void Assignment_PrefersJuniorOverTeamLead()
    {
        var junior   = TestFactory.MakeAgent(AgentLevel.Junior,   isShiftActive: true);
        var teamLead = TestFactory.MakeAgent(AgentLevel.TeamLead, isShiftActive: true);

        var svc   = TestFactory.CreateAssignmentService([junior, teamLead]);
        var agent = svc.AssignSession(NewSession());

        agent!.Id.Should().Be(junior.Id);
    }

    [Fact]
    public void Assignment_PrefersMidLevelOverSeniorWhenNoJuniorAvailable()
    {
        var mid    = TestFactory.MakeAgent(AgentLevel.MidLevel, isShiftActive: true);
        var senior = TestFactory.MakeAgent(AgentLevel.Senior,   isShiftActive: true);

        var svc   = TestFactory.CreateAssignmentService([mid, senior]);
        var agent = svc.AssignSession(NewSession());

        agent!.Id.Should().Be(mid.Id);
    }

    // ─── Capacity enforcement ─────────────────────────────────────────────────

    [Fact]
    public void Assignment_SkipsAgentAtCapacity()
    {
        var junior = TestFactory.MakeAgent(AgentLevel.Junior, isShiftActive: true); // cap 4
        var mid    = TestFactory.MakeAgent(AgentLevel.MidLevel, isShiftActive: true); // cap 6

        // Fill junior to capacity
        for (int i = 0; i < 4; i++) junior.AssignedChatIds.Add(Guid.NewGuid());

        var svc   = TestFactory.CreateAssignmentService([junior, mid]);
        var agent = svc.AssignSession(NewSession());

        agent!.Id.Should().Be(mid.Id, "junior is at capacity, mid should be chosen");
    }

    [Fact]
    public void Assignment_ReturnsNull_WhenAllAgentsAtCapacity()
    {
        var junior = TestFactory.MakeAgent(AgentLevel.Junior, isShiftActive: true); // cap 4
        for (int i = 0; i < 4; i++) junior.AssignedChatIds.Add(Guid.NewGuid());

        var svc   = TestFactory.CreateAssignmentService([junior]);
        var agent = svc.AssignSession(NewSession());

        agent.Should().BeNull();
    }

    [Fact]
    public void Assignment_ReturnsNull_WhenNoShiftActiveAgents()
    {
        var junior = TestFactory.MakeAgent(AgentLevel.Junior, isShiftActive: false);

        var svc   = TestFactory.CreateAssignmentService([junior]);
        var agent = svc.AssignSession(NewSession());

        agent.Should().BeNull();
    }

    // ─── Round-robin within seniority bucket ──────────────────────────────────

    [Fact]
    public void RoundRobin_DistributesEvenlyAcrossJuniors()
    {
        var j1 = TestFactory.MakeAgent(AgentLevel.Junior, isShiftActive: true, name: "J1");
        var j2 = TestFactory.MakeAgent(AgentLevel.Junior, isShiftActive: true, name: "J2");
        var j3 = TestFactory.MakeAgent(AgentLevel.Junior, isShiftActive: true, name: "J3");

        var svc = TestFactory.CreateAssignmentService([j1, j2, j3]);

        // Assign 6 sessions (2 per agent)
        for (int i = 0; i < 6; i++) svc.AssignSession(NewSession());

        j1.ActiveChatCount.Should().Be(2);
        j2.ActiveChatCount.Should().Be(2);
        j3.ActiveChatCount.Should().Be(2);
    }

    [Fact]
    public void RoundRobin_CyclesBackToFirstAgent()
    {
        var j1 = TestFactory.MakeAgent(AgentLevel.Junior, isShiftActive: true, name: "J1"); // cap 4
        var j2 = TestFactory.MakeAgent(AgentLevel.Junior, isShiftActive: true, name: "J2"); // cap 4

        var svc = TestFactory.CreateAssignmentService([j1, j2]);

        var assignments = Enumerable.Range(0, 4)
            .Select(_ => svc.AssignSession(NewSession())!.Id)
            .ToList();

        // Should alternate: J1, J2, J1, J2
        assignments[0].Should().Be(j1.Id);
        assignments[1].Should().Be(j2.Id);
        assignments[2].Should().Be(j1.Id);
        assignments[3].Should().Be(j2.Id);
    }

    // ─── ReleaseSession ───────────────────────────────────────────────────────

    [Fact]
    public void ReleaseSession_RemovesChatFromAgent()
    {
        var junior = TestFactory.MakeAgent(AgentLevel.Junior, isShiftActive: true);
        var svc    = TestFactory.CreateAssignmentService([junior]);

        var session = NewSession();
        svc.AssignSession(session);
        junior.ActiveChatCount.Should().Be(1);

        svc.ReleaseSession(session.Id, junior.Id);
        junior.ActiveChatCount.Should().Be(0);
    }

    [Fact]
    public void ReleaseSession_MakesAgentAvailableAgain()
    {
        var junior = TestFactory.MakeAgent(AgentLevel.Junior, isShiftActive: true); // cap 4
        for (int i = 0; i < 4; i++) junior.AssignedChatIds.Add(Guid.NewGuid());

        var svc = TestFactory.CreateAssignmentService([junior]);

        // At capacity — can't assign
        svc.AssignSession(NewSession()).Should().BeNull();

        // Release one
        svc.ReleaseSession(junior.AssignedChatIds.First(), junior.Id);

        // Now can assign
        svc.AssignSession(NewSession()).Should().NotBeNull();
    }

    [Fact]
    public void ReleaseSession_DoesNotThrow_ForUnknownAgentId()
    {
        var svc = TestFactory.CreateAssignmentService([]);
        var act = () => svc.ReleaseSession(Guid.NewGuid(), Guid.NewGuid());
        act.Should().NotThrow();
    }

    // ─── Overflow session routing ─────────────────────────────────────────────

    [Fact]
    public void OverflowSession_AssignedToOverflowAgent_WhenAvailable()
    {
        var regular  = TestFactory.MakeAgent(AgentLevel.Junior, TeamType.TeamA, isShiftActive: true, isOverflow: false);
        var overflow = TestFactory.MakeAgent(AgentLevel.Junior, TeamType.Overflow, isShiftActive: true, isOverflow: true);

        var svc     = TestFactory.CreateAssignmentService([regular, overflow]);
        var session = NewSession(isOverflow: true);
        var agent   = svc.AssignSession(session);

        agent!.Id.Should().Be(overflow.Id, "overflow sessions prefer overflow agents");
    }

    [Fact]
    public void OverflowSession_FallsBackToRegularAgent_WhenNoOverflowAvailable()
    {
        var regular = TestFactory.MakeAgent(AgentLevel.Junior, TeamType.TeamA, isShiftActive: true, isOverflow: false);

        var svc     = TestFactory.CreateAssignmentService([regular]);
        var session = NewSession(isOverflow: true);
        var agent   = svc.AssignSession(session);

        agent!.Id.Should().Be(regular.Id, "falls back to regular agent if overflow pool empty");
    }

    // ─── Multiple seniority levels promotion ──────────────────────────────────

    [Fact]
    public void WhenJuniorsAndMidsFull_SeniorGetsAssigned()
    {
        var junior = TestFactory.MakeAgent(AgentLevel.Junior,   isShiftActive: true); // cap 4
        var mid    = TestFactory.MakeAgent(AgentLevel.MidLevel, isShiftActive: true); // cap 6
        var senior = TestFactory.MakeAgent(AgentLevel.Senior,   isShiftActive: true); // cap 8

        // Fill junior and mid
        for (int i = 0; i < 4; i++) junior.AssignedChatIds.Add(Guid.NewGuid());
        for (int i = 0; i < 6; i++) mid.AssignedChatIds.Add(Guid.NewGuid());

        var svc   = TestFactory.CreateAssignmentService([junior, mid, senior]);
        var agent = svc.AssignSession(NewSession());

        agent!.Id.Should().Be(senior.Id);
    }
}
