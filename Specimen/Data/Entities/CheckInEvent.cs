namespace Specimen.Data.Entities;

/// <summary>
/// Immutable audit trail of every check-in action
/// This provides the scan history and ensures HIPAA-compliant audit logging
/// </summary>
public class CheckInEvent
{
    public int Id { get; set; }

    /// <summary>
    /// Tenant isolation key - inherited from manifest
    /// </summary>
    public int ManifestId { get; set; }

    public int? SpecimenId { get; set; }
    public CheckInAction Action { get; set; }
    public required string UserId { get; set; }
    public DateTime OccurredAt { get; set; }
    public string? Notes { get; set; }

    /// <summary>
    /// Snapshot of the specimen code at the time of the event (for audit trail)
    /// </summary>
    public string? SpecimenCode { get; set; }

    // Navigation properties
    public Manifest Manifest { get; set; } = null!;
    public Specimen? Specimen { get; set; }
}

public enum CheckInAction
{
    ManifestOpened,
    SpecimenReceived,
    SpecimenFlagged,
    SpecimenAdded,
    ManifestClosed,
    DiscrepancyResolved
}
