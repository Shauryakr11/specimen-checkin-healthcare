namespace Specimen.Data.Entities;

/// <summary>
/// Represents a clinic that sends specimens to a lab
/// </summary>
public class Clinic
{
    public int Id { get; set; }

    /// <summary>
    /// Tenant isolation key - every clinic belongs to exactly one lab
    /// </summary>
    public int LabId { get; set; }

    public required string Name { get; set; }
    public required string Code { get; set; }
    public string? Address { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool IsActive { get; set; }

    // Navigation properties
    public Lab Lab { get; set; } = null!;
    public ICollection<Manifest> Manifests { get; set; } = new List<Manifest>();
}
