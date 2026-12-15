using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using SplitGuru.Api.Middleware;
using SplitGuru.Application.Interfaces;
using SplitGuru.Domain.Entities;
using SplitGuru.Domain.Enums;
using SplitGuru.Infrastructure;
using SplitGuru.Infrastructure.Configuration;
using SplitGuru.Infrastructure.Cosmos;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSplitGuruServices(builder.Configuration);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(15)
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("auth", limiter =>
    {
        limiter.PermitLimit = builder.Environment.IsEnvironment("Testing") ? 1000 : 60;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
                      ?? ["http://localhost:4200", "https://localhost:4200"];
        policy.WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders(CorrelationIdMiddleware.HeaderName);
    });
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "SplitGuru API",
        Version = "v1",
        Description = "Expense sharing, splitting, balance calculation, and settlement API."
    });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter JWT Bearer token"
    });
    c.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});

var app = builder.Build();

// Initialize Cosmos DB database/containers when running against Azure Cosmos DB
var cosmosInitializer = app.Services.GetService<CosmosDbInitializer>();
var cosmosOpts = builder.Configuration.GetSection(CosmosDbOptions.SectionName).Get<CosmosDbOptions>();
if (cosmosInitializer is not null && (cosmosOpts?.AutoCreateDatabaseAndContainers ?? true))
{
    await cosmosInitializer.InitializeAsync();
}

// Optional SystemAdmin seed for local development
if (app.Environment.IsDevelopment())
{
    var adminEmail = builder.Configuration["AdminSeed:Email"];
    var adminPassword = builder.Configuration["AdminSeed:Password"];
    if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword))
    {
        using var scope = app.Services.CreateScope();
        var userRepo = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasherService>();
        var normalized = adminEmail.Trim().ToUpperInvariant();
        if (await userRepo.GetByNormalizedEmailAsync(normalized) is null)
        {
            var adminUser = new User
            {
                Email = adminEmail.Trim(),
                NormalizedEmail = normalized,
                DisplayName = "System Admin",
                EmailVerified = true,
                IsActive = true,
                Role = UserRole.SystemAdmin,
                PreferredCurrency = "INR"
            };
            adminUser.PasswordHash = hasher.HashPassword(adminUser, adminPassword);
            await userRepo.CreateAsync(adminUser);
        }
    }
}

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("FrontendPolicy");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/health", () => Results.Ok(new { status = "healthy", service = "SplitGuru.Api" })).AllowAnonymous();
app.MapControllers();

app.Run();

public partial class Program { }
