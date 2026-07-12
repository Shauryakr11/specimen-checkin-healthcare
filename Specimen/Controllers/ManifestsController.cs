using Microsoft.AspNetCore.Mvc;
using Specimen.Data.Entities;
using Specimen.Models;
using Specimen.Services;

namespace Specimen.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ManifestsController : ControllerBase
{
    private readonly IManifestService _manifestService;
    private readonly ILogger<ManifestsController> _logger;

    public ManifestsController(
        IManifestService manifestService,
        ILogger<ManifestsController> logger)
    {
        _manifestService = manifestService;
        _logger = logger;
    }

    /// <summary>
    /// Get all manifests for the current tenant
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<List<ManifestDto>>> GetManifests([FromQuery] ManifestStatus? status = null)
    {
        try
        {
            var manifests = await _manifestService.GetManifestsAsync(status);
            return Ok(manifests);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving manifests");
            return StatusCode(500, new { error = "An error occurred while retrieving manifests" });
        }
    }

    /// <summary>
    /// Get a specific manifest with all its specimens and discrepancies
    /// </summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<ManifestDto>> GetManifest(int id)
    {
        try
        {
            var manifest = await _manifestService.GetManifestByIdAsync(id);

            if (manifest == null)
            {
                return NotFound(new { error = "Manifest not found or access denied" });
            }

            return Ok(manifest);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving manifest {ManifestId}", id);
            return StatusCode(500, new { error = "An error occurred while retrieving the manifest" });
        }
    }

    /// <summary>
    /// Close a manifest (only allowed when all specimens are reconciled)
    /// </summary>
    [HttpPost("{id}/close")]
    public async Task<ActionResult<ApiResponse<ManifestDto>>> CloseManifest(int id)
    {
        try
        {
            var result = await _manifestService.CloseManifestAsync(id);

            if (!result.Success)
            {
                return BadRequest(result);
            }

            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error closing manifest {ManifestId}", id);
            return StatusCode(500, new ApiResponse<ManifestDto>
            {
                Success = false,
                Error = "An error occurred while closing the manifest"
            });
        }
    }

    /// <summary>
    /// Receive a specimen (mark as physically received)
    /// </summary>
    [HttpPost("{manifestId}/specimens/{specimenId}/receive")]
    public async Task<ActionResult<ApiResponse<SpecimenDto>>> ReceiveSpecimen(int manifestId, int specimenId)
    {
        try
        {
            var result = await _manifestService.ReceiveSpecimenAsync(manifestId, specimenId);

            if (!result.Success)
            {
                return BadRequest(result);
            }

            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error receiving specimen {SpecimenId} in manifest {ManifestId}", specimenId, manifestId);
            return StatusCode(500, new ApiResponse<SpecimenDto>
            {
                Success = false,
                Error = "An error occurred while receiving the specimen"
            });
        }
    }

    /// <summary>
    /// Flag a specimen as missing
    /// </summary>
    [HttpPost("{manifestId}/specimens/{specimenId}/flag")]
    public async Task<ActionResult<ApiResponse<DiscrepancyDto>>> FlagSpecimen(
        int manifestId,
        int specimenId,
        [FromBody] FlagSpecimenRequest request)
    {
        try
        {
            var result = await _manifestService.FlagSpecimenAsMissingAsync(manifestId, specimenId, request.Note);

            if (!result.Success)
            {
                return BadRequest(result);
            }

            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error flagging specimen {SpecimenId} in manifest {ManifestId}", specimenId, manifestId);
            return StatusCode(500, new ApiResponse<DiscrepancyDto>
            {
                Success = false,
                Error = "An error occurred while flagging the specimen"
            });
        }
    }

    /// <summary>
    /// Add an off-manifest specimen (specimen that arrived but wasn't on the manifest)
    /// </summary>
    [HttpPost("{manifestId}/specimens")]
    public async Task<ActionResult<ApiResponse<SpecimenDto>>> AddOffManifestSpecimen(
        int manifestId,
        [FromBody] AddOffManifestSpecimenRequest request)
    {
        try
        {
            var result = await _manifestService.AddOffManifestSpecimenAsync(manifestId, request);

            if (!result.Success)
            {
                return BadRequest(result);
            }

            return CreatedAtAction(
                nameof(GetManifest),
                new { id = manifestId },
                result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding off-manifest specimen to manifest {ManifestId}", manifestId);
            return StatusCode(500, new ApiResponse<SpecimenDto>
            {
                Success = false,
                Error = "An error occurred while adding the specimen"
            });
        }
    }
}
