using Application.UseCases;
using Application.UseCases.Assignments;
using Domain.Entities;
using Domain.Rules;
using Xunit;

namespace Tests;

/// <summary>Payment flow step 5: the Manager accepts within 24 hours, the Accountant reassigns before acceptance, handover needs the receiver.</summary>
public class ManagerAssignmentTests
{
    private const int Accountant = 1, Mai = 10, Lan = 11, Hoa = 12;

    private sealed class Store : IManagerAssignmentStore
    {
        public WeddingProject Project { get; } = new()
        {
            ProjectId = 5, ProjectCode = "WP-5", ManagerId = Mai, Status = "Active", AwaitingManagerSince = DateTime.UtcNow,
            ProjectManagers = { new ProjectManager { ManagerId = Mai, Role = CoOperatorPolicy.Primary, AssignedAt = DateTime.UtcNow } }
        };
        public List<ManagerAssignment> Rows { get; } = [];

        public Task<WeddingProject?> GetEventAsync(string projectCode, CancellationToken cancellationToken = default) =>
            Task.FromResult(projectCode == Project.ProjectCode ? Project : null);
        public Task<ManagerAssignment?> GetPendingAsync(int projectId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Rows.SingleOrDefault(x => x.ProjectId == projectId && x.Status == ManagerAssignmentStatus.Pending));
        public Task<IReadOnlyList<ManagerAssignment>> GetOverdueAsync(DateTime nowUtc, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ManagerAssignment>>(Rows.Where(x => x.Status == ManagerAssignmentStatus.Pending && x.DueAt <= nowUtc).ToList());
        public Task<bool> IsActiveManagerAsync(int userId, CancellationToken cancellationToken = default) => Task.FromResult(userId is Mai or Lan or Hoa);
        public Task<string> GetUserNameAsync(int userId, CancellationToken cancellationToken = default) => Task.FromResult($"QL {userId}");
        public void Add(ManagerAssignment assignment) { assignment.Project = Project; Rows.Add(assignment); }

        /// <summary>The request sent when the deposit converted the contract into the event.</summary>
        public ManagerAssignment Invite(int managerId, DateTime? at = null)
        {
            var request = ManagerAssignment.Request(Project.ProjectId, ManagerAssignmentKinds.Assignment, managerId, null, Accountant, null, at ?? DateTime.UtcNow);
            Add(request);
            return request;
        }
    }

    private sealed class Messages : IManagerAssignmentMessages
    {
        public List<string> Sent { get; } = [];
        public Task RequestedAsync(ManagerAssignment request, string projectCode, string? fromName, CancellationToken cancellationToken = default) { Sent.Add($"requested:{request.ManagerId}"); return Task.CompletedTask; }
        public Task AcceptedAsync(ManagerAssignment request, string projectCode, string managerName, CancellationToken cancellationToken = default) { Sent.Add($"accepted:{request.ManagerId}"); return Task.CompletedTask; }
        public Task NotTakenAsync(ManagerAssignment request, string projectCode, string managerName, CancellationToken cancellationToken = default) { Sent.Add($"nottaken:{request.ManagerId}:{request.Status}"); return Task.CompletedTask; }
        public Task CancelledAsync(ManagerAssignment request, string projectCode, CancellationToken cancellationToken = default) { Sent.Add($"cancelled:{request.ManagerId}"); return Task.CompletedTask; }
    }

    private sealed class Uow : IUnitOfWork, IUnitOfWorkTransaction
    {
        public int Saves { get; private set; }
        public bool Committed { get; private set; }
        public Task SaveChangesAsync(CancellationToken cancellationToken = default) { Saves++; return Task.CompletedTask; }
        public Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.FromResult<IUnitOfWorkTransaction>(this);
        public Task CommitAsync(CancellationToken cancellationToken = default) { Committed = true; return Task.CompletedTask; }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private static List<ProjectManager> Primary(WeddingProject p) => p.ProjectManagers.Where(x => x.Role == CoOperatorPolicy.Primary && x.RemovedAt is null).ToList();

    [Fact]
    public async Task Accept_makes_the_manager_operate_the_event()
    {
        var store = new Store(); var messages = new Messages(); var uow = new Uow();
        var request = store.Invite(Mai);
        Assert.False(ManagerAssignmentPolicy.CanOperate(store.Project.ManagerId, store.Project.AwaitingManagerSince, Mai));

        Assert.True(await new AcceptManagerAssignment(store, messages, uow).HandleAsync("WP-5", Mai));

        Assert.Equal(ManagerAssignmentStatus.Accepted, request.Status);
        Assert.Null(store.Project.AwaitingManagerSince);
        Assert.True(ManagerAssignmentPolicy.CanOperate(store.Project.ManagerId, store.Project.AwaitingManagerSince, Mai));
        Assert.Contains("accepted:10", messages.Sent);
    }

    [Fact]
    public async Task Another_manager_cannot_accept_and_an_overdue_request_expires()
    {
        var store = new Store(); var messages = new Messages(); var uow = new Uow();
        var request = store.Invite(Mai, DateTime.UtcNow.AddHours(-25));

        await Assert.ThrowsAsync<BusinessRuleException>(() => new AcceptManagerAssignment(store, messages, uow).HandleAsync("WP-5", Lan));
        var error = await Assert.ThrowsAsync<BusinessRuleException>(() => new AcceptManagerAssignment(store, messages, uow).HandleAsync("WP-5", Mai));

        Assert.Contains("quá hạn", error.Message);
        Assert.Equal(ManagerAssignmentStatus.Expired, request.Status);
        Assert.NotNull(store.Project.AwaitingManagerSince);
        Assert.Equal(1, uow.Saves);
        Assert.Contains("nottaken:10:Expired", messages.Sent);
    }

    [Fact]
    public async Task Refuse_needs_a_reason_and_leaves_the_event_waiting()
    {
        var store = new Store(); var messages = new Messages(); var uow = new Uow();
        var request = store.Invite(Mai);
        var refuse = new RefuseManagerAssignment(store, messages, uow);

        await Assert.ThrowsAsync<BusinessRuleException>(() => refuse.HandleAsync("WP-5", Mai, "bận"));
        Assert.True(await refuse.HandleAsync("WP-5", Mai, "Trùng lịch sự kiện khác"));

        Assert.Equal(ManagerAssignmentStatus.Refused, request.Status);
        Assert.Equal("Trùng lịch sự kiện khác", request.ResponseNote);
        Assert.NotNull(store.Project.AwaitingManagerSince);
    }

    [Fact]
    public async Task Accountant_reassigns_before_acceptance_and_the_primary_row_moves()
    {
        var store = new Store(); var messages = new Messages(); var uow = new Uow();
        var first = store.Invite(Mai);

        Assert.True(await new ReassignManager(store, messages, uow).HandleAsync("WP-5", Lan, "Mai nghỉ phép", Accountant));

        Assert.Equal(ManagerAssignmentStatus.Cancelled, first.Status);
        Assert.Equal(Lan, store.Project.ManagerId);
        var primary = Assert.Single(Primary(store.Project));
        Assert.Equal(Lan, primary.ManagerId);
        // CK_ProjectManagers_PrimaryKept: the closed row is no longer Primary.
        Assert.All(store.Project.ProjectManagers.Where(x => x.RemovedAt is not null), x => Assert.Equal(CoOperatorPolicy.CoManager, x.Role));
        Assert.Single(store.Rows, x => x.Status == ManagerAssignmentStatus.Pending && x.ManagerId == Lan);
        Assert.Equal(2, uow.Saves); // the old pending request is saved first (UX_ManagerAssignments_Pending)
        Assert.True(uow.Committed);
        Assert.Equal(["cancelled:10", "requested:11"], messages.Sent);
    }

    [Fact]
    public async Task Accountant_cannot_reassign_after_acceptance()
    {
        var store = new Store(); var messages = new Messages(); var uow = new Uow();
        store.Invite(Mai);
        await new AcceptManagerAssignment(store, messages, uow).HandleAsync("WP-5", Mai);

        await Assert.ThrowsAsync<BusinessRuleException>(() => new ReassignManager(store, messages, uow).HandleAsync("WP-5", Lan, null, Accountant));
        Assert.Equal(Mai, store.Project.ManagerId);
    }

    [Fact]
    public async Task Handover_moves_the_event_only_when_the_receiver_accepts()
    {
        var store = new Store(); var messages = new Messages(); var uow = new Uow();
        store.Invite(Mai);
        await new AcceptManagerAssignment(store, messages, uow).HandleAsync("WP-5", Mai);
        store.Project.ProjectManagers.Add(new ProjectManager { ManagerId = Hoa, Role = CoOperatorPolicy.CoManager, AssignedAt = DateTime.UtcNow });

        // A co-operator cannot hand over; the Manager in charge needs a reason.
        await Assert.ThrowsAsync<BusinessRuleException>(() => new RequestHandover(store, messages, uow).HandleAsync("WP-5", Hoa, Lan, "Tôi muốn chuyển"));
        await Assert.ThrowsAsync<BusinessRuleException>(() => new RequestHandover(store, messages, uow).HandleAsync("WP-5", Mai, Hoa, ""));
        Assert.True(await new RequestHandover(store, messages, uow).HandleAsync("WP-5", Mai, Hoa, "Nghỉ phép dài ngày"));
        Assert.Equal(Mai, store.Project.ManagerId); // still in charge until Hoa accepts

        Assert.True(await new AcceptManagerAssignment(store, messages, uow).HandleAsync("WP-5", Hoa));

        Assert.Equal(Hoa, store.Project.ManagerId);
        Assert.Equal(Hoa, Assert.Single(Primary(store.Project)).ManagerId);
        Assert.DoesNotContain(store.Project.ProjectManagers, x => x.RemovedAt is null && x.ManagerId == Hoa && x.Role == CoOperatorPolicy.CoManager);
        Assert.False(ManagerAssignmentPolicy.CanOperate(store.Project.ManagerId, store.Project.AwaitingManagerSince, Mai));
        Assert.True(ManagerAssignmentPolicy.CanOperate(store.Project.ManagerId, store.Project.AwaitingManagerSince, Hoa));
    }

    [Fact]
    public async Task Handover_can_be_withdrawn_and_the_job_expires_overdue_requests()
    {
        var store = new Store(); var messages = new Messages(); var uow = new Uow();
        store.Invite(Mai);
        await new AcceptManagerAssignment(store, messages, uow).HandleAsync("WP-5", Mai);
        await new RequestHandover(store, messages, uow).HandleAsync("WP-5", Mai, Lan, "Nghỉ phép dài ngày");

        await Assert.ThrowsAsync<BusinessRuleException>(() => new CancelHandover(store, messages, uow).HandleAsync("WP-5", Lan));
        Assert.True(await new CancelHandover(store, messages, uow).HandleAsync("WP-5", Mai));
        Assert.Null(await store.GetPendingAsync(5));

        var late = ManagerAssignment.Request(5, ManagerAssignmentKinds.Handover, Hoa, Mai, Mai, "Nghỉ phép", DateTime.UtcNow.AddHours(-30));
        store.Add(late);
        Assert.Equal(1, await new ExpireManagerAssignments(store, messages, uow).HandleAsync());
        Assert.Equal(ManagerAssignmentStatus.Expired, late.Status);
        Assert.Equal(Mai, store.Project.ManagerId);
    }
}
