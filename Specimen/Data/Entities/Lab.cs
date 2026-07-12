namespace Specimen.Data.Entities;

/// <summary>
/// Represents a pathology lab (tenant root entity)
/// </summary>
public class Lab
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Code { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool IsActive { get; set; }

    // Navigation properties
    public ICollection<Clinic> Clinics { get; set; } = new List<Clinic>();
    public ICollection<Manifest> Manifests { get; set; } = new List<Manifest>();
}
