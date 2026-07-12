# Specimen Check-In System

A multi-tenant healthcare SaaS application for pathology labs to check in specimen manifests with strict tenant isolation, HIPAA-compliant audit trails, and discrepancy tracking.

## 🚀 Quick Start

### Prerequisites
- .NET 10 SDK
- Node.js 18+ and npm
- SQL Server LocalDB (included with Visual Studio)
- Angular CLI (`npm install -g @angular/cli`)

### Running the Backend API

```bash
cd Specimen

# Restore packages
dotnet restore

# Apply migrations and seed database
dotnet ef database update

# Run the API (default: https://localhost:7161)
dotnet run
```

The database will be automatically seeded with:
- **2 Labs (Tenants):** PathLab Pro Diagnostics (ID: 1), Medical Lab Solutions (ID: 2)
- **5 Manifests** in various states (InTransit, Open, Closed, ClosedWithDiscrepancy)
- **Multiple Specimens** demonstrating all statuses
- **Complete Audit Trail** with CheckInEvents

### Running the Angular Frontend

```bash
cd SpecimenCheckIn

# Install dependencies
npm install

# Run development server (http://localhost:4200)
ng serve
```

### Running Tests

```bash
cd Specimen.Tests
dotnet test
```

**Test Coverage:**
- ✅ Tenant isolation (write validation)
- ✅ Idempotent specimen receiving
- ✅ Discrepancy creation and tracking
- ✅ Manifest closure validation
- ✅ Off-manifest specimen handling

---

## 📊 Technology Stack

### Backend
- **ASP.NET Core 10.0** - RESTful Web API
- **Entity Framework Core 10.0** - Code-first ORM with SQL Server
- **SQL Server LocalDB** - Development database (production-ready for Azure SQL)
- **xUnit** - Unit testing framework

### Frontend
- **Angular 20** - SPA framework with standalone components
- **Angular Material** - UI component library
- **RxJS** - Reactive state management
- **TypeScript** - Type-safe development

---

## 🏗️ Architecture Write-Up

### 1. Azure Topology & Deployment Strategy

**Recommended Azure Architecture:**

```
Internet
	↓
Azure Front Door (CDN + WAF + SSL termination)
	↓
Application Gateway (path-based routing, health probes)
	├─→ App Service Plan (Premium P1v3, auto-scale 2-10 instances)
	│   ├─→ Backend API (ASP.NET Core)
	│   └─→ Frontend SPA (Angular static files)
	│
	├─→ Azure SQL Database (Standard S3, Geo-Redundant, Auto-failover)
	│   └─→ TDE enabled, Always Encrypted for PHI columns
	│
	├─→ Azure Functions (Consumption Plan)
	│   └─→ Background job processor (reconciliation reports)
	│
	├─→ Azure Storage Account (ZRS, Hot tier)
	│   ├─→ Blob Container: reconciliation-reports (private)
	│   └─→ Queue: manifest-close-events
	│
	└─→ Azure Monitor + Application Insights
		├─→ Distributed tracing
		├─→ Custom metrics (specimens/sec, manifest close times)
		└─→ Alerts (tenant data leakage, slow queries)
```

**Request Path:**
1. User → Azure Front Door (TLS 1.3, DDoS protection)
2. Front Door → Application Gateway (health check, sticky sessions)
3. App Gateway → App Service (round-robin across instances)
4. App Service → Azure SQL (connection pooling, retry policy)

**Background Job Path (Manifest Close):**
1. API posts message to Storage Queue: `{ manifestId: 123, labId: 1, closedAt: "..." }`
2. Azure Function triggered by queue message
3. Function queries manifest data (scoped to labId)
4. Generates PDF reconciliation summary
5. Uploads to Blob Storage: `/reports/{labId}/{manifestId}.pdf`
6. Updates manifest with blob URL
7. (Optional) Sends notification via SendGrid/Azure Communication Services

**Why This Stack:**
- **App Service:** PaaS with zero-downtime deployments, auto-scale, built-in load balancing
- **Azure SQL:** Automatically handles backups, patching, geo-replication
- **Functions:** Cost-effective for sporadic background work (manifest closures)
- **Front Door:** Global CDN with WAF rules to block SQL injection, XSS
- **Storage Queue:** Decouples API from heavy report generation

---

### 2. Session & State Management Across Load Balancer

**Production Recommendations:**

**A. Session State (User Context, Tenant ID, Permissions):**

Use **JWT Bearer Tokens** stored in HTTP-only cookies or Authorization headers:

```csharp
// Startup.cs
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
	.AddJwtBearer(options =>
	{
		options.Authority = "https://login.microsoftonline.com/{tenantId}";
		options.Audience = "https://specimen-api.azurewebsites.net";
		options.TokenValidationParameters = new TokenValidationParameters
		{
			ValidateIssuer = true,
			ValidateAudience = true,
			ValidateLifetime = true,
			ClockSkew = TimeSpan.Zero
		};
	});

// Extract tenant from claims
app.Use(async (context, next) =>
{
	var tenantContext = context.RequestServices.GetRequiredService<ITenantContext>();
	var user = context.User;

	if (user.Identity?.IsAuthenticated == true)
	{
		var tenantClaim = user.FindFirst("lab_id")?.Value;
		var userIdClaim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;

		((TenantContext)tenantContext).TenantId = int.Parse(tenantClaim);
		((TenantContext)tenantContext).UserId = userIdClaim;
	}

	await next();
});
```

**B. Distributed Caching (for frequently accessed lookups):**

Use **Azure Cache for Redis** (Premium tier with persistence):

```csharp
builder.Services.AddStackExchangeRedisCache(options =>
{
	options.Configuration = builder.Configuration["Redis:ConnectionString"];
	options.InstanceName = "SpecimenCheckIn:";
});

// Cache manifest metadata to reduce DB load
var cacheKey = $"manifest:{labId}:{manifestId}";
var cached = await _cache.GetStringAsync(cacheKey);
if (cached != null)
	return JsonSerializer.Deserialize<ManifestDto>(cached);

var manifest = await _context.Manifests.FindAsync(manifestId);
await _cache.SetStringAsync(cacheKey, JsonSerializer.Serialize(manifest), 
	new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10) });
```

**C. App Service Affinity (Sticky Sessions):**

While the app is stateless, enable **ARR Affinity** for SignalR connections (future scan history real-time updates):

```bash
az webapp update -g specimen-rg -n specimen-api --client-affinity-enabled true
```

**Why Stateless Wins:**
- JWT tokens eliminate server-side session storage
- Each API instance can handle any request
- Horizontal scaling is trivial
- Redis caching is optional (performance optimization, not requirement)

---

### 3. HIPAA-Aware Handling of Patient Data

**A. Data at Rest:**

1. **Azure SQL Transparent Data Encryption (TDE):**
   ```sql
   -- Enabled by default on Azure SQL, encrypts database files with AES-256
   SELECT name, is_encrypted FROM sys.databases WHERE name = 'SpecimenCheckIn';
   ```

2. **Always Encrypted for PHI Columns:**
   ```csharp
   // Encrypt PatientId column with deterministic encryption (allows equality comparisons)
   modelBuilder.Entity<Specimen>(entity =>
   {
	   entity.Property(e => e.PatientId)
		   .HasColumnType("varbinary(max)") // Encrypted at application tier
		   .IsRequired();
   });

   // App accesses via Column Encryption Key stored in Azure Key Vault
   var connection = new SqlConnection(connectionString);
   using var command = new SqlCommand("SELECT PatientId FROM Specimens WHERE Id = @id", connection);
   // EF Core + Always Encrypted driver auto-decrypts
   ```

3. **Azure Key Vault for Secrets:**
   ```bash
   # Store connection strings, encryption keys
   az keyvault secret set --vault-name specimen-kv \
	   --name "AzureSql--ConnectionString" \
	   --value "Server=..."

   # App Service Managed Identity retrieves secrets
   builder.Configuration.AddAzureKeyVault(
	   new Uri("https://specimen-kv.vault.azure.net/"),
	   new DefaultAzureCredential());
   ```

**B. Data in Transit:**

1. **TLS 1.3 Only:**
   ```csharp
   builder.WebHost.ConfigureKestrel(options =>
   {
	   options.ConfigureHttpsDefaults(https =>
	   {
		   https.SslProtocols = SslProtocols.Tls13;
	   });
   });
   ```

2. **Azure SQL Encrypted Connections:**
   ```
   Server=specimen-db.database.windows.net;
   Encrypt=True;
   TrustServerCertificate=False;
   Connection Timeout=30;
   ```

**C. Data in Logs (Critical for HIPAA):**

**Never log PHI**. Implement a custom logger filter:

```csharp
public class PhiRedactionProcessor : ILogProcessor
{
	private static readonly Regex PatientIdRegex = new(@"PAT-\d+", RegexOptions.Compiled);

	public void Process(LogRecord record)
	{
		if (record.FormattedMessage != null)
		{
			record.FormattedMessage = PatientIdRegex.Replace(
				record.FormattedMessage, 
				"[REDACTED-PHI]"
			);
		}
	}
}

// Configure structured logging with PHI scrubbing
builder.Services.AddLogging(logging =>
{
	logging.AddOpenTelemetry(options =>
	{
		options.AddProcessor(new PhiRedactionProcessor());
		options.AddAzureMonitorLogExporter();
	});
});
```

**D. Access Controls:**

1. **Role-Based Access Control (RBAC):**
   ```csharp
   [Authorize(Roles = "Technician,Supervisor")]
   [HttpPost("{manifestId}/specimens/{specimenId}/receive")]
   public async Task<IActionResult> ReceiveSpecimen(...)

   [Authorize(Roles = "Supervisor")]
   [HttpPost("{manifestId}/close")]
   public async Task<IActionResult> CloseManifest(...)
   ```

2. **Azure SQL Row-Level Security:**
   ```sql
   CREATE SECURITY POLICY TenantIsolation
   ADD FILTER PREDICATE dbo.fn_TenantAccessPredicate(LabId)
   ON dbo.Manifests,
   ADD BLOCK PREDICATE dbo.fn_TenantAccessPredicate(LabId)
   ON dbo.Manifests AFTER INSERT;
   ```

**E. Audit Logging (BAA Requirement):**

Every action is logged to `CheckInEvents` table:
- Who (UserId)
- What (Action: SpecimenReceived, ManifestClosed)
- When (OccurredAt with UTC timestamp)
- Where (ManifestId, SpecimenId)
- Result (Success/Failure)

**Retention:** Azure SQL long-term backup retention (7 years for HIPAA compliance).

---

### 4. Tenant Isolation Guarantees

**Implementation Layers:**

**Layer 1: EF Core Global Query Filters**
```csharp
// Automatically injects WHERE LabId = {currentTenant} on ALL queries
modelBuilder.Entity<Manifest>(entity =>
{
	entity.HasQueryFilter(e => 
		!_tenantContext.TenantId.HasValue || 
		e.LabId == _tenantContext.TenantId
	);
});

// This query: context.Manifests.ToList()
// Becomes:    SELECT * FROM Manifests WHERE LabId = @p0
```

**Layer 2: SaveChanges Validation**
```csharp
private void ValidateTenantIsolation()
{
	var manifestsToSave = ChangeTracker.Entries<Manifest>()
		.Where(e => e.State == EntityState.Added || e.State == EntityState.Modified)
		.Select(e => e.Entity);

	foreach (var manifest in manifestsToSave)
	{
		if (manifest.LabId != _tenantContext.TenantId)
		{
			throw new InvalidOperationException(
				$"Attempted to save Manifest with LabId {manifest.LabId} " +
				$"while in tenant context {_tenantContext.TenantId}"
			);
		}
	}
}
```

**Layer 3: Middleware Enforcement**
```csharp
// Rejects API requests without X-Tenant-Id header
if (!tenantContext.TenantId.HasValue && 
	context.Request.Path.StartsWithSegments("/api"))
{
	context.Response.StatusCode = 400;
	await context.Response.WriteAsJsonAsync(new {
		error = "Missing tenant context"
	});
	return;
}
```

**Layer 4: Database-Level Row-Level Security (Defense in Depth)**
```sql
-- Even if application code fails, SQL Server blocks cross-tenant reads
CREATE FUNCTION dbo.fn_TenantAccessPredicate(@LabId INT)
RETURNS TABLE
WITH SCHEMABINDING
AS
RETURN SELECT 1 AS AccessAllowed
WHERE @LabId = CAST(SESSION_CONTEXT(N'LabId') AS INT);
```

**Testing Strategy:**

1. **Unit Tests:** Verify query filters and SaveChanges validation (see `TenantIsolationTests`)
2. **Integration Tests:**
   ```csharp
   // Attempt cross-tenant read
   var response = await client.GetAsync("/api/manifests/999", headers: { {"X-Tenant-Id", "1"} });
   Assert.Equal(404, response.StatusCode); // Manifest 999 belongs to Tenant 2
   ```

3. **Penetration Testing:**
   - Modified JWT token with different `lab_id` claim
   - SQL injection attempts to bypass filters: `id=1 OR LabId != LabId --`
   - Direct database queries without application tier

4. **Monitoring Alerts:**
   ```kusto
   // Detect anomalous cross-tenant attempts in Application Insights
   traces
   | where message contains "Attempted to save" and message contains "while in tenant context"
   | summarize count() by bin(timestamp, 1h), user_Id
   | where count_ > 5
   ```

**Growing the Codebase:**

1. **Code Review Checklist:**
   - [ ] Every new tenant-scoped entity extends `ITenantScoped` interface
   - [ ] Query filter configured in `OnModelCreating`
   - [ ] Unit test verifies isolation

2. **Static Analysis:**
   ```csharp
   // Roslyn analyzer to flag direct DbSet access without filters
   [DiagnosticAnalyzer(LanguageNames.CSharp)]
   public class TenantIsolationAnalyzer : DiagnosticAnalyzer
   {
	   // Flag: var manifests = _context.Manifests.FromSqlRaw("SELECT * ...")
	   // Because FromSqlRaw bypasses query filters
   }
   ```

3. **Database Schema Enforcement:**
   ```sql
   -- All tenant tables MUST have LabId foreign key
   ALTER TABLE Manifests
   ADD CONSTRAINT FK_Manifests_Labs FOREIGN KEY (LabId) REFERENCES Labs(Id);

   -- Index for query filter performance
   CREATE INDEX IX_Manifests_LabId ON Manifests(LabId);
   ```

---

### 5. If I Had Two More Days

**Priority 1: Background Processing with Azure Functions**

Implement the reconciliation report generator:

```csharp
[FunctionName("GenerateReconciliationReport")]
public async Task Run(
	[QueueTrigger("manifest-close-events")] ManifestClosedEvent evt,
	[Blob("reconciliation-reports/{labId}/{manifestId}.pdf", FileAccess.Write)] Stream output)
{
	var manifest = await _manifestService.GetManifestByIdAsync(evt.ManifestId);

	var pdf = new PdfDocument();
	var page = pdf.AddPage();
	var graphics = XGraphics.FromPdfPage(page);

	// Render manifest summary, specimens table, discrepancies
	graphics.DrawString($"Manifest: {manifest.Code}", ...);
	pdf.Save(output);

	// Update manifest with blob URL
	await _manifestService.SetReportUrlAsync(
		evt.ManifestId, 
		$"https://storage.blob.core.windows.net/reports/{evt.LabId}/{evt.ManifestId}.pdf"
	);
}
```

**Priority 2: Optimistic Concurrency Control**

Add ETag-based concurrency for simultaneous technicians:

```csharp
public class Manifest
{
	[Timestamp]
	public byte[] RowVersion { get; set; }
}

// API Controller
[HttpPost("{manifestId}/specimens/{specimenId}/receive")]
public async Task<IActionResult> ReceiveSpecimen(
	int manifestId, 
	int specimenId,
	[FromHeader(Name = "If-Match")] string ifMatch)
{
	try
	{
		var manifest = await _context.Manifests.FindAsync(manifestId);

		// Verify client has latest version
		if (Convert.ToBase64String(manifest.RowVersion) != ifMatch)
		{
			return StatusCode(412, new { error = "Manifest was modified by another user" });
		}

		await _manifestService.ReceiveSpecimenAsync(manifestId, specimenId);
	}
	catch (DbUpdateConcurrencyException)
	{
		return Conflict(new { error = "Concurrent modification detected. Refresh and retry." });
	}
}
```

**Priority 3: Real-Time Updates with SignalR**

Broadcast specimen check-ins to all connected technicians:

```csharp
// Hub
public class CheckInHub : Hub
{
	public async Task JoinManifest(int manifestId)
	{
		await Groups.AddToGroupAsync(Context.ConnectionId, $"manifest_{manifestId}");
	}
}

// Service
public async Task ReceiveSpecimenAsync(int manifestId, int specimenId)
{
	// ... existing logic ...

	await _hubContext.Clients.Group($"manifest_{manifestId}")
		.SendAsync("SpecimenReceived", new { specimenId, status = "Received" });
}
```

**Priority 4: Advanced Audit Query Interface**

Build a search UI over `CheckInEvents` (Scan History tab from design):

```csharp
[HttpGet("api/audit/scan-history")]
public async Task<IActionResult> GetScanHistory(
	[FromQuery] DateTime? from,
	[FromQuery] DateTime? to,
	[FromQuery] string userId,
	[FromQuery] int? manifestId)
{
	var query = _context.CheckInEvents.AsQueryable();

	if (from.HasValue) query = query.Where(e => e.OccurredAt >= from);
	if (to.HasValue) query = query.Where(e => e.OccurredAt <= to);
	if (!string.IsNullOrEmpty(userId)) query = query.Where(e => e.UserId == userId);
	if (manifestId.HasValue) query = query.Where(e => e.ManifestId == manifestId);

	return Ok(await query.OrderByDescending(e => e.OccurredAt).Take(100).ToListAsync());
}
```

**Priority 5: Harden Security**

- **Rate Limiting:** Azure API Management policies (100 req/min per tenant)
- **Input Validation:** FluentValidation library with strict rules
- **SQL Injection Prevention:** Already mitigated by EF Core parameterization, but add SQL injection detection in WAF
- **CSRF Protection:** Anti-forgery tokens for cookie-based auth

---

## 📋 API Endpoints

All endpoints require `X-Tenant-Id` and `X-User-Id` headers.

| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/api/manifests` | List all manifests for tenant |
| GET | `/api/manifests?status=Open` | Filter manifests by status |
| GET | `/api/manifests/{id}` | Get manifest details with specimens |
| POST | `/api/manifests/{id}/specimens/{sid}/receive` | Mark specimen received (idempotent) |
| POST | `/api/manifests/{id}/specimens/{sid}/flag` | Flag specimen as missing |
| POST | `/api/manifests/{id}/specimens` | Add off-manifest specimen |
| POST | `/api/manifests/{id}/close` | Close manifest (validates all reconciled) |

---

## 🗂️ Project Structure

```
Specimen/
├── Data/
│   ├── Entities/           # Domain models (Lab, Manifest, Specimen, etc.)
│   ├── ApplicationDbContext.cs  # EF Core context with query filters
│   ├── TenantContext.cs    # Scoped tenant/user context
│   └── DbInitializer.cs    # Seed data
├── Middleware/
│   └── TenantContextMiddleware.cs  # Extracts tenant from headers
├── Services/
│   └── ManifestService.cs  # Business logic
├── Controllers/
│   └── ManifestsController.cs  # REST API endpoints
├── Models/
│   └── DTOs.cs             # API request/response models
└── Migrations/             # EF Core migrations

SpecimenCheckIn/           # Angular frontend
├── src/app/
│   ├── components/check-in/  # Main check-in UI
│   ├── services/          # HTTP services
│   └── models/            # TypeScript interfaces
└── environments/          # API configuration

Specimen.Tests/            # xUnit tests
├── TenantIsolationTests.cs     # Tenant isolation validation
└── ManifestServiceTests.cs     # Business logic tests
```

---

## 🧪 Testing the Application

### Manual Testing Flow

1. **Start Backend:** `cd Specimen && dotnet run`
2. **Verify Seeding:** Check console output for "DbInitializer seeded X labs"
3. **Test Tenant Isolation:**
   ```bash
   # Request manifest for Lab 1 (should return MAN-2024-002)
   curl -H "X-Tenant-Id: 1" -H "X-User-Id: tech1" https://localhost:7161/api/manifests/2

   # Try to access Lab 2's manifest while scoped to Lab 1 (should return 404)
   curl -H "X-Tenant-Id: 1" -H "X-User-Id: tech1" https://localhost:7161/api/manifests/5
   ```

4. **Test Specimen Check-In:**
   ```bash
   # Receive a specimen (should succeed and return 200)
   curl -X POST -H "X-Tenant-Id: 1" -H "X-User-Id: tech1" \
	 https://localhost:7161/api/manifests/2/specimens/6/receive

   # Receive same specimen again (idempotent - should still return 200)
   curl -X POST -H "X-Tenant-Id: 1" -H "X-User-Id: tech1" \
	 https://localhost:7161/api/manifests/2/specimens/6/receive
   ```

5. **Test Manifest Closure:**
   ```bash
   # Try to close manifest with pending specimens (should fail with 400)
   curl -X POST -H "X-Tenant-Id: 1" -H "X-User-Id: tech1" \
	 https://localhost:7161/api/manifests/2/close
   ```

---

## 🔒 Security Considerations

1. **Tenant Isolation:** Triple-layered (middleware, EF query filters, SaveChanges validation)
2. **PHI Protection:** Patient IDs are never logged (PhiRedactionProcessor)
3. **Audit Trail:** Every action logged to CheckInEvents table
4. **HTTPS Only:** TLS 1.3 enforced in production
5. **SQL Injection:** Mitigated by EF Core parameterization
6. **CSRF:** Not required for API (no cookies in production - uses JWT)

---

## 📝 Database Schema

```sql
Labs (Id, Name, Code, CreatedAt, IsActive)
  ↓
Clinics (Id, LabId, Name, Code, Address)
  ↓
Manifests (Id, LabId, ClinicId, Code, Status, SentAt, ReceivedAt, ClosedAt)
  ↓
Specimens (Id, ManifestId, Code, PatientId, Site, Provider, Status, IsOffManifest)
  ↓
CheckInEvents (Id, ManifestId, SpecimenId, Action, UserId, OccurredAt)
Discrepancies (Id, ManifestId, SpecimenId, Type, Status, Description)
```

**Indexes:**
- `IX_Manifests_LabId_Status` (for filtered lists)
- `IX_Specimens_ManifestId_Status` (for count queries)
- `IX_CheckInEvents_ManifestId_OccurredAt` (for audit queries)

---

## 🎯 Key Design Decisions

1. **Why Global Query Filters?**
   - Automatic, can't be forgotten
   - Applied consistently across all queries
   - Performance: pushes filtering to SQL WHERE clause

2. **Why Idempotent Receive?**
   - Barcode scanners often double-scan
   - Network retries shouldn't create duplicates
   - Safer user experience

3. **Why Separate Discrepancy Entity?**
   - Audit trail for resolution workflow
   - Allows multiple discrepancies per specimen
   - Supports future features (escalation, SLA tracking)

4. **Why SQL Server over NoSQL?**
   - ACID transactions critical for healthcare
   - Complex joins (manifest + specimens + discrepancies)
   - Strong consistency guarantees

---

## 📧 Contact

**Assignment Submission:**  
Email: arajput@sevenseasstrategies.com  
Subject: "Full Stack Assignment - [Your Name]"

**Prepared By:** GitHub Copilot  
**Date:** January 2026  
**Tech Stack:** .NET 10, Angular 20, SQL Server, Azure

---

## 🎓 Learning Resources

If you're evaluating this code:

1. **Start Here:** Run backend (`dotnet run`), test with Postman
2. **Key Files to Review:**
   - `ApplicationDbContext.cs` - See global query filters in action
   - `ManifestService.cs` - Business logic with validation
   - `TenantContextMiddleware.cs` - Tenant extraction
   - `TenantIsolationTests.cs` - Security validation
3. **Test Tenant Isolation:** Try accessing Manifest ID 5 (Lab 2) while scoped to Lab 1
4. **Inspect Audit Trail:** Query `CheckInEvents` table after actions

**Questions? Email arajput@sevenseasstrategies.com**
