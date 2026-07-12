namespace Specimen.Data;

/// <summary>
/// Service that provides the current tenant context for database operations
/// </summary>
public interface ITenantContext
{
    int? TenantId { get; }
    string? UserId { get; }
}

public class TenantContext : ITenantContext
{
    public int? TenantId { get; set; }
    public string? UserId { get; set; }
}
