
using ChatSupport.Api.Enums;
using ChatSupport.Api.Models;
using ChatSupport.Test.Helpers;
using FluentAssertions;

namespace ChatSupport.Test;

/// <summary>
/// Tests QueueService queue management, overflow logic, poll heartbeats,
/// session lifecycle transitions, and FIFO ordering.
/// </summary>
public class QueueServiceTests
{
    // helpers

    /// <summary>One active junior agent → primary cap=4, queue max=6.</summary>
    private static List<Agent> SingleJunior() =>
        [TestFactory.MakeAgent(AgentLevel.Junior, isShiftActive: true)];

    /// <summary>Two active juniors → primary cap=8, queue max=12.</summary>
    private static List<Agent> TwoJuniors() =>
    [
        TestFactory.MakeAgent(AgentLevel.Junior, isShiftActive: true),
        TestFactory.MakeAgent(AgentLevel.Junior, isShiftActive: true),
    ];

    /// <summary>One active overflow junior → overflow cap=4, overflow queue max=6.</summary>
    private static List<Agent> OneOverflow() =>
        [TestFactory.MakeAgent(AgentLevel.Junior, TeamType.Overflow, isShiftActive: true, isOverflow: true)];


    // basic enqueue
    [Fact]
    public void TryEnqueue_WhenQueueHasCapacity_ReturnsSuccess()
    {
        var svc = TestFactory.CreateQueueService(SingleJunior());
        var (success, session, message) = svc.TryEnqueue("user1");

        success.Should().BeTrue();
        session.Should().NotBeNull();
        message.Should().Be("OK");
    }

    [Fact]
    public void TryEnqueue_CreatesSessionWithCorrectUser()
    {
        var svc = TestFactory.CreateQueueService(SingleJunior());
        var (_, session, _) = svc.TryEnqueue("alice");

        session!.UserIdentifier.Should().Be("alice");
        session.Status.Should().Be(ChatSessionStatus.Queued);
        session.IsOverflow.Should().BeFalse();
    }

    [Fact]
    public void TryEnqueue_AssignsQueuePosition_StartingAtOne()
    {
        var svc = TestFactory.CreateQueueService(TwoJuniors());

        var (_, s1, _) = svc.TryEnqueue("user1");
        var (_, s2, _) = svc.TryEnqueue("user2");
        var (_, s3, _) = svc.TryEnqueue("user3");

        s1!.QueuePosition.Should().Be(1);
        s2!.QueuePosition.Should().Be(2);
        s3!.QueuePosition.Should().Be(3);
    }


    // queue full → overflow
    [Fact]
    public void TryEnqueue_WhenPrimaryFull_DuringOfficeHours_UsesOverflow()
    {
        // primary: 1 junior → cap=4, queue max=6
        // overflow: 1 junior → cap=4, overflow queue max=6
        var agents = SingleJunior().Concat(OneOverflow()).ToList();
        var svc    = TestFactory.CreateQueueService(agents, officeHours: true);

        // fill primary queue
        for (int i = 0; i < 6; i++) svc.TryEnqueue($"user{i}");

        // next session should go to overflow
        var (success, session, message) = svc.TryEnqueue("overflow-user");

        success.Should().BeTrue();
        session!.IsOverflow.Should().BeTrue();
        message.Should().Contain("Overflow");
    }

    [Fact]
    public void TryEnqueue_WhenPrimaryFull_OutsideOfficeHours_Refuses()
    {
        var svc = TestFactory.CreateQueueService(SingleJunior(), officeHours: false);

        // fill primary queue (max = floor(4×1.5) = 6)
        for (int i = 0; i < 6; i++) svc.TryEnqueue($"user{i}");

        var (success, session, message) = svc.TryEnqueue("refused-user");

        success.Should().BeFalse();
        session.Should().BeNull();
        message.Should().Contain("overflow is not available");
    }

    [Fact]
    public void TryEnqueue_WhenBothQueuesFull_Refuses()
    {
        var agents = SingleJunior().Concat(OneOverflow()).ToList();
        var svc    = TestFactory.CreateQueueService(agents, officeHours: true);

        // fill primary (max 6) and overflow (max 6)
        for (int i = 0; i < 12; i++) svc.TryEnqueue($"user{i}");

        var (success, session, _) = svc.TryEnqueue("refused-user");

        success.Should().BeFalse();
        session.Should().BeNull();
    }

    [Fact]
    public void TryEnqueue_WhenNoActiveAgents_PrimaryCapIsZero_AllRefused()
    {
        // no active agents → primary capacity = 0 → queue max = 0
        var agents = new List<Agent>
        {
            TestFactory.MakeAgent(AgentLevel.Junior, isShiftActive: false)
        };
        var svc = TestFactory.CreateQueueService(agents);

        var (success, _, _) = svc.TryEnqueue("user");
        success.Should().BeFalse();
    }


    // FIFO ordering
    [Fact]
    public void DequeueNext_ReturnsSessionsInFIFOOrder()
    {
        var svc = TestFactory.CreateQueueService(TwoJuniors());
        var (_, s1, _) = svc.TryEnqueue("first");
        var (_, s2, _) = svc.TryEnqueue("second");
        var (_, s3, _) = svc.TryEnqueue("third");

        svc.DequeueNext()!.Id.Should().Be(s1!.Id);
        svc.DequeueNext()!.Id.Should().Be(s2!.Id);
        svc.DequeueNext()!.Id.Should().Be(s3!.Id);
        svc.DequeueNext().Should().BeNull();
    }

    [Fact]
    public void DequeueNextOverflow_ReturnsSessionsInFIFOOrder()
    {
        var agents = SingleJunior().Concat(OneOverflow()).ToList();
        var svc    = TestFactory.CreateQueueService(agents, officeHours: true);

        // fill primary (max 6)
        for (int i = 0; i < 6; i++) svc.TryEnqueue($"primary{i}");

        var (_, o1, _) = svc.TryEnqueue("overflow1");
        var (_, o2, _) = svc.TryEnqueue("overflow2");

        svc.DequeueNextOverflow()!.Id.Should().Be(o1!.Id);
        svc.DequeueNextOverflow()!.Id.Should().Be(o2!.Id);
        svc.DequeueNextOverflow().Should().BeNull();
    }

    [Fact]
    public void DequeueNext_SkipsInactiveSessions()
    {
        var svc = TestFactory.CreateQueueService(TwoJuniors());
        var (_, s1, _) = svc.TryEnqueue("user1");
        var (_, s2, _) = svc.TryEnqueue("user2");

        // mark first session inactive before dequeuing
        svc.MarkSessionInactive(s1!.Id);

        // should skip s1 and return s2
        var dequeued = svc.DequeueNext();
        dequeued!.Id.Should().Be(s2!.Id);
    }


    // queue position refresh
    [Fact]
    public void AfterDequeue_RemainingSessionsHaveUpdatedPositions()
    {
        var svc = TestFactory.CreateQueueService(TwoJuniors());
        var (_, s1, _) = svc.TryEnqueue("user1");
        var (_, s2, _) = svc.TryEnqueue("user2");
        var (_, s3, _) = svc.TryEnqueue("user3");

        svc.DequeueNext(); // removes s1

        // s2 should now be position 1, s3 position 2
        svc.GetSession(s2!.Id)!.QueuePosition.Should().Be(1);
        svc.GetSession(s3!.Id)!.QueuePosition.Should().Be(2);
    }


    // poll heartbeat
    [Fact]
    public void RecordPoll_ReturnsTrueForActiveSession()
    {
        var svc = TestFactory.CreateQueueService(SingleJunior());
        var (_, session, _) = svc.TryEnqueue("user");

        svc.RecordPoll(session!.Id).Should().BeTrue();
    }

    [Fact]
    public void RecordPoll_ReturnsFalseForUnknownSession()
    {
        var svc = TestFactory.CreateQueueService(SingleJunior());
        svc.RecordPoll(Guid.NewGuid()).Should().BeFalse();
    }

    [Fact]
    public void RecordPoll_UpdatesLastPollAt()
    {
        var svc = TestFactory.CreateQueueService(SingleJunior());
        var (_, session, _) = svc.TryEnqueue("user");

        var before = DateTime.UtcNow.AddSeconds(-1);
        svc.RecordPoll(session!.Id);

        svc.GetSession(session.Id)!.LastPollAt.Should().BeAfter(before);
    }

    [Fact]
    public void RecordPoll_ReturnsFalseForInactiveSession()
    {
        var svc = TestFactory.CreateQueueService(SingleJunior());
        var (_, session, _) = svc.TryEnqueue("user");
        svc.MarkSessionInactive(session!.Id);

        svc.RecordPoll(session.Id).Should().BeFalse();
    }

    [Fact]
    public void RecordPoll_ReturnsFalseForClosedSession()
    {
        var svc = TestFactory.CreateQueueService(SingleJunior());
        var (_, session, _) = svc.TryEnqueue("user");
        svc.CloseSession(session!.Id);

        svc.RecordPoll(session.Id).Should().BeFalse();
    }


    // session lifecycle
    [Fact]
    public void MarkSessionInactive_SetsStatusAndClosedAt()
    {
        var svc = TestFactory.CreateQueueService(SingleJunior());
        var (_, session, _) = svc.TryEnqueue("user");

        svc.MarkSessionInactive(session!.Id);
        var s = svc.GetSession(session.Id)!;

        s.Status.Should().Be(ChatSessionStatus.Inactive);
        s.ClosedAt.Should().NotBeNull();
    }

    [Fact]
    public void MarkSessionAssigned_SetsStatusAndAgentId()
    {
        var svc     = TestFactory.CreateQueueService(SingleJunior());
        var (_, session, _) = svc.TryEnqueue("user");
        var agentId = Guid.NewGuid();

        svc.MarkSessionAssigned(session!.Id, agentId);
        var s = svc.GetSession(session.Id)!;

        s.Status.Should().Be(ChatSessionStatus.Assigned);
        s.AssignedAgentId.Should().Be(agentId);
        s.AssignedAt.Should().NotBeNull();
        s.QueuePosition.Should().BeNull();
    }

    [Fact]
    public void CloseSession_SetsStatusClosedAndClearsPosition()
    {
        var svc = TestFactory.CreateQueueService(SingleJunior());
        var (_, session, _) = svc.TryEnqueue("user");

        svc.CloseSession(session!.Id);
        var s = svc.GetSession(session.Id)!;

        s.Status.Should().Be(ChatSessionStatus.Closed);
        s.ClosedAt.Should().NotBeNull();
        s.QueuePosition.Should().BeNull();
    }


    // RequeueSession

    [Fact]
    public void RequeueSession_PlacesSessionAtFrontOfQueue()
    {
        var svc = TestFactory.CreateQueueService(TwoJuniors());
        var (_, s1, _) = svc.TryEnqueue("user1");
        var (_, s2, _) = svc.TryEnqueue("user2");

        // dequeue s1 (simulating failed assignment)
        var dequeued = svc.DequeueNext();
        dequeued!.Id.Should().Be(s1!.Id);

        // requeue s1 at front
        svc.RequeueSession(s1);

        // s1 should come out first again
        svc.DequeueNext()!.Id.Should().Be(s1.Id);
        svc.DequeueNext()!.Id.Should().Be(s2!.Id);
    }

    [Fact]
    public void RequeueSession_RestoresQueuedStatus()
    {
        var svc = TestFactory.CreateQueueService(SingleJunior());
        var (_, session, _) = svc.TryEnqueue("user");

        var dequeued = svc.DequeueNext()!;
        svc.RequeueSession(dequeued);

        svc.GetSession(session!.Id)!.Status.Should().Be(ChatSessionStatus.Queued);
    }


    // GetQueuedSessions
    [Fact]
    public void GetQueuedSessions_ExcludesAssignedAndClosed()
    {
        var svc = TestFactory.CreateQueueService(TwoJuniors());
        var (_, s1, _) = svc.TryEnqueue("user1");
        var (_, s2, _) = svc.TryEnqueue("user2");
        var (_, s3, _) = svc.TryEnqueue("user3");

        svc.MarkSessionAssigned(s1!.Id, Guid.NewGuid());
        svc.CloseSession(s2!.Id);

        var queued = svc.GetQueuedSessions();
        queued.Should().HaveCount(1);
        queued[0].Id.Should().Be(s3!.Id);
    }


    // GetQueueStatus
    [Fact]
    public void GetQueueStatus_ReflectsCurrentState()
    {
        var agents = SingleJunior().Concat(OneOverflow()).ToList();
        var svc    = TestFactory.CreateQueueService(agents, officeHours: true);

        svc.TryEnqueue("user1");
        svc.TryEnqueue("user2");

        var status = svc.GetQueueStatus();

        status.PrimaryQueueCount.Should().Be(2);
        status.IsOfficeHours.Should().BeTrue();
        status.IsOverflowActive.Should().BeTrue();
        status.IsPrimaryFull.Should().BeFalse();
    }
}
