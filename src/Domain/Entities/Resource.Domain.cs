namespace Domain.Entities;

public partial class Resource
{
    /// <summary>Allocatable, shown in the Manager's picker (RESOURCE-STATUS, outside the SRS).</summary>
    public const string Active = "Active";
    /// <summary>Broken or under repair: existing allocations stay, no new one is accepted.</summary>
    public const string Maintenance = "Maintenance";
    /// <summary>Disposed of; kept only for history.</summary>
    public const string Retired = "Retired";

    /// <summary>A new type of shared equipment; name, type and quantity already checked (ResourceAllocationPolicy.ValidateCatalog).</summary>
    public static Resource Create(string name, string type, int totalQuantity) => new()
    {
        Name = name, Type = type, TotalQuantity = totalQuantity, Status = Active
    };

    public void Edit(string name, string type, int totalQuantity)
    {
        Name = name;
        Type = type;
        TotalQuantity = totalQuantity;
    }

    /// <summary>Note cleared when the status comes back to Active with none.</summary>
    public void SetStatus(string status, string? note)
    {
        Status = status;
        StatusNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }
}
