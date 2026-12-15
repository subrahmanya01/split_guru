namespace SplitGuru.Infrastructure.Configuration;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>"Postgres" or "InMemory".</summary>
    public string Provider { get; set; } = "Postgres";
    public string? ConnectionString { get; set; }
    public bool AutoCreateSchema { get; set; } = true;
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
