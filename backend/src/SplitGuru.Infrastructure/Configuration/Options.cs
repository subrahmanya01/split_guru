namespace SplitGuru.Infrastructure.Configuration;

public sealed class CosmosDbOptions
{
    public const string SectionName = "CosmosDb";

    /// <summary>"InMemory" or "Cosmos".</summary>
    public string Provider { get; set; } = "InMemory";
    public string? ConnectionString { get; set; }
    public string? AccountEndpoint { get; set; }
    public string? AccountKey { get; set; }
    public string DatabaseName { get; set; } = "SplitGuruDb";
    public bool AutoCreateDatabaseAndContainers { get; set; } = true;
}

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "SplitGuru";
    public string Audience { get; set; } = "SplitGuru.Client";
    public string SigningKey { get; set; } = "SplitGuru-Dev-Super-Secret-Signing-Key-At-Least-32-Chars!";
    public int AccessTokenMinutes { get; set; } = 60;
    public bool ExposeResetTokenPreview { get; set; } = false;
}
