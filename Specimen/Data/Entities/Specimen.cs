namespace Specimen.Data.Entities;

/// <summary>
/// Represents a specimen bottle in a manifest
/// </summary>
public class Specimen
{
    public int Id { get; set; }
    public int ManifestId { get; set; }

    public required string Code { get; set; }

    /// <summary>
    /// Patient identifier (PHI - must be protected)
    /// </summary>
    public required string PatientId { get; set; }

    /// <summary>
    /// Specimen collection site/body location
    /// </summary>
    public string? Site { get; set; }

    /// <summary>
    /// Healthcare provider who collected the specimen
    /// </summary>
    public string? Provider { get; set; }

    public SpecimenStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ReceivedAt { get; set; }
    public string? ReceivedByUserId { get; set; }
    public DateTime? FlaggedAt { get; set; }
    public string? FlaggedByUserId { get; set; }

    /// <summary>
    /// True if this specimen was added after manifest creation (off-manifest)
    /// </summary>
    public bool IsOffManifest { get; set; }

    // Navigation properties
    public Manifest Manifest { get; set; } = null!;
    public ICollection<CheckInEvent> CheckInEvents { get; set; } = new List<CheckInEvent>();
    public ICollection<Discrepancy> Discrepancies { get; set; } = new List<Discrepancy>();
}

public enum SpecimenStatus
{
    Pending,
    Received,
    Flagged,
    Added
}
