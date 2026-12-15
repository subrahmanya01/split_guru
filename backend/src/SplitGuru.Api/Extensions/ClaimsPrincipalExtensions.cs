using System.Security.Claims;

namespace SplitGuru.Api.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static string GetRequiredUserId(this ClaimsPrincipal principal)
    {
        var id = principal.FindFirstValue(ClaimTypes.NameIdentifier)
                 ?? principal.FindFirstValue("sub");

        if (string.IsNullOrWhiteSpace(id))
        {
            throw new UnauthorizedAccessException("Authenticated user ID claim is missing.");
        }

        return id;
    }
}
