namespace Domain.Entities;

/// <summary>
/// Admin-configured rule (replaces the old hard-coded list) for generating a preparation coordination task from a
/// locked service line: one row per step of a service category. Exactly one timing mode is set: DayOffset+AtTime
/// (days before the event, at a time of day) or MinutesBeforeSlot (minutes before the event's start time).
/// </summary>
public partial class CoordinationTaskRule
{
    public int RuleId { get; set; }

    public string Category { get; set; } = null!;

    /// <summary>Order within the category; also fixes the SourceKey suffix, so reordering can regenerate tasks for events already in progress.</summary>
    public int SortOrder { get; set; }

    /// <summary>Contains "{0}" (the service name) when PerItem is true, and no "{" or "}" otherwise.</summary>
    public string TaskName { get; set; } = null!;

    /// <summary>One task per service line (true) or one task shared by the whole category (false).</summary>
    public bool PerItem { get; set; }

    public string Department { get; set; } = null!;

    public int? DayOffset { get; set; }

    public TimeOnly? AtTime { get; set; }

    public int? MinutesBeforeSlot { get; set; }

    public bool ProofRequired { get; set; }
}
