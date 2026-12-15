using System.ComponentModel.DataAnnotations;
using SplitGuru.Domain.Enums;

namespace SplitGuru.Application.DTOs;

public sealed record RegisterRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(8), MaxLength(128)] string Password,
    [Required, MinLength(2), MaxLength(100)] string DisplayName,
    [MaxLength(30)] string? PhoneNumber = null,
    [MaxLength(10)] string? PreferredCurrency = "INR",
    [MaxLength(20)] string? Locale = "en-IN",
    [MaxLength(64)] string? Timezone = "Asia/Kolkata");

public sealed record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

public sealed record RefreshTokenRequest(
    [Required] string RefreshToken);

public sealed record ForgotPasswordRequest(
    [Required, EmailAddress] string Email);

public sealed record ForgotPasswordResponse(
    string Message,
    string? ResetTokenPreview = null);

public sealed record ResetPasswordRequest(
    [Required] string Token,
    [Required, MinLength(8), MaxLength(128)] string NewPassword);

public sealed record ChangePasswordRequest(
    [Required] string CurrentPassword,
    [Required, MinLength(8), MaxLength(128)] string NewPassword);

public sealed record VerifyEmailRequest(
    [Required] string Token);

public sealed record UpdateProfileRequest(
    [Required, MinLength(2), MaxLength(100)] string DisplayName,
    [MaxLength(30)] string? PhoneNumber,
    [MaxLength(2048)] string? ProfileImageUrl,
    [Required, MaxLength(10)] string PreferredCurrency,
    [Required, MaxLength(20)] string Locale,
    [Required, MaxLength(64)] string Timezone);

public sealed record UserSummaryDto(
    string Id,
    string DisplayName,
    string Email,
    string? ProfileImageUrl);

public sealed record UserProfileDto(
    string Id,
    string Email,
    string DisplayName,
    string? PhoneNumber,
    string? ProfileImageUrl,
    string PreferredCurrency,
    string Locale,
    string Timezone,
    bool EmailVerified,
    bool IsActive,
    bool IsSuspended,
    UserRole Role,
    DateTimeOffset CreatedAt,
    string? ETag);

public sealed record AuthResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    UserProfileDto User);
