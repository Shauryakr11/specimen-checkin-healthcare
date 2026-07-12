using Specimen.Data.Entities;

namespace Specimen.Models;

public class ManifestDto
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public required string ClinicName { get; set; }
    public ManifestStatus Status { get; set; }
    public DateTime SentAt { get; set; }
    public DateTime? ReceivedAt { get; set; }
    public DateTime? ClosedAt { get; set; }

    public int TotalSpecimens { get; set; }
    public int ReceivedCount { get; set; }
    public int PendingCount { get; set; }
    public int FlaggedCount { get; set; }
    public int DiscrepancyCount { get; set; }

    public List<SpecimenDto>? Specimens { get; set; }
    public List<DiscrepancyDto>? Discrepancies { get; set; }
}

public class SpecimenDto
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public required string PatientId { get; set; }
    public string? Site { get; set; }
    public string? Provider { get; set; }
    public SpecimenStatus Status { get; set; }
    public bool IsOffManifest { get; set; }
    public DateTime? ReceivedAt { get; set; }
    public DateTime? FlaggedAt { get; set; }
}

public class DiscrepancyDto
{
    public int Id { get; set; }
    public DiscrepancyType Type { get; set; }
    public DiscrepancyStatus Status { get; set; }
    public required string Description { get; set; }
    public DateTime CreatedAt { get; set; }
    public int? SpecimenId { get; set; }
    public string? SpecimenCode { get; set; }
}

public class ReceiveSpecimenRequest
{
    public required string SpecimenCode { get; set; }
}

public class FlagSpecimenRequest
{
    public required string Note { get; set; }
}

public class AddOffManifestSpecimenRequest
{
    public required string Code { get; set; }
    public required string PatientId { get; set; }
    public string? Site { get; set; }
    public string? Provider { get; set; }
    public required string Note { get; set; }
}

public class ApiResponse<T>
{
    public bool Success { get; set; }
    public T? Data { get; set; }
    public string? Error { get; set; }
    public string? Message { get; set; }
}
