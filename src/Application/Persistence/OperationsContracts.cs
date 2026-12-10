namespace Application.Persistence;

// Contracts for BEO (event coordination sheet), day-of, feedback and resources.
// Payments: IManagerPaymentRepository / ICustomerPaymentRepository; notifications: INotificationRepository.
// Project access (GBR-12) is checked by the /projects/{id} filter.

// ── Coordination tasks (UC-30..UC-32, SDS IV.4.3) ──────────────────────────
// Every coordination task of an event by department: preparation tasks between the lock and the event day, the event-day
// timeline and tasks added by the operator. Proof is a photo (JPG/PNG) or a document (PDF); customers only see photos.
public sealed record DayOfPhotoView(int PhotoId, DateTime UploadedAt)
{
    public string ImageUrl { get; init; } = "";
    public string? UploaderName { get; init; }
    public string? FileName { get; init; }
    /// <summary>False for a PDF proof (opened in a new tab instead of the photo viewer).</summary>
    public bool IsImage { get; init; } = true;
}
/// <summary>MissingProof: the task is done but has no proof although it requires one (proof can still be added).</summary>
public sealed record DayOfTaskView(int TaskId, string TaskName, DateTime Deadline, string Status, bool PhotoRequired, DateTime? CompletedAt,
    bool IsLate, IReadOnlyList<DayOfPhotoView> Photos)
{
    public string? CompletedBy { get; init; }
    public bool MissingProof => Status == "Done" && PhotoRequired && Photos.Count == 0;
    public string Department { get; init; } = "Service";
    public string? Note { get; init; }
    /// <summary>Added by an operator (can be deleted while not done); otherwise generated from the services.</summary>
    public bool IsCustom { get; init; }
    /// <summary>Deadline on the event day (the event-day board shows these).</summary>
    public bool IsEventDay { get; init; }
}
/// <summary>CanAddPhotos: tasks can be completed and proof added from the lock until the event is settled.</summary>
public sealed record DayOfBoardView(string ProjectCode, string CoupleName, DateOnly EventDate, string SlotTime, string BeoStatus, IReadOnlyList<DayOfTaskView> Tasks)
{
    public string ProjectStatus { get; init; } = "";
    public bool CanAddPhotos { get; init; }
    public int MaxPhotosPerTask { get; init; }
    public DateTime? LockedAt { get; init; }
}
public sealed record ProofPhotoUpload(byte[] Content, string FileName);
/// <summary>Task added or edited by the operator. Deadline in UTC; Department: Kitchen, Service, Decor or Tech-MC.</summary>
public sealed record CoordinationTaskCommand(string TaskName, string Department, DateTime Deadline, bool PhotoRequired, string? Note);
public sealed record ProjectPhotoView(int PhotoId, string TaskName, DateTime UploadedAt, string UploaderName)
{
    public string ImageUrl { get; init; } = "";
}

public interface IDayOfRepository
{
    Task<DayOfBoardView?> GetBoardAsync(string projectCode, CancellationToken cancellationToken = default);
    /// <summary>UC-13 / C-11: every proof photo of the project (photos only, no documents), newest first.</summary>
    Task<IReadOnlyList<ProjectPhotoView>> GetPhotosAsync(string projectCode, CancellationToken cancellationToken = default);
    // Changes (generate, add, edit, delete, complete, add proof) are use cases: Application/UseCases/CoordinationTasks.
    // JOB-04 and JOB-05 run through ILoadDayOfTimelineService and IDetectOverdueTasksService.
}

// ── Resource calendar (UC-25, UC-26, SDS III.2.2) ──────────────────────────
public sealed record ResourceView(int ResourceId, string Name, string Type, int TotalQuantity, string Status, string? StatusNote);
public sealed record AllocationView(int AllocationId, int ResourceId, string ResourceName, string ResourceType, string ProjectCode, string Hall,
    DateTime StartTime, DateTime EndTime, int Quantity, string Status, string? ExceptionStatus, bool Mine, string CoupleName, string SlotName);
public sealed record HallBookingView(string ProjectCode, string CoupleName, int HallId, string Hall, int SlotId, string Slot, DateOnly EventDate, string Status, bool Mine);
/// <summary>One resource in one slot of one day (M-21 resource grid): how much the slot holds, how many allocations are still
/// waiting for the Admin, and the peak quantity held at the same time (the capacity rule is per instant, not per day).</summary>
public sealed record ResourceSlotUsageView(string SlotName, int ReservedQuantity, int ApprovedQuantity, int PendingQuantity, int PeakQuantity,
    bool HasConflict);
/// <summary>One resource on one day of the visible period: the day totals plus the per-slot breakdown that the grid shows, and
/// whether any moment of the day is over capacity (GBR-09). Drives the red/amber cells of the resource grid (M-21).</summary>
public sealed record ResourceDayUsageView(DateOnly Date, int ReservedQuantity, int ApprovedQuantity, int PendingQuantity, int PeakQuantity,
    bool HasConflict, IReadOnlyList<AllocationView> Allocations, IReadOnlyList<ResourceSlotUsageView> Slots);
/// <summary>A shared resource with its daily usage across the visible period (M-21 resource grid, "lane").</summary>
public sealed record ResourceLaneView(int ResourceId, string Name, string Type, int TotalQuantity, IReadOnlyList<ResourceDayUsageView> Usages);
public sealed record OpResourceCalendarView(IReadOnlyList<ResourceView> Resources, IReadOnlyList<HallBookingView> Bookings, IReadOnlyList<AllocationView> Allocations,
    IReadOnlyList<ResourceLaneView> Lanes);
public sealed record ConflictView(string ProjectCode, DateTime StartTime, DateTime EndTime, int Quantity);
/// <summary>The allocation request; the time window is not chosen by the caller: every allocation of an event covers
/// the event's slot on the event day (see AllocationSteps.Window).</summary>
public sealed record AllocationCommand(int ResourceId, string ProjectCode, int Quantity);
public sealed record AllocationResult(AllocationView? Allocation, string? Message, ResourceView? Resource, IReadOnlyList<ConflictView> Conflicts)
{
    /// <summary>When the event already holds this resource: the existing allocation, so the screen switches to editing it
    /// instead of adding a second concurrent row for the same event and resource.</summary>
    public AllocationView? Existing { get; init; }
}

public interface IResourceRepository
{
    Task<OpResourceCalendarView> GetCalendarAsync(int managerId, DateOnly from, DateOnly to, int? hallId, string? type, CancellationToken cancellationToken = default);
    Task<AllocationResult?> GetConflictAsync(int managerId, int allocationId, CancellationToken cancellationToken = default);
    /// <summary>One allocation of the caller's events; null otherwise. Writes go through Application/UseCases/Resources.</summary>
    Task<AllocationView?> GetAllocationAsync(int managerId, int allocationId, CancellationToken cancellationToken = default);
    /// <summary>The event's active allocations (every status but Released), or null when the caller does not operate the event.
    /// Used by the allocation dialog and the event's Tài nguyên tab (outside M-21's resource-first calendar).</summary>
    Task<IReadOnlyList<AllocationView>?> GetEventAllocationsAsync(int managerId, string projectCode, CancellationToken cancellationToken = default);
    /// <summary>The shared resource catalog a Manager can allocate from.</summary>
    Task<IReadOnlyList<ResourceView>> GetResourcesAsync(CancellationToken cancellationToken = default);
}

// ── PDF (SDS I.1 QuestPDF) ─────────────────────────────────────────────────
public sealed record PdfTable(string? Heading, IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<string>> Rows);
public sealed record PdfDocumentModel(string Title, string? Subtitle, IReadOnlyList<(string Label, string Value)> Facts, IReadOnlyList<PdfTable> Tables,
    IReadOnlyList<string> Notes);

public interface IPdfGenerator
{
    byte[] Render(PdfDocumentModel model);
}
