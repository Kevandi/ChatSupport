
using ChatSupport.Api.Enums;
using ChatSupport.Api.Models;
using ChatSupport.Test.Helpers;
using FluentAssertions;

namespace ChatSupport.Test;

/// <summary>
/// End-to-end tests that exercise QueueService and AgentAssignmentService
/// together, simulating the flow the background workers perform:
///   Enqueue → DequeueNext → AssignSession → MarkSessionAssigned → ReleaseSession
/// </summary>
public class QueueAssignmentIntegrationTests
{
    // happy path
    [Fact]
    public void SessionFlows_FromQueuedToAssigned()
    {
        var agents = new List<Agent>
        {
            TestFactory.MakeAgent(AgentLevel.Junior, isShiftActive: true),
        };

        var queueSvc  = TestFactory.CreateQueueService(agents);
        var assignSvc = TestFactory.CreateAssignmentService(agents);

        // enqueue
        var (success, session, _) = queueSvc.TryEnqueue("user");
        success.Should().BeTrue();

        // dequeue and assign
        var dequeued = queueSvc.DequeueNext()!;
        var agent    = assignSvc.AssignSession(dequeued)!;
        queueSvc.MarkSessionAssigned(dequeued.Id, agent.Id);

        // verify session state
        var stored = queueSvc.GetSession(session!.Id)!;
        stored.Status.Should().Be(ChatSessionStatus.Assigned);
        stored.AssignedAgentId.Should().Be(agent.Id);
        stored.QueuePosition.Should().BeNull();

        // verify agent load
        agent.ActiveChatCount.Should().Be(1);
    }

    [Fact]
    public void MultipleSessionsAssignedInQueueOrder()
    {
        var junior = TestFactory.MakeAgent(AgentLevel.Junior, isShiftActive: true); // cap 4
        var mid    = TestFactory.MakeAgent(AgentLevel.MidLevel, isShiftActive: true); // cap 6
        var agents = new List<Agent> { junior, mid };

        var queueSvc  = TestFactory.CreateQueueService(agents);
        var assignSvc = TestFactory.CreateAssignmentService(agents);

        // enqueue 3 sessions
        var ids = Enumerable.Range(0, 3)
            .Select(i => queueSvc.TryEnqueue($"user{i}").Session!.Id)
            .ToList();

        // process all 3
        for (int i = 0; i < 3; i++)
        {
            var s     = queueSvc.DequeueNext()!;
            var agent = assignSvc.AssignSession(s)!;
            queueSvc.MarkSessionAssigned(s.Id, agent.Id);

            queueSvc.GetSession(ids[i])!.Status.Should().Be(ChatSessionStatus.Assigned);
        }

        // junior should be assigned first (junior-first priority)
        junior.ActiveChatCount.Should().Be(3);
        mid.ActiveChatCount.Should().Be(0);
    }


    // session release and reassignment
    [Fact]
    public void ClosingSession_FreesAgentCapacity()
    {
        var junior = TestFactory.MakeAgent(AgentLevel.Junior, isShiftActive: true); // cap 4
        var agents = new List<Agent> { junior };

        var queueSvc  = TestFactory.CreateQueueService(agents);
        var assignSvc = TestFactory.CreateAssignmentService(agents);

        // assign 4 sessions (fills junior)
        var sessionIds = new List<Guid>();
        for (int i = 0; i < 4; i++)
        {
            var (_, s, _) = queueSvc.TryEnqueue($"user{i}");
            var dequeued  = queueSvc.DequeueNext()!;
            var agent     = assignSvc.AssignSession(dequeued)!;
            queueSvc.MarkSessionAssigned(dequeued.Id, agent.Id);
            sessionIds.Add(dequeued.Id);
        }

        junior.ActiveChatCount.Should().Be(4);
        junior.IsAvailable.Should().BeFalse();

        // close one session
        assignSvc.ReleaseSession(sessionIds[0], junior.Id);
        queueSvc.CloseSession(sessionIds[0]);

        junior.ActiveChatCount.Should().Be(3);
        junior.IsAvailable.Should().BeTrue();

        // new session can now be assigned
        var (_, newSession, _) = queueSvc.TryEnqueue("new-user");
        var newDequeued = queueSvc.DequeueNext()!;
        var assignedTo  = assignSvc.AssignSession(newDequeued);

        assignedTo.Should().NotBeNull();
        assignedTo!.Id.Should().Be(junior.Id);
    }


    // shift change mid-queue
    [Fact]
    public void AgentShiftEnds_NoNewChatsAssigned_ExistingChatsRetained()
    {
        var junior = TestFactory.MakeAgent(AgentLevel.Junior, isShiftActive: true);
        var agents = new List<Agent> { junior };

        var queueSvc  = TestFactory.CreateQueueService(agents);
        var assignSvc = TestFactory.CreateAssignmentService(agents);

        // assign 2 sessions while shift is active
        for (int i = 0; i < 2; i++)
        {
            var (_, s, _) = queueSvc.TryEnqueue($"user{i}");
            var dequeued  = queueSvc.DequeueNext()!;
            var agent     = assignSvc.AssignSession(dequeued)!;
            queueSvc.MarkSessionAssigned(dequeued.Id, agent.Id);
        }

        junior.ActiveChatCount.Should().Be(2);

        // shift ends
        junior.IsShiftActive = false;

        // existing chats still tracked
        junior.ActiveChatCount.Should().Be(2);

        // no new chats can be assigned
        var (_, newSession, _) = queueSvc.TryEnqueue("new-user");
        if (newSession is not null)
        {
            var dequeued = queueSvc.DequeueNext();
            if (dequeued is not null)
            {
                var agent = assignSvc.AssignSession(dequeued);
                agent.Should().BeNull("shift is inactive, no new assignments");
            }
        }
    }


    // overflow integration
    [Fact]
    public void OverflowSessions_AssignedToOverflowAgents()
    {
        var regular  = TestFactory.MakeAgent(AgentLevel.Junior, TeamType.TeamA,   isShiftActive: true, isOverflow: false); // cap 4, queue max 6
        var overflow = TestFactory.MakeAgent(AgentLevel.Junior, TeamType.Overflow, isShiftActive: true, isOverflow: true);  // cap 4, overflow max 6

        var agents = new List<Agent> { regular, overflow };

        var queueSvc  = TestFactory.CreateQueueService(agents, officeHours: true);
        var assignSvc = TestFactory.CreateAssignmentService(agents);

        // fill primary queue
        for (int i = 0; i < 6; i++) queueSvc.TryEnqueue($"primary{i}");

        // add overflow session
        var (_, overflowSession, _) = queueSvc.TryEnqueue("overflow-user");
        overflowSession.Should().NotBeNull();
        overflowSession!.IsOverflow.Should().BeTrue();

        // assign overflow session
        var dequeued = queueSvc.DequeueNextOverflow()!;
        var agent    = assignSvc.AssignSession(dequeued)!;

        agent.IsOverflow.Should().BeTrue();
        agent.Id.Should().Be(overflow.Id);
    }


    // queue drains completely
    [Fact]
    public void AllQueuedSessions_CanBeAssigned_UntilAgentsAtCapacity()
    {
        var junior = TestFactory.MakeAgent(AgentLevel.Junior, isShiftActive: true); // cap 4, queue max 6
        var agents = new List<Agent> { junior };

        var queueSvc  = TestFactory.CreateQueueService(agents);
        var assignSvc = TestFactory.CreateAssignmentService(agents);

        // enqueue 4 sessions (within agent capacity)
        for (int i = 0; i < 4; i++) queueSvc.TryEnqueue($"user{i}");

        // assign all
        int assigned = 0;
        while (true)
        {
            var s = queueSvc.DequeueNext();
            if (s is null) break;

            var agent = assignSvc.AssignSession(s);
            if (agent is null) break;

            queueSvc.MarkSessionAssigned(s.Id, agent.Id);
            assigned++;
        }

        assigned.Should().Be(4);
        junior.ActiveChatCount.Should().Be(4);
        queueSvc.GetQueuedSessions().Should().BeEmpty();
    }
}
