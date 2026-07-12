using Microsoft.EntityFrameworkCore;
using Specimen.Data;
using Specimen.Middleware;
using Specimen.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

// Configure database
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Register tenant context as scoped (will be populated by middleware)
builder.Services.AddScoped<ITenantContext, TenantContext>();

// Register services
builder.Services.AddScoped<IManifestService, ManifestService>();

builder.Services.AddControllers();

// Configure CORS for Angular app
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAngularApp",
        policy =>
        {
            policy.WithOrigins("http://localhost:4200")
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        });
});

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Seed the database in development
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await DbInitializer.SeedAsync(context);
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseCors("AllowAngularApp");

// Add tenant context middleware (must be before authorization)
app.UseTenantContext();

app.UseAuthorization();

app.MapControllers();

app.Run();
