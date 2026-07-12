using Microsoft.EntityFrameworkCore;
using Specimen.Data.Entities;

namespace Specimen.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(ApplicationDbContext context)
    {
        // Check if already seeded
        if (await context.Labs.AnyAsync())
        {
            return;
        }

        // Create Labs (Tenants)
        var pathLabPro = new Lab
        {
            Name = "PathLab Pro Diagnostics",
            Code = "PLP",
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        };

        var medicalLab = new Lab
        {
            Name = "Medical Lab Solutions",
            Code = "MLS",
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        };

        context.Labs.AddRange(pathLabPro, medicalLab);
        await context.SaveChangesAsync();

        // Create Clinics for PathLab Pro
        var stJohnsClinic = new Clinic
        {
            LabId = pathLabPro.Id,
            Name = "St. John's Medical Center",
            Code = "SJMC",
            Address = "123 Healthcare Ave, Seattle, WA",
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        };

        var cityHealthClinic = new Clinic
        {
            LabId = pathLabPro.Id,
            Name = "City Health Clinic",
            Code = "CHC",
            Address = "456 Wellness Blvd, Seattle, WA",
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        };

        // Create Clinics for Medical Lab
        var northsideHospital = new Clinic
        {
            LabId = medicalLab.Id,
            Name = "Northside Hospital",
            Code = "NSH",
            Address = "789 Medical Plaza, Portland, OR",
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        };

        context.Clinics.AddRange(stJohnsClinic, cityHealthClinic, northsideHospital);
        await context.SaveChangesAsync();

        // Create Manifests for PathLab Pro

        // Manifest 1: In Transit (not yet opened)
        var manifest1 = new Manifest
        {
            LabId = pathLabPro.Id,
            ClinicId = stJohnsClinic.Id,
            Code = "MAN-2024-001",
            Status = ManifestStatus.InTransit,
            SentAt = DateTime.UtcNow.AddHours(-2),
            Notes = "Routine specimens from morning rounds"
        };

        // Manifest 2: Open (actively being checked in)
        var manifest2 = new Manifest
        {
            LabId = pathLabPro.Id,
            ClinicId = stJohnsClinic.Id,
            Code = "MAN-2024-002",
            Status = ManifestStatus.Open,
            SentAt = DateTime.UtcNow.AddHours(-4),
            ReceivedAt = DateTime.UtcNow.AddHours(-1),
            Notes = "Contains urgent specimens"
        };

        // Manifest 3: Closed with no discrepancies
        var manifest3 = new Manifest
        {
            LabId = pathLabPro.Id,
            ClinicId = cityHealthClinic.Id,
            Code = "MAN-2024-003",
            Status = ManifestStatus.Closed,
            SentAt = DateTime.UtcNow.AddDays(-1),
            ReceivedAt = DateTime.UtcNow.AddDays(-1).AddHours(2),
            ClosedAt = DateTime.UtcNow.AddDays(-1).AddHours(3)
        };

        // Manifest 4: Closed with discrepancies
        var manifest4 = new Manifest
        {
            LabId = pathLabPro.Id,
            ClinicId = cityHealthClinic.Id,
            Code = "MAN-2024-004",
            Status = ManifestStatus.ClosedWithDiscrepancy,
            SentAt = DateTime.UtcNow.AddDays(-2),
            ReceivedAt = DateTime.UtcNow.AddDays(-2).AddHours(1),
            ClosedAt = DateTime.UtcNow.AddDays(-2).AddHours(4)
        };

        // Manifest 5: For Medical Lab (different tenant)
        var manifest5 = new Manifest
        {
            LabId = medicalLab.Id,
            ClinicId = northsideHospital.Id,
            Code = "MAN-2024-101",
            Status = ManifestStatus.Open,
            SentAt = DateTime.UtcNow.AddHours(-3),
            ReceivedAt = DateTime.UtcNow.AddHours(-1)
        };

        context.Manifests.AddRange(manifest1, manifest2, manifest3, manifest4, manifest5);
        await context.SaveChangesAsync();

        // Create Specimens for Manifest 1 (all pending)
        var m1specimens = new[]
        {
            new Entities.Specimen { ManifestId = manifest1.Id, Code = "SPEC-001", PatientId = "PAT-1001", Site = "Liver", Provider = "Dr. Smith", Status = SpecimenStatus.Pending, CreatedAt = DateTime.UtcNow.AddHours(-2) },
            new Entities.Specimen { ManifestId = manifest1.Id, Code = "SPEC-002", PatientId = "PAT-1002", Site = "Kidney", Provider = "Dr. Johnson", Status = SpecimenStatus.Pending, CreatedAt = DateTime.UtcNow.AddHours(-2) },
            new Entities.Specimen { ManifestId = manifest1.Id, Code = "SPEC-003", PatientId = "PAT-1003", Site = "Lung", Provider = "Dr. Williams", Status = SpecimenStatus.Pending, CreatedAt = DateTime.UtcNow.AddHours(-2) }
        };

        // Create Specimens for Manifest 2 (mixed states - demonstrates active check-in)
        var m2specimens = new[]
        {
            new Entities.Specimen { ManifestId = manifest2.Id, Code = "SPEC-101", PatientId = "PAT-2001", Site = "Skin", Provider = "Dr. Brown", Status = SpecimenStatus.Received, CreatedAt = DateTime.UtcNow.AddHours(-4), ReceivedAt = DateTime.UtcNow.AddMinutes(-30), ReceivedByUserId = "tech1" },
            new Entities.Specimen { ManifestId = manifest2.Id, Code = "SPEC-102", PatientId = "PAT-2002", Site = "Colon", Provider = "Dr. Davis", Status = SpecimenStatus.Received, CreatedAt = DateTime.UtcNow.AddHours(-4), ReceivedAt = DateTime.UtcNow.AddMinutes(-25), ReceivedByUserId = "tech1" },
            new Entities.Specimen { ManifestId = manifest2.Id, Code = "SPEC-103", PatientId = "PAT-2003", Site = "Breast", Provider = "Dr. Miller", Status = SpecimenStatus.Pending, CreatedAt = DateTime.UtcNow.AddHours(-4) },
            new Entities.Specimen { ManifestId = manifest2.Id, Code = "SPEC-104", PatientId = "PAT-2004", Site = "Prostate", Provider = "Dr. Wilson", Status = SpecimenStatus.Pending, CreatedAt = DateTime.UtcNow.AddHours(-4) },
            new Entities.Specimen { ManifestId = manifest2.Id, Code = "SPEC-105", PatientId = "PAT-2005", Site = "Thyroid", Provider = "Dr. Taylor", Status = SpecimenStatus.Flagged, CreatedAt = DateTime.UtcNow.AddHours(-4), FlaggedAt = DateTime.UtcNow.AddMinutes(-20), FlaggedByUserId = "tech1" }
        };

        // Create Specimens for Manifest 3 (all received - clean closure)
        var m3specimens = new[]
        {
            new Entities.Specimen { ManifestId = manifest3.Id, Code = "SPEC-201", PatientId = "PAT-3001", Site = "Blood", Provider = "Dr. Anderson", Status = SpecimenStatus.Received, CreatedAt = DateTime.UtcNow.AddDays(-1), ReceivedAt = DateTime.UtcNow.AddDays(-1).AddHours(2), ReceivedByUserId = "tech2" },
            new Entities.Specimen { ManifestId = manifest3.Id, Code = "SPEC-202", PatientId = "PAT-3002", Site = "Urine", Provider = "Dr. Thomas", Status = SpecimenStatus.Received, CreatedAt = DateTime.UtcNow.AddDays(-1), ReceivedAt = DateTime.UtcNow.AddDays(-1).AddHours(2), ReceivedByUserId = "tech2" }
        };

        // Create Specimens for Manifest 4 (closed with discrepancies)
        var m4specimens = new[]
        {
            new Entities.Specimen { ManifestId = manifest4.Id, Code = "SPEC-301", PatientId = "PAT-4001", Site = "Bone", Provider = "Dr. Jackson", Status = SpecimenStatus.Received, CreatedAt = DateTime.UtcNow.AddDays(-2), ReceivedAt = DateTime.UtcNow.AddDays(-2).AddHours(2), ReceivedByUserId = "tech3" },
            new Entities.Specimen { ManifestId = manifest4.Id, Code = "SPEC-302", PatientId = "PAT-4002", Site = "Brain", Provider = "Dr. White", Status = SpecimenStatus.Flagged, CreatedAt = DateTime.UtcNow.AddDays(-2), FlaggedAt = DateTime.UtcNow.AddDays(-2).AddHours(3), FlaggedByUserId = "tech3" },
            new Entities.Specimen { ManifestId = manifest4.Id, Code = "SPEC-999", PatientId = "PAT-4099", Site = "Heart", Provider = "Dr. Harris", Status = SpecimenStatus.Added, CreatedAt = DateTime.UtcNow.AddDays(-2).AddHours(3), ReceivedAt = DateTime.UtcNow.AddDays(-2).AddHours(3), ReceivedByUserId = "tech3", IsOffManifest = true }
        };

        // Create Specimens for Manifest 5 (different tenant)
        var m5specimens = new[]
        {
            new Entities.Specimen { ManifestId = manifest5.Id, Code = "SPEC-501", PatientId = "PAT-5001", Site = "Cervical", Provider = "Dr. Martin", Status = SpecimenStatus.Received, CreatedAt = DateTime.UtcNow.AddHours(-3), ReceivedAt = DateTime.UtcNow.AddHours(-1), ReceivedByUserId = "tech4" },
            new Entities.Specimen { ManifestId = manifest5.Id, Code = "SPEC-502", PatientId = "PAT-5002", Site = "Gastric", Provider = "Dr. Lee", Status = SpecimenStatus.Pending, CreatedAt = DateTime.UtcNow.AddHours(-3) }
        };

        context.Specimens.AddRange(m1specimens);
        context.Specimens.AddRange(m2specimens);
        context.Specimens.AddRange(m3specimens);
        context.Specimens.AddRange(m4specimens);
        context.Specimens.AddRange(m5specimens);
        await context.SaveChangesAsync();

        // Create Discrepancies for Manifest 2 (flagged specimen)
        var d1 = new Discrepancy
        {
            ManifestId = manifest2.Id,
            SpecimenId = m2specimens[4].Id,
            Type = DiscrepancyType.Missing,
            Status = DiscrepancyStatus.Open,
            Description = "Specimen SPEC-105 not found in shipment. Container may have been misplaced at clinic.",
            CreatedAt = DateTime.UtcNow.AddMinutes(-20),
            CreatedByUserId = "tech1"
        };

        // Create Discrepancies for Manifest 4 (closed with discrepancies)
        var d2 = new Discrepancy
        {
            ManifestId = manifest4.Id,
            SpecimenId = m4specimens[1].Id,
            Type = DiscrepancyType.Missing,
            Status = DiscrepancyStatus.Resolved,
            Description = "Specimen SPEC-302 missing from shipment.",
            CreatedAt = DateTime.UtcNow.AddDays(-2).AddHours(3),
            CreatedByUserId = "tech3",
            ResolvedAt = DateTime.UtcNow.AddDays(-2).AddHours(4),
            ResolvedByUserId = "supervisor1",
            ResolutionNotes = "Clinic confirmed specimen will arrive in next shipment."
        };

        var d3 = new Discrepancy
        {
            ManifestId = manifest4.Id,
            SpecimenId = m4specimens[2].Id,
            Type = DiscrepancyType.OffManifest,
            Status = DiscrepancyStatus.Resolved,
            Description = "Off-manifest specimen SPEC-999 received. Not listed on original manifest.",
            CreatedAt = DateTime.UtcNow.AddDays(-2).AddHours(3),
            CreatedByUserId = "tech3",
            ResolvedAt = DateTime.UtcNow.AddDays(-2).AddHours(4),
            ResolvedByUserId = "supervisor1",
            ResolutionNotes = "Clinic confirmed specimen was added to shipment after manifest was printed."
        };

        context.Discrepancies.AddRange(d1, d2, d3);
        await context.SaveChangesAsync();

        // Create Check-in Events (audit trail)
        var events = new[]
        {
            // Manifest 2 events
            new CheckInEvent { ManifestId = manifest2.Id, Action = CheckInAction.ManifestOpened, UserId = "tech1", OccurredAt = DateTime.UtcNow.AddHours(-1) },
            new CheckInEvent { ManifestId = manifest2.Id, SpecimenId = m2specimens[0].Id, Action = CheckInAction.SpecimenReceived, UserId = "tech1", OccurredAt = DateTime.UtcNow.AddMinutes(-30), SpecimenCode = "SPEC-101" },
            new CheckInEvent { ManifestId = manifest2.Id, SpecimenId = m2specimens[1].Id, Action = CheckInAction.SpecimenReceived, UserId = "tech1", OccurredAt = DateTime.UtcNow.AddMinutes(-25), SpecimenCode = "SPEC-102" },
            new CheckInEvent { ManifestId = manifest2.Id, SpecimenId = m2specimens[4].Id, Action = CheckInAction.SpecimenFlagged, UserId = "tech1", OccurredAt = DateTime.UtcNow.AddMinutes(-20), SpecimenCode = "SPEC-105", Notes = "Container not found in shipment" },

            // Manifest 3 events (closed)
            new CheckInEvent { ManifestId = manifest3.Id, Action = CheckInAction.ManifestOpened, UserId = "tech2", OccurredAt = DateTime.UtcNow.AddDays(-1).AddHours(2) },
            new CheckInEvent { ManifestId = manifest3.Id, SpecimenId = m3specimens[0].Id, Action = CheckInAction.SpecimenReceived, UserId = "tech2", OccurredAt = DateTime.UtcNow.AddDays(-1).AddHours(2).AddMinutes(5), SpecimenCode = "SPEC-201" },
            new CheckInEvent { ManifestId = manifest3.Id, SpecimenId = m3specimens[1].Id, Action = CheckInAction.SpecimenReceived, UserId = "tech2", OccurredAt = DateTime.UtcNow.AddDays(-1).AddHours(2).AddMinutes(8), SpecimenCode = "SPEC-202" },
            new CheckInEvent { ManifestId = manifest3.Id, Action = CheckInAction.ManifestClosed, UserId = "tech2", OccurredAt = DateTime.UtcNow.AddDays(-1).AddHours(3), Notes = "All specimens received" },

            // Manifest 4 events (closed with discrepancies)
            new CheckInEvent { ManifestId = manifest4.Id, Action = CheckInAction.ManifestOpened, UserId = "tech3", OccurredAt = DateTime.UtcNow.AddDays(-2).AddHours(1) },
            new CheckInEvent { ManifestId = manifest4.Id, SpecimenId = m4specimens[0].Id, Action = CheckInAction.SpecimenReceived, UserId = "tech3", OccurredAt = DateTime.UtcNow.AddDays(-2).AddHours(2), SpecimenCode = "SPEC-301" },
            new CheckInEvent { ManifestId = manifest4.Id, SpecimenId = m4specimens[1].Id, Action = CheckInAction.SpecimenFlagged, UserId = "tech3", OccurredAt = DateTime.UtcNow.AddDays(-2).AddHours(3), SpecimenCode = "SPEC-302", Notes = "Missing from shipment" },
            new CheckInEvent { ManifestId = manifest4.Id, SpecimenId = m4specimens[2].Id, Action = CheckInAction.SpecimenAdded, UserId = "tech3", OccurredAt = DateTime.UtcNow.AddDays(-2).AddHours(3).AddMinutes(10), SpecimenCode = "SPEC-999", Notes = "Found extra specimen not on manifest" },
            new CheckInEvent { ManifestId = manifest4.Id, Action = CheckInAction.ManifestClosed, UserId = "supervisor1", OccurredAt = DateTime.UtcNow.AddDays(-2).AddHours(4), Notes = "Closed with discrepancies - documented" },

            // Manifest 5 events (different tenant)
            new CheckInEvent { ManifestId = manifest5.Id, Action = CheckInAction.ManifestOpened, UserId = "tech4", OccurredAt = DateTime.UtcNow.AddHours(-1) },
            new CheckInEvent { ManifestId = manifest5.Id, SpecimenId = m5specimens[0].Id, Action = CheckInAction.SpecimenReceived, UserId = "tech4", OccurredAt = DateTime.UtcNow.AddHours(-1).AddMinutes(5), SpecimenCode = "SPEC-501" }
        };

        context.CheckInEvents.AddRange(events);
        await context.SaveChangesAsync();
    }
}
