using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using SplitGuru.Api.Extensions;
using SplitGuru.Application.DTOs;
using SplitGuru.Application.Services;
using SplitGuru.Infrastructure.Configuration;

namespace SplitGuru.Api.Controllers;

[ApiController]
public sealed class AuthAndUsersController : ControllerBase
{
    private readonly AuthService _auth;
    private readonly JwtOptions _jwtOptions;

    public AuthAndUsersController(AuthService auth, IOptions<JwtOptions> jwtOptions)
    {
        _auth = auth;
        _jwtOptions = jwtOptions.Value;
    }

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("/api/auth/register")]
    [HttpPost("/api/v1/auth/register")]
    public async Task<ActionResult<AuthResponse>> Register([FromBody] RegisterRequest request, CancellationToken ct)
    {
        var result = await _auth.RegisterAsync(request, ct);
        return Created("/api/users/me", result);
    }

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("/api/auth/login")]
    [HttpPost("/api/v1/auth/login")]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        return Ok(await _auth.LoginAsync(request, ct));
    }

    [AllowAnonymous]
    [HttpPost("/api/auth/refresh")]
    [HttpPost("/api/v1/auth/refresh")]
    public async Task<ActionResult<AuthResponse>> Refresh([FromBody] RefreshTokenRequest request, CancellationToken ct)
    {
        return Ok(await _auth.RefreshAsync(request, ct));
    }

    [AllowAnonymous]
    [HttpPost("/api/auth/logout")]
    [HttpPost("/api/v1/auth/logout")]
    public async Task<IActionResult> Logout([FromBody] RefreshTokenRequest? request, CancellationToken ct)
    {
        await _auth.LogoutAsync(request?.RefreshToken, ct);
        return NoContent();
    }

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("/api/auth/forgot-password")]
    [HttpPost("/api/v1/auth/forgot-password")]
    public async Task<ActionResult<ForgotPasswordResponse>> ForgotPassword([FromBody] ForgotPasswordRequest request, CancellationToken ct)
    {
        return Ok(await _auth.ForgotPasswordAsync(request, _jwtOptions.ExposeResetTokenPreview, ct));
    }

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("/api/auth/reset-password")]
    [HttpPost("/api/v1/auth/reset-password")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request, CancellationToken ct)
    {
        await _auth.ResetPasswordAsync(request, ct);
        return NoContent();
    }

    [AllowAnonymous]
    [HttpPost("/api/auth/verify-email")]
    [HttpPost("/api/v1/auth/verify-email")]
    public async Task<IActionResult> VerifyEmail([FromBody] VerifyEmailRequest request, CancellationToken ct)
    {
        await _auth.VerifyEmailAsync(request, ct);
        return NoContent();
    }

    [Authorize]
    [HttpPost("/api/auth/change-password")]
    [HttpPost("/api/v1/auth/change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken ct)
    {
        await _auth.ChangePasswordAsync(User.GetRequiredUserId(), request, ct);
        return NoContent();
    }

    [Authorize]
    [HttpGet("/api/users/me")]
    [HttpGet("/api/v1/users/me")]
    public async Task<ActionResult<UserProfileDto>> GetMe(CancellationToken ct)
    {
        return Ok(await _auth.GetProfileAsync(User.GetRequiredUserId(), ct));
    }

    [Authorize]
    [HttpPut("/api/users/me")]
    [HttpPut("/api/v1/users/me")]
    public async Task<ActionResult<UserProfileDto>> UpdateMe([FromBody] UpdateProfileRequest request, CancellationToken ct)
    {
        return Ok(await _auth.UpdateProfileAsync(User.GetRequiredUserId(), request, ct));
    }

    [Authorize]
    [HttpPost("/api/users/me/deactivate")]
    [HttpPost("/api/v1/users/me/deactivate")]
    public async Task<IActionResult> DeactivateMe(CancellationToken ct)
    {
        await _auth.DeactivateAccountAsync(User.GetRequiredUserId(), ct);
        return NoContent();
    }
}
