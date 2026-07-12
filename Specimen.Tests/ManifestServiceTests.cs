using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Specimen.Data;
using Specimen.Data.Entities;
using Specimen.Models;
using Specimen.Services;

namespace Specimen.Tests;

public class ManifestServiceTests
{
    private (ApplicationDbContext context, ManifestService service) CreateService(int? tenantId = 1, string userId = "test-user")
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        var tenantContext = new TenantContext { TenantId = tenantId, UserId = userId };
        var context = new ApplicationDbContext(options, tenantContext);
        var logger = new NullLogger<ManifestService>();
        var service = new ManifestService(context, tenantContext, logger);

        return (context, service);
    }

    [Fact]
    public async Task ReceiveSpecimen_MarksSpecimenAsReceived()
    {
        // Arrange
        var (context, service) = CreateService();

        var lab = new Lab { Name = "Test Lab", Code = "TL", CreatedAt = DateTime.UtcNow, IsActive = true };
        context.Labs.Add(lab);
        await context.SaveChangesAsync();

        var clinic = new Clinic { LabId = lab.Id, Name = "Test  Clinic", Code = "TC", CreatedAt = DateTime.UtcNow, IsActive = true };
        context.Clinics.Add(clinic);
        await context.SaveChangesAsync();

        var manifest = new Manifest
        {
            LabId = lab.Id,
            ClinicId = clinic.Id,
            Code = "MAN-TEST",
            Status = ManifestStatus.InTransit,
            SentAt = DateTime.UtcNow
        };
        context.Manifests.Add(manifest);
        await context.SaveChangesAsync();

        var specimen = new Data.Entities.Specimen
        {
            ManifestId = manifest.Id,
            Code = "SPEC-1",
            PatientId = "PAT-1",
            Status = SpecimenStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };
        context.Specimens.Add(specimen);
        await context.SaveChangesAsync();

        // Act
        var result = await service.ReceiveSpecimenAsync(manifest.Id, specimen.Id);

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Data);
        Assert.Equal(SpecimenStatus.Received, result.Data.Status);

        var updatedSpecimen = await context.Specimens.FindAsync(specimen.Id);
        Assert.Equal(SpecimenStatus.Received, updatedSpecimen!.Status);
        Assert.NotNull(updatedSpecimen.ReceivedAt);
        Assert.Equal("test-user", updatedSpecimen.ReceivedByUserId);

        // Verify manifest was opened
        var updatedManifest = await context.Manifests.FindAsync(manifest.Id);
        Assert.Equal(ManifestStatus.Open, updatedManifest!.Status);

        // Verify audit event was created
        var events = await context.CheckInEvents.Where(e => e.ManifestId == manifest.Id).ToListAsync();
        Assert.Single(events);
        Assert.Equal(CheckInAction.SpecimenReceived, events[0].Action);
    }

    [Fact]
    public async Task ReceiveSpecimen_IsIdempotent()
    {
        // Arrange
        var (context, service) = CreateService();

        var lab = new Lab { Name = "Test Lab", Code = "TL", CreatedAt = DateTime.UtcNow, IsActive = true };
        context.Labs.Add(lab);
        await context.SaveChangesAsync();

        var clinic = new Clinic { LabId = lab.Id, Name = "Test Clinic", Code = "TC", CreatedAt = DateTime.UtcNow, IsActive = true };
        context.Clinics.Add(clinic);
        await context.SaveChangesAsync();

        var manifest = new Manifest
        {
            LabId = lab.Id,
            ClinicId = clinic.Id,
            Code = "MAN-TEST",
            Status = ManifestStatus.Open,
            SentAt = DateTime.UtcNow
        };
        context.Manifests.Add(manifest);
        await context.SaveChangesAsync();

        var specimen = new Data.Entities.Specimen
        {
            ManifestId = manifest.Id,
            Code = "SPEC-1",
            PatientId = "PAT-1",
            Status = SpecimenStatus.Received,
            ReceivedAt = DateTime.UtcNow.AddMinutes(-5),
            ReceivedByUserId = "original-user",
            CreatedAt = DateTime.UtcNow
        };
        context.Specimens.Add(specimen);
        await context.SaveChangesAsync();

        // Act - Receive again
        var result = await service.ReceiveSpecimenAsync(manifest.Id, specimen.Id);

        // Assert - Should succeed without error
        Assert.True(result.Success);
        Assert.Contains("already received", result.Message!);

        // Verify original data wasn't changed
        var updatedSpecimen = await context.Specimens.FindAsync(specimen.Id);
        Assert.Equal("original-user", updatedSpecimen!.ReceivedByUserId);
    }

    [Fact]
    public async Task FlagSpecimen_CreatesDiscrepancy()
    {
        // Arrange
        var (context, service) = CreateService();

        var lab = new Lab { Name = "Test Lab", Code = "TL", CreatedAt = DateTime.UtcNow, IsActive = true };
        context.Labs.Add(lab);
        await context.SaveChangesAsync();

        var clinic = new Clinic { LabId = lab.Id, Name = "Test Clinic", Code = "TC", CreatedAt = DateTime.UtcNow, IsActive = true };
        context.Clinics.Add(clinic);
        await context.SaveChangesAsync();

        var manifest = new Manifest
        {
            LabId = lab.Id,
            ClinicId = clinic.Id,
            Code = "MAN-TEST",
            Status = ManifestStatus.Open,
            SentAt = DateTime.UtcNow
        };
        context.Manifests.Add(manifest);
        await context.SaveChangesAsync();

        var specimen = new Data.Entities.Specimen
        {
            ManifestId = manifest.Id,
            Code = "SPEC-1",
            PatientId = "PAT-1",
            Status = SpecimenStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };
        context.Specimens.Add(specimen);
        await context.SaveChangesAsync();

        // Act
        var result = await service.FlagSpecimenAsMissingAsync(manifest.Id, specimen.Id, "Not in shipment");

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Data);
        Assert.Equal(DiscrepancyType.Missing, result.Data.Type);

        var updatedSpecimen = await context.Specimens.FindAsync(specimen.Id);
        Assert.Equal(SpecimenStatus.Flagged, updatedSpecimen!.Status);
        Assert.NotNull(updatedSpecimen.FlaggedAt);

        var discrepancies = await context.Discrepancies.Where(d => d.ManifestId == manifest.Id).ToListAsync();
        Assert.Single(discrepancies);
        Assert.Equal(DiscrepancyStatus.Open, discrepancies[0].Status);
        Assert.Contains("Not in shipment", discrepancies[0].Description);
    }

    [Fact]
    public async Task CloseManifest_FailsWhenSpecimensPending()
    {
        // Arrange
        var (context, service) = CreateService();

        var lab = new Lab { Name = "Test Lab", Code = "TL", CreatedAt = DateTime.UtcNow, IsActive = true };
        context.Labs.Add(lab);
        await context.SaveChangesAsync();

        var clinic = new Clinic { LabId = lab.Id, Name = "Test Clinic", Code = "TC", CreatedAt = DateTime.UtcNow, IsActive = true };
        context.Clinics.Add(clinic);
        await context.SaveChangesAsync();

        var manifest = new Manifest
        {
            LabId = lab.Id,
            ClinicId = clinic.Id,
            Code = "MAN-TEST",
            Status = ManifestStatus.Open,
            SentAt = DateTime.UtcNow
        };
        context.Manifests.Add(manifest);
        await context.SaveChangesAsync();

        var specimen = new Data.Entities.Specimen
        {
            ManifestId = manifest.Id,
            Code = "SPEC-1",
            PatientId = "PAT-1",
            Status = SpecimenStatus.Pending, // Still pending!
            CreatedAt = DateTime.UtcNow
        };
        context.Specimens.Add(specimen);
        await context.SaveChangesAsync();

        // Act
        var result = await service.CloseManifestAsync(manifest.Id);

        // Assert
        Assert.False(result.Success);
        Assert.Contains("pending", result.Error!.ToLower());

        var updatedManifest = await context.Manifests.FindAsync(manifest.Id);
        Assert.Equal(ManifestStatus.Open, updatedManifest!.Status);
        Assert.Null(updatedManifest.ClosedAt);
    }

    [Fact]
    public async Task CloseManifest_SucceedsWhenAllReconciled()
    {
        // Arrange
        var (context, service) = CreateService();

        var lab = new Lab { Name = "Test Lab", Code = "TL", CreatedAt = DateTime.UtcNow, IsActive = true };
        context.Labs.Add(lab);
        await context.SaveChangesAsync();

        var clinic = new Clinic { LabId = lab.Id, Name = "Test Clinic", Code = "TC", CreatedAt = DateTime.UtcNow, IsActive = true };
        context.Clinics.Add(clinic);
        await context.SaveChangesAsync();

        var manifest = new Manifest
        {
            LabId = lab.Id,
            ClinicId = clinic.Id,
            Code = "MAN-TEST",
            Status = ManifestStatus.Open,
            SentAt = DateTime.UtcNow
        };
        context.Manifests.Add(manifest);
        await context.SaveChangesAsync();

        var specimen1 = new Data.Entities.Specimen
        {
            ManifestId = manifest.Id,
            Code = "SPEC-1",
            PatientId = "PAT-1",
            Status = SpecimenStatus.Received,
            ReceivedAt = DateTime.UtcNow,
            ReceivedByUserId = "test-user",
            CreatedAt = DateTime.UtcNow
        };

        var specimen2 = new Data.Entities.Specimen
        {
            ManifestId = manifest.Id,
            Code = "SPEC-2",
            PatientId = "PAT-2",
            Status = SpecimenStatus.Received,
            ReceivedAt = DateTime.UtcNow,
            ReceivedByUserId = "test-user",
            CreatedAt = DateTime.UtcNow
        };

        context.Specimens.AddRange(specimen1, specimen2);
        await context.SaveChangesAsync();

        // Act
        var result = await service.CloseManifestAsync(manifest.Id);

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Data);
        Assert.Equal(ManifestStatus.Closed, result.Data.Status);

        var updatedManifest = await context.Manifests.FindAsync(manifest.Id);
        Assert.Equal(ManifestStatus.Closed, updatedManifest!.Status);
        Assert.NotNull(updatedManifest.ClosedAt);
        Assert.Equal("test-user", updatedManifest.ClosedByUserId);
    }

    [Fact]
    public async Task CloseManifest_SetsStatusToClosedWithDiscrepancyWhenDiscrepanciesExist()
    {
        // Arrange
        var (context, service) = CreateService();

        var lab = new Lab { Name = "Test Lab", Code = "TL", CreatedAt = DateTime.UtcNow, IsActive = true };
        context.Labs.Add(lab);
        await context.SaveChangesAsync();

        var clinic = new Clinic { LabId = lab.Id, Name = "Test Clinic", Code = "TC", CreatedAt = DateTime.UtcNow, IsActive = true };
        context.Clinics.Add(clinic);
        await context.SaveChangesAsync();

        var manifest = new Manifest
        {
            LabId = lab.Id,
            ClinicId = clinic.Id,
            Code = "MAN-TEST",
            Status = ManifestStatus.Open,
            SentAt = DateTime.UtcNow
        };
        context.Manifests.Add(manifest);
        await context.SaveChangesAsync();

        var specimen = new Data.Entities.Specimen
        {
            ManifestId = manifest.Id,
            Code = "SPEC-1",
            PatientId = "PAT-1",
            Status = SpecimenStatus.Flagged,
            FlaggedAt = DateTime.UtcNow,
            FlaggedByUserId = "test-user",
            CreatedAt = DateTime.UtcNow
        };
        context.Specimens.Add(specimen);
        await context.SaveChangesAsync();

        var discrepancy = new Discrepancy
        {
            ManifestId = manifest.Id,
            SpecimenId = specimen.Id,
            Type = DiscrepancyType.Missing,
            Status = DiscrepancyStatus.Open,
            Description = "Missing specimen",
            CreatedAt = DateTime.UtcNow,
            CreatedByUserId = "test-user"
        };
        context.Discrepancies.Add(discrepancy);
        await context.SaveChangesAsync();

        // Act
        var result = await service.CloseManifestAsync(manifest.Id);

        // Assert
        Assert.True(result.Success);
        Assert.Equal(ManifestStatus.ClosedWithDiscrepancy, result.Data!.Status);

        var updatedManifest = await context.Manifests.FindAsync(manifest.Id);
        Assert.Equal(ManifestStatus.ClosedWithDiscrepancy, updatedManifest!.Status);
    }

    [Fact]
    public async Task AddOffManifestSpecimen_CreatesNewSpecimenAndDiscrepancy()
    {
        // Arrange
        var (context, service) = CreateService();

        var lab = new Lab { Name = "Test Lab", Code = "TL", CreatedAt = DateTime.UtcNow, IsActive = true };
        context.Labs.Add(lab);
        await context.SaveChangesAsync();

        var clinic = new Clinic { LabId = lab.Id, Name = "Test Clinic", Code = "TC", CreatedAt = DateTime.UtcNow, IsActive = true };
        context.Clinics.Add(clinic);
        await context.SaveChangesAsync();

        var manifest = new Manifest
        {
            LabId = lab.Id,
            ClinicId = clinic.Id,
            Code = "MAN-TEST",
            Status = ManifestStatus.Open,
            SentAt = DateTime.UtcNow
        };
        context.Manifests.Add(manifest);
        await context.SaveChangesAsync();

        var request = new AddOffManifestSpecimenRequest
        {
            Code = "SPEC-OFF",
            PatientId = "PAT-999",
            Site = "Unexpected Site",
            Provider = "Dr. Unknown",
            Note = "Found in shipment but not on manifest"
        };

        // Act
        var result = await service.AddOffManifestSpecimenAsync(manifest.Id, request);

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Data);
        Assert.Equal(SpecimenStatus.Added, result.Data.Status);
        Assert.True(result.Data.IsOffManifest);

        var specimens = await context.Specimens.Where(s => s.ManifestId == manifest.Id).ToListAsync();
        Assert.Single(specimens);
        Assert.Equal("SPEC-OFF", specimens[0].Code);
        Assert.True(specimens[0].IsOffManifest);

        var discrepancies = await context.Discrepancies.Where(d => d.ManifestId == manifest.Id).ToListAsync();
        Assert.Single(discrepancies);
        Assert.Equal(DiscrepancyType.OffManifest, discrepancies[0].Type);
    }
}
