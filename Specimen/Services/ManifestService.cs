using Microsoft.EntityFrameworkCore;
using Specimen.Data;
using Specimen.Data.Entities;
using Specimen.Models;

namespace Specimen.Services;

public interface IManifestService
{
    Task<List<ManifestDto>> GetManifestsAsync(ManifestStatus? status = null);
    Task<ManifestDto?> GetManifestByIdAsync(int manifestId);
    Task<ApiResponse<SpecimenDto>> ReceiveSpecimenAsync(int manifestId, int specimenId);
    Task<ApiResponse<DiscrepancyDto>> FlagSpecimenAsMissingAsync(int manifestId, int specimenId, string note);
    Task<ApiResponse<SpecimenDto>> AddOffManifestSpecimenAsync(int manifestId, AddOffManifestSpecimenRequest request);
    Task<ApiResponse<ManifestDto>> CloseManifestAsync(int manifestId);
}

public class ManifestService : IManifestService
{
    private readonly ApplicationDbContext _context;
    private readonly ITenantContext _tenantContext;
    private readonly ILogger<ManifestService> _logger;

    public ManifestService(
        ApplicationDbContext context,
        ITenantContext tenantContext,
        ILogger<ManifestService> logger)
    {
        _context = context;
        _tenantContext = tenantContext;
        _logger = logger;
    }

    public async Task<List<ManifestDto>> GetManifestsAsync(ManifestStatus? status = null)
    {
        var query = _context.Manifests
            .Include(m => m.Clinic)
            .AsQueryable();

        if (status.HasValue)
        {
            query = query.Where(m => m.Status == status.Value);
        }

        var manifests = await query
            .OrderByDescending(m => m.SentAt)
            .ToListAsync();

        var manifestDtos = new List<ManifestDto>();

        foreach (var manifest in manifests)
        {
            var specimens = await _context.Specimens
                .Where(s => s.ManifestId == manifest.Id)
                .ToListAsync();

            var discrepancies = await _context.Discrepancies
                .Where(d => d.ManifestId == manifest.Id && d.Status == DiscrepancyStatus.Open)
                .CountAsync();

            manifestDtos.Add(new ManifestDto
            {
                Id = manifest.Id,
                Code = manifest.Code,
                ClinicName = manifest.Clinic.Name,
                Status = manifest.Status,
                SentAt = manifest.SentAt,
                ReceivedAt = manifest.ReceivedAt,
                ClosedAt = manifest.ClosedAt,
                TotalSpecimens = specimens.Count,
                ReceivedCount = specimens.Count(s => s.Status == SpecimenStatus.Received),
                PendingCount = specimens.Count(s => s.Status == SpecimenStatus.Pending),
                FlaggedCount = specimens.Count(s => s.Status == SpecimenStatus.Flagged),
                DiscrepancyCount = discrepancies
            });
        }

        return manifestDtos;
    }

    public async Task<ManifestDto?> GetManifestByIdAsync(int manifestId)
    {
        var manifest = await _context.Manifests
            .Include(m => m.Clinic)
            .FirstOrDefaultAsync(m => m.Id == manifestId);

        if (manifest == null)
        {
            return null;
        }

        var specimens = await _context.Specimens
            .Where(s => s.ManifestId == manifestId)
            .OrderBy(s => s.Code)
            .ToListAsync();

        var discrepancies = await _context.Discrepancies
            .Include(d => d.Specimen)
            .Where(d => d.ManifestId == manifestId)
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync();

        return new ManifestDto
        {
            Id = manifest.Id,
            Code = manifest.Code,
            ClinicName = manifest.Clinic.Name,
            Status = manifest.Status,
            SentAt = manifest.SentAt,
            ReceivedAt = manifest.ReceivedAt,
            ClosedAt = manifest.ClosedAt,
            TotalSpecimens = specimens.Count,
            ReceivedCount = specimens.Count(s => s.Status == SpecimenStatus.Received),
            PendingCount = specimens.Count(s => s.Status == SpecimenStatus.Pending),
            FlaggedCount = specimens.Count(s => s.Status == SpecimenStatus.Flagged),
            DiscrepancyCount = discrepancies.Count(d => d.Status == DiscrepancyStatus.Open),
            Specimens = specimens.Select(s => new SpecimenDto
            {
                Id = s.Id,
                Code = s.Code,
                PatientId = s.PatientId,
                Site = s.Site,
                Provider = s.Provider,
                Status = s.Status,
                IsOffManifest = s.IsOffManifest,
                ReceivedAt = s.ReceivedAt,
                FlaggedAt = s.FlaggedAt
            }).ToList(),
            Discrepancies = discrepancies.Select(d => new DiscrepancyDto
            {
                Id = d.Id,
                Type = d.Type,
                Status = d.Status,
                Description = d.Description,
                CreatedAt = d.CreatedAt,
                SpecimenId = d.SpecimenId,
                SpecimenCode = d.Specimen?.Code
            }).ToList()
        };
    }

    public async Task<ApiResponse<SpecimenDto>> ReceiveSpecimenAsync(int manifestId, int specimenId)
    {
        var manifest = await _context.Manifests.FindAsync(manifestId);
        if (manifest == null)
        {
            return new ApiResponse<SpecimenDto>
            {
                Success = false,
                Error = "Manifest not found"
            };
        }

        if (manifest.Status == ManifestStatus.Closed || manifest.Status == ManifestStatus.ClosedWithDiscrepancy)
        {
            return new ApiResponse<SpecimenDto>
            {
                Success = false,
                Error = "Cannot receive specimens for a closed manifest"
            };
        }

        var specimen = await _context.Specimens
            .FirstOrDefaultAsync(s => s.Id == specimenId && s.ManifestId == manifestId);

        if (specimen == null)
        {
            return new ApiResponse<SpecimenDto>
            {
                Success = false,
                Error = "Specimen not found in this manifest"
            };
        }

        // Idempotent: if already received, just return success
        if (specimen.Status == SpecimenStatus.Received)
        {
            _logger.LogInformation("Specimen {SpecimenId} already received (idempotent operation)", specimenId);

            return new ApiResponse<SpecimenDto>
            {
                Success = true,
                Message = "Specimen already received",
                Data = MapSpecimenToDto(specimen)
            };
        }

        // Update specimen status
        specimen.Status = SpecimenStatus.Received;
        specimen.ReceivedAt = DateTime.UtcNow;
        specimen.ReceivedByUserId = _tenantContext.UserId ?? "system";

        // Open the manifest if it's in InTransit status
        if (manifest.Status == ManifestStatus.InTransit)
        {
            manifest.Status = ManifestStatus.Open;
            manifest.ReceivedAt = DateTime.UtcNow;
        }

        // Create audit event
        var checkInEvent = new CheckInEvent
        {
            ManifestId = manifestId,
            SpecimenId = specimenId,
            Action = CheckInAction.SpecimenReceived,
            UserId = _tenantContext.UserId ?? "system",
            OccurredAt = DateTime.UtcNow,
            SpecimenCode = specimen.Code
        };

        _context.CheckInEvents.Add(checkInEvent);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Specimen {SpecimenId} received in manifest {ManifestId}", specimenId, manifestId);

        return new ApiResponse<SpecimenDto>
        {
            Success = true,
            Message = "Specimen received successfully",
            Data = MapSpecimenToDto(specimen)
        };
    }

    public async Task<ApiResponse<DiscrepancyDto>> FlagSpecimenAsMissingAsync(int manifestId, int specimenId, string note)
    {
        var manifest = await _context.Manifests.FindAsync(manifestId);
        if (manifest == null)
        {
            return new ApiResponse<DiscrepancyDto>
            {
                Success = false,
                Error = "Manifest not found"
            };
        }

        if (manifest.Status == ManifestStatus.Closed || manifest.Status == ManifestStatus.ClosedWithDiscrepancy)
        {
            return new ApiResponse<DiscrepancyDto>
            {
                Success = false,
                Error = "Cannot flag specimens for a closed manifest"
            };
        }

        var specimen = await _context.Specimens
            .FirstOrDefaultAsync(s => s.Id == specimenId && s.ManifestId == manifestId);

        if (specimen == null)
        {
            return new ApiResponse<DiscrepancyDto>
            {
                Success = false,
                Error = "Specimen not found in this manifest"
            };
        }

        if (specimen.Status == SpecimenStatus.Received)
        {
            return new ApiResponse<DiscrepancyDto>
            {
                Success = false,
                Error = "Cannot flag a specimen that has already been received"
            };
        }

        // Update specimen status
        specimen.Status = SpecimenStatus.Flagged;
        specimen.FlaggedAt = DateTime.UtcNow;
        specimen.FlaggedByUserId = _tenantContext.UserId ?? "system";

        // Create discrepancy
        var discrepancy = new Discrepancy
        {
            ManifestId = manifestId,
            SpecimenId = specimenId,
            Type = DiscrepancyType.Missing,
            Status = DiscrepancyStatus.Open,
            Description = $"Specimen {specimen.Code} is missing. {note}",
            CreatedAt = DateTime.UtcNow,
            CreatedByUserId = _tenantContext.UserId ?? "system"
        };

        _context.Discrepancies.Add(discrepancy);

        // Create audit event
        var checkInEvent = new CheckInEvent
        {
            ManifestId = manifestId,
            SpecimenId = specimenId,
            Action = CheckInAction.SpecimenFlagged,
            UserId = _tenantContext.UserId ?? "system",
            OccurredAt = DateTime.UtcNow,
            SpecimenCode = specimen.Code,
            Notes = note
        };

        _context.CheckInEvents.Add(checkInEvent);
        await _context.SaveChangesAsync();

        _logger.LogWarning("Specimen {SpecimenId} flagged as missing in manifest {ManifestId}", specimenId, manifestId);

        return new ApiResponse<DiscrepancyDto>
        {
            Success = true,
            Message = "Specimen flagged as missing",
            Data = new DiscrepancyDto
            {
                Id = discrepancy.Id,
                Type = discrepancy.Type,
                Status = discrepancy.Status,
                Description = discrepancy.Description,
                CreatedAt = discrepancy.CreatedAt,
                SpecimenId = discrepancy.SpecimenId,
                SpecimenCode = specimen.Code
            }
        };
    }

    public async Task<ApiResponse<SpecimenDto>> AddOffManifestSpecimenAsync(int manifestId, AddOffManifestSpecimenRequest request)
    {
        var manifest = await _context.Manifests.FindAsync(manifestId);
        if (manifest == null)
        {
            return new ApiResponse<SpecimenDto>
            {
                Success = false,
                Error = "Manifest not found"
            };
        }

        if (manifest.Status == ManifestStatus.Closed || manifest.Status == ManifestStatus.ClosedWithDiscrepancy)
        {
            return new ApiResponse<SpecimenDto>
            {
                Success = false,
                Error = "Cannot add specimens to a closed manifest"
            };
        }

        // Check if specimen code already exists in this manifest
        var existingSpecimen = await _context.Specimens
            .FirstOrDefaultAsync(s => s.ManifestId == manifestId && s.Code == request.Code);

        if (existingSpecimen != null)
        {
            return new ApiResponse<SpecimenDto>
            {
                Success = false,
                Error = "A specimen with this code already exists in the manifest"
            };
        }

        // Create new specimen
        var specimen = new Data.Entities.Specimen
        {
            ManifestId = manifestId,
            Code = request.Code,
            PatientId = request.PatientId,
            Site = request.Site,
            Provider = request.Provider,
            Status = SpecimenStatus.Added,
            IsOffManifest = true,
            CreatedAt = DateTime.UtcNow,
            ReceivedAt = DateTime.UtcNow,
            ReceivedByUserId = _tenantContext.UserId ?? "system"
        };

        _context.Specimens.Add(specimen);

        // Create discrepancy
        var discrepancy = new Discrepancy
        {
            ManifestId = manifestId,
            SpecimenId = specimen.Id,
            Type = DiscrepancyType.OffManifest,
            Status = DiscrepancyStatus.Open,
            Description = $"Off-manifest specimen {request.Code} added. {request.Note}",
            CreatedAt = DateTime.UtcNow,
            CreatedByUserId = _tenantContext.UserId ?? "system"
        };

        _context.Discrepancies.Add(discrepancy);

        // Create audit event
        var checkInEvent = new CheckInEvent
        {
            ManifestId = manifestId,
            SpecimenId = specimen.Id,
            Action = CheckInAction.SpecimenAdded,
            UserId = _tenantContext.UserId ?? "system",
            OccurredAt = DateTime.UtcNow,
            SpecimenCode = specimen.Code,
            Notes = request.Note
        };

        _context.CheckInEvents.Add(checkInEvent);
        await _context.SaveChangesAsync();

        _logger.LogWarning("Off-manifest specimen {SpecimenCode} added to manifest {ManifestId}", request.Code, manifestId);

        return new ApiResponse<SpecimenDto>
        {
            Success = true,
            Message = "Off-manifest specimen added",
            Data = MapSpecimenToDto(specimen)
        };
    }

    public async Task<ApiResponse<ManifestDto>> CloseManifestAsync(int manifestId)
    {
        var manifest = await _context.Manifests
            .Include(m => m.Clinic)
            .FirstOrDefaultAsync(m => m.Id == manifestId);

        if (manifest == null)
        {
            return new ApiResponse<ManifestDto>
            {
                Success = false,
                Error = "Manifest not found"
            };
        }

        if (manifest.Status == ManifestStatus.Closed || manifest.Status == ManifestStatus.ClosedWithDiscrepancy)
        {
            return new ApiResponse<ManifestDto>
            {
                Success = false,
                Error = "Manifest is already closed"
            };
        }

        // Check if all specimens are either received or flagged
        var specimens = await _context.Specimens
            .Where(s => s.ManifestId == manifestId)
            .ToListAsync();

        bool hasDiscrepancies = await _context.Discrepancies
            .AnyAsync(d => d.ManifestId == manifestId && d.Status == DiscrepancyStatus.Open);

        bool allReconciled = specimens.All(s =>
            s.Status == SpecimenStatus.Received ||
            s.Status == SpecimenStatus.Flagged ||
            s.Status == SpecimenStatus.Added);

        if (!allReconciled)
        {
            var pendingCount = specimens.Count(s => s.Status == SpecimenStatus.Pending);
            return new ApiResponse<ManifestDto>
            {
                Success = false,
                Error = $"Cannot close manifest: {pendingCount} specimen(s) still pending"
            };
        }

        // Close the manifest
        manifest.Status = hasDiscrepancies ? ManifestStatus.ClosedWithDiscrepancy : ManifestStatus.Closed;
        manifest.ClosedAt = DateTime.UtcNow;
        manifest.ClosedByUserId = _tenantContext.UserId ?? "system";

        // Create audit event
        var checkInEvent = new CheckInEvent
        {
            ManifestId = manifestId,
            Action = CheckInAction.ManifestClosed,
            UserId = _tenantContext.UserId ?? "system",
            OccurredAt = DateTime.UtcNow,
            Notes = hasDiscrepancies ? "Closed with discrepancies" : "Closed successfully"
        };

        _context.CheckInEvents.Add(checkInEvent);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Manifest {ManifestId} closed with status {Status}", manifestId, manifest.Status);

        var manifestDto = await GetManifestByIdAsync(manifestId);
        return new ApiResponse<ManifestDto>
        {
            Success = true,
            Message = $"Manifest closed {(hasDiscrepancies ? "with discrepancies" : "successfully")}",
            Data = manifestDto
        };
    }

    private static SpecimenDto MapSpecimenToDto(Data.Entities.Specimen specimen)
    {
        return new SpecimenDto
        {
            Id = specimen.Id,
            Code = specimen.Code,
            PatientId = specimen.PatientId,
            Site = specimen.Site,
            Provider = specimen.Provider,
            Status = specimen.Status,
            IsOffManifest = specimen.IsOffManifest,
            ReceivedAt = specimen.ReceivedAt,
            FlaggedAt = specimen.FlaggedAt
        };
    }
}
