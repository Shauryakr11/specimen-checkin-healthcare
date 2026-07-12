namespace Specimen.Data.Entities;

/// <summary>
/// Represents a manifest - an itemized list of specimen bottles in a shipment
/// </summary>
public class Manifest
{
    public int Id { get; set; }

    /// <summary>
    /// Tenant isolation key - every manifest belongs to exactly one lab
    /// </summary>
    public int LabId { get; set; }

    public int ClinicId { get; set; }
    public required string Code { get; set; }
    public ManifestStatus Status { get; set; }
    public DateTime SentAt { get; set; }
    public DateTime? ReceivedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public string? ClosedByUserId { get; set; }
    public string? Notes { get; set; }

    // Navigation properties
    public Lab Lab { get; set; } = null!;
    public Clinic Clinic { get; set; } = null!;
    public ICollection<Data.Entities.Specimen> Specimens { get; set; } = new List<Data.Entities.Specimen>();
    public ICollection<CheckInEvent> CheckInEvents { get; set; } = new List<CheckInEvent>();
    public ICollection<Discrepancy> Discrepancies { get; set; } = new List<Discrepancy>();
}

public enum ManifestStatus
{
    InTransit,
    Open,
    Closed,
    ClosedWithDiscrepancy
}
