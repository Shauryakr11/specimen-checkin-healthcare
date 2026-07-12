namespace Specimen.Data.Entities;

/// <summary>
/// Represents a discrepancy between the manifest and physical specimens
/// </summary>
public class Discrepancy
{
    public int Id { get; set; }

    /// <summary>
    /// Tenant isolation key - inherited from manifest
    /// </summary>
    public int ManifestId { get; set; }

    public int? SpecimenId { get; set; }
    public DiscrepancyType Type { get; set; }
    public DiscrepancyStatus Status { get; set; }
    public required string Description { get; set; }
    public DateTime CreatedAt { get; set; }
    public required string CreatedByUserId { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public string? ResolvedByUserId { get; set; }
    public string? ResolutionNotes { get; set; }

    // Navigation properties
    public Manifest Manifest { get; set; } = null!;
    public Specimen? Specimen { get; set; }
}

public enum DiscrepancyType
{
    Missing,
    OffManifest,
    Damaged,
    Other
}

public enum DiscrepancyStatus
{
    Open,
    Resolved,
    Escalated
}
