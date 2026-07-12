using Microsoft.EntityFrameworkCore;
using Specimen.Data.Entities;

namespace Specimen.Data;

/// <summary>
/// Application database context with automatic tenant isolation via global query filters
/// </summary>
public class ApplicationDbContext : DbContext
{
    private readonly ITenantContext _tenantContext;

    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options,
        ITenantContext tenantContext) : base(options)
    {
        _tenantContext = tenantContext;
    }

    public DbSet<Lab> Labs => Set<Lab>();
    public DbSet<Clinic> Clinics => Set<Clinic>();
    public DbSet<Manifest> Manifests => Set<Manifest>();
    public DbSet<Entities.Specimen> Specimens => Set<Entities.Specimen>();
    public DbSet<CheckInEvent> CheckInEvents => Set<CheckInEvent>();
    public DbSet<Discrepancy> Discrepancies => Set<Discrepancy>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Configure Lab entity
        modelBuilder.Entity<Lab>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Code).IsUnique();
            entity.Property(e => e.Name).IsRequired().HasMaxLength(200);
            entity.Property(e => e.Code).IsRequired().HasMaxLength(50);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        });

        // Configure Clinic entity with tenant isolation
        modelBuilder.Entity<Clinic>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.LabId, e.Code }).IsUnique();
            entity.Property(e => e.Name).IsRequired().HasMaxLength(200);
            entity.Property(e => e.Code).IsRequired().HasMaxLength(50);
            entity.Property(e => e.Address).HasMaxLength(500);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

            entity.HasOne(e => e.Lab)
                .WithMany(l => l.Clinics)
                .HasForeignKey(e => e.LabId)
                .OnDelete(DeleteBehavior.Restrict);

            // Global query filter for tenant isolation
            entity.HasQueryFilter(e => !_tenantContext.TenantId.HasValue || e.LabId == _tenantContext.TenantId);
        });

        // Configure Manifest entity with tenant isolation
        modelBuilder.Entity<Manifest>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.LabId, e.Code }).IsUnique();
            entity.Property(e => e.Code).IsRequired().HasMaxLength(50);
            entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(50);
            entity.Property(e => e.Notes).HasMaxLength(2000);

            entity.HasOne(e => e.Lab)
                .WithMany(l => l.Manifests)
                .HasForeignKey(e => e.LabId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.Clinic)
                .WithMany(c => c.Manifests)
                .HasForeignKey(e => e.ClinicId)
                .OnDelete(DeleteBehavior.Restrict);

            // Global query filter for tenant isolation
            entity.HasQueryFilter(e => !_tenantContext.TenantId.HasValue || e.LabId == _tenantContext.TenantId);
        });

        // Configure Specimen entity
        modelBuilder.Entity<Entities.Specimen>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.ManifestId, e.Code });
            entity.Property(e => e.Code).IsRequired().HasMaxLength(50);
            entity.Property(e => e.PatientId).IsRequired().HasMaxLength(100);
            entity.Property(e => e.Site).HasMaxLength(100);
            entity.Property(e => e.Provider).HasMaxLength(200);
            entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(50);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

            entity.HasOne(e => e.Manifest)
                .WithMany(m => m.Specimens)
                .HasForeignKey(e => e.ManifestId)
                .OnDelete(DeleteBehavior.Cascade);

            // Tenant isolation via manifest relationship
            entity.HasQueryFilter(e => !_tenantContext.TenantId.HasValue || e.Manifest.LabId == _tenantContext.TenantId);
        });

        // Configure CheckInEvent entity (audit trail)
        modelBuilder.Entity<CheckInEvent>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.ManifestId, e.OccurredAt });
            entity.HasIndex(e => e.SpecimenId);
            entity.Property(e => e.Action).HasConversion<string>().HasMaxLength(50);
            entity.Property(e => e.UserId).IsRequired().HasMaxLength(100);
            entity.Property(e => e.OccurredAt).HasDefaultValueSql("GETUTCDATE()");
            entity.Property(e => e.Notes).HasMaxLength(1000);
            entity.Property(e => e.SpecimenCode).HasMaxLength(50);

            entity.HasOne(e => e.Manifest)
                .WithMany(m => m.CheckInEvents)
                .HasForeignKey(e => e.ManifestId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Specimen)
                .WithMany(s => s.CheckInEvents)
                .HasForeignKey(e => e.SpecimenId)
                .OnDelete(DeleteBehavior.Restrict);

            // Tenant isolation via manifest relationship
            entity.HasQueryFilter(e => !_tenantContext.TenantId.HasValue || e.Manifest.LabId == _tenantContext.TenantId);
        });

        // Configure Discrepancy entity
        modelBuilder.Entity<Discrepancy>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.ManifestId, e.Status });
            entity.Property(e => e.Type).HasConversion<string>().HasMaxLength(50);
            entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(50);
            entity.Property(e => e.Description).IsRequired().HasMaxLength(1000);
            entity.Property(e => e.CreatedByUserId).IsRequired().HasMaxLength(100);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
            entity.Property(e => e.ResolvedByUserId).HasMaxLength(100);
            entity.Property(e => e.ResolutionNotes).HasMaxLength(2000);

            entity.HasOne(e => e.Manifest)
                .WithMany(m => m.Discrepancies)
                .HasForeignKey(e => e.ManifestId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Specimen)
                .WithMany(s => s.Discrepancies)
                .HasForeignKey(e => e.SpecimenId)
                .OnDelete(DeleteBehavior.Restrict);

            // Tenant isolation via manifest relationship
            entity.HasQueryFilter(e => !_tenantContext.TenantId.HasValue || e.Manifest.LabId == _tenantContext.TenantId);
        });
    }

    public override int SaveChanges()
    {
        ValidateTenantIsolation();
        return base.SaveChanges();
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ValidateTenantIsolation();
        return await base.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Validates that all tenant-owned entities being saved have the correct TenantId
    /// This is a critical security measure to prevent tenant data leakage
    /// </summary>
    private void ValidateTenantIsolation()
    {
        if (!_tenantContext.TenantId.HasValue)
        {
            return; // Allow operations without tenant context (e.g., seeding, admin operations)
        }

        var tenantId = _tenantContext.TenantId.Value;

        // Validate all tenant-owned entities
        var clinicsToSave = ChangeTracker.Entries<Clinic>()
            .Where(e => e.State == EntityState.Added || e.State == EntityState.Modified)
            .Select(e => e.Entity);

        foreach (var clinic in clinicsToSave)
        {
            if (clinic.LabId != tenantId)
            {
                throw new InvalidOperationException($"Attempted to save Clinic with LabId {clinic.LabId} while in tenant context {tenantId}");
            }
        }

        var manifestsToSave = ChangeTracker.Entries<Manifest>()
            .Where(e => e.State == EntityState.Added || e.State == EntityState.Modified)
            .Select(e => e.Entity);

        foreach (var manifest in manifestsToSave)
        {
            if (manifest.LabId != tenantId)
            {
                throw new InvalidOperationException($"Attempted to save Manifest with LabId {manifest.LabId} while in tenant context {tenantId}");
            }
        }
    }
}
