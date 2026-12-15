using System.Net;
using Npgsql;

namespace SplitGuru.Infrastructure.Postgres;

/// <summary>
/// Normalizes both standard Npgsql ADO.NET connection strings and Neon PostgreSQL URIs
/// (e.g., postgresql://user:pass@ep-xyz.neon.tech/neondb?sslmode=require).
/// </summary>
public static class PostgresConnectionStringHelper
{
    public static string Normalize(string rawConnectionString)
    {
        var trimmed = rawConnectionString.Trim();
        if (!trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        var uri = new Uri(trimmed);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = uri.AbsolutePath.TrimStart('/'),
        };

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            var parts = uri.UserInfo.Split(':', 2);
            builder.Username = WebUtility.UrlDecode(parts[0]);
            if (parts.Length > 1)
            {
                builder.Password = WebUtility.UrlDecode(parts[1]);
            }
        }

        var query = uri.Query.TrimStart('?');
        if (!string.IsNullOrEmpty(query))
        {
            foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = pair.Split('=', 2);
                var key = WebUtility.UrlDecode(kv[0]).ToLowerInvariant();
                var val = kv.Length > 1 ? WebUtility.UrlDecode(kv[1]) : string.Empty;

                switch (key)
                {
                    case "sslmode":
                        if (Enum.TryParse<SslMode>(val, ignoreCase: true, out var sslMode))
                        {
                            builder.SslMode = sslMode;
                        }
                        break;
                    case "channel_binding":
                        if (Enum.TryParse<ChannelBinding>(val, ignoreCase: true, out var cb))
                        {
                            builder.ChannelBinding = cb;
                        }
                        break;
                }
            }
        }

        if (uri.Host.EndsWith(".neon.tech", StringComparison.OrdinalIgnoreCase) && builder.SslMode == SslMode.Prefer)
        {
            builder.SslMode = SslMode.Require;
        }

        return builder.ConnectionString;
    }
}
