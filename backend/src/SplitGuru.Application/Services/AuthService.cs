using SplitGuru.Application.DTOs;
using SplitGuru.Application.Interfaces;
using SplitGuru.Domain.Common;
using SplitGuru.Domain.Entities;
using SplitGuru.Domain.Enums;
using SplitGuru.Domain.Exceptions;

namespace SplitGuru.Application.Services;

public sealed class AuthService
{
    private readonly IUserRepository _users;
    private readonly IPasswordHasherService _hasher;
    private readonly ITokenService _tokens;
    private readonly IAuditRepository _audit;

    public AuthService(
        IUserRepository users,
        IPasswordHasherService hasher,
        ITokenService tokens,
        IAuditRepository audit)
    {
        _users = users;
        _hasher = hasher;
        _tokens = tokens;
        _audit = audit;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var normalizedEmail = NormalizeEmail(request.Email);
        var existing = await _users.GetByNormalizedEmailAsync(normalizedEmail, ct);
        if (existing is not null)
        {
            throw new ConflictDomainException("An account with this email already exists.", "email_already_exists");
        }

        var currency = CurrencyRegistry.Normalize(request.PreferredCurrency);
        var user = new User
        {
            Email = request.Email.Trim(),
            NormalizedEmail = normalizedEmail,
            DisplayName = request.DisplayName.Trim(),
            PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim(),
            PreferredCurrency = currency,
            Locale = string.IsNullOrWhiteSpace(request.Locale) ? "en-IN" : request.Locale.Trim(),
            Timezone = string.IsNullOrWhiteSpace(request.Timezone) ? "Asia/Kolkata" : request.Timezone.Trim(),
            EmailVerified = false,
            IsActive = true,
            IsSuspended = false,
            Role = UserRole.User,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        user.PasswordHash = _hasher.HashPassword(user, request.Password);

        var created = await _users.CreateAsync(user, ct);

        var rawVerifyToken = _tokens.GenerateOpaqueToken();
        await _users.SaveEmailVerificationTokenAsync(new EmailVerificationToken
        {
            UserId = created.Id,
            TokenHash = _tokens.HashToken(rawVerifyToken),
            ExpiresAt = DateTimeOffset.UtcNow.AddHours(24)
        }, ct);

        await _audit.AppendAsync(new AuditEvent
        {
            AggregateId = created.Id,
            AggregateType = "User",
            Action = "UserRegistered",
            ActorUserId = created.Id,
            Summary = $"User '{created.DisplayName}' registered."
        }, ct);

        return await IssueAuthResponseAsync(created, ct);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var normalizedEmail = NormalizeEmail(request.Email);
        var user = await _users.GetByNormalizedEmailAsync(normalizedEmail, ct);
        if (user is null || !_hasher.VerifyPassword(user, user.PasswordHash, request.Password))
        {
            throw new ValidationDomainException("Invalid email or password.", "invalid_credentials");
        }

        EnsureAccountAllowed(user);
        return await IssueAuthResponseAsync(user, ct);
    }

    public async Task<AuthResponse> RefreshAsync(RefreshTokenRequest request, CancellationToken ct = default)
    {
        var hash = _tokens.HashToken(request.RefreshToken);
        var stored = await _users.GetRefreshTokenByHashAsync(hash, ct);
        if (stored is null || stored.IsRevoked || stored.ExpiresAt <= DateTimeOffset.UtcNow)
        {
            throw new ValidationDomainException("Invalid or expired refresh token.", "invalid_refresh_token");
        }

        var user = await _users.GetByIdAsync(stored.UserId, ct)
            ?? throw new NotFoundDomainException("User account was not found.");
        EnsureAccountAllowed(user);

        var newRawRefresh = _tokens.GenerateOpaqueToken();
        var newRefreshEntity = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = _tokens.HashToken(newRawRefresh),
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(14)
        };

        stored.IsRevoked = true;
        stored.RevokedAt = DateTimeOffset.UtcNow;
        stored.ReplacedByTokenId = newRefreshEntity.Id;

        await _users.UpdateRefreshTokenAsync(stored, ct);
        await _users.SaveRefreshTokenAsync(newRefreshEntity, ct);

        var (accessToken, accessExp) = _tokens.GenerateAccessToken(user);
        return new AuthResponse(accessToken, accessExp, newRawRefresh, ToProfileDto(user));
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return;
        }

        var hash = _tokens.HashToken(refreshToken);
        var stored = await _users.GetRefreshTokenByHashAsync(hash, ct);
        if (stored is not null && !stored.IsRevoked)
        {
            stored.IsRevoked = true;
            stored.RevokedAt = DateTimeOffset.UtcNow;
            await _users.UpdateRefreshTokenAsync(stored, ct);
        }
    }

    public async Task<ForgotPasswordResponse> ForgotPasswordAsync(
        ForgotPasswordRequest request,
        bool includeTokenPreview,
        CancellationToken ct = default)
    {
        var normalizedEmail = NormalizeEmail(request.Email);
        var user = await _users.GetByNormalizedEmailAsync(normalizedEmail, ct);
        string? preview = null;

        if (user is not null && user.IsActive && !user.IsSuspended)
        {
            var rawToken = _tokens.GenerateOpaqueToken();
            await _users.SavePasswordResetTokenAsync(new PasswordResetToken
            {
                UserId = user.Id,
                TokenHash = _tokens.HashToken(rawToken),
                ExpiresAt = DateTimeOffset.UtcNow.AddHours(1)
            }, ct);

            if (includeTokenPreview)
            {
                preview = rawToken;
            }
        }

        return new ForgotPasswordResponse(
            "If an active account exists for that email, a password reset token has been generated.",
            preview);
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default)
    {
        var hash = _tokens.HashToken(request.Token);
        var token = await _users.GetPasswordResetTokenByHashAsync(hash, ct);
        if (token is null || token.IsUsed || token.ExpiresAt <= DateTimeOffset.UtcNow)
        {
            throw new ValidationDomainException("Invalid or expired password reset token.", "invalid_reset_token");
        }

        var user = await _users.GetByIdAsync(token.UserId, ct)
            ?? throw new NotFoundDomainException("User account not found.");

        user.PasswordHash = _hasher.HashPassword(user, request.NewPassword);
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await _users.UpdateAsync(user, ct);

        token.IsUsed = true;
        await _users.UpdatePasswordResetTokenAsync(token, ct);

        await _audit.AppendAsync(new AuditEvent
        {
            AggregateId = user.Id,
            AggregateType = "User",
            Action = "PasswordReset",
            ActorUserId = user.Id,
            Summary = "Password reset completed."
        }, ct);
    }

    public async Task ChangePasswordAsync(string userId, ChangePasswordRequest request, CancellationToken ct = default)
    {
        var user = await _users.GetByIdAsync(userId, ct)
            ?? throw new NotFoundDomainException("User account not found.");

        if (!_hasher.VerifyPassword(user, user.PasswordHash, request.CurrentPassword))
        {
            throw new ValidationDomainException("Current password is incorrect.", "invalid_current_password");
        }

        user.PasswordHash = _hasher.HashPassword(user, request.NewPassword);
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await _users.UpdateAsync(user, ct);

        await _audit.AppendAsync(new AuditEvent
        {
            AggregateId = user.Id,
            AggregateType = "User",
            Action = "PasswordChanged",
            ActorUserId = user.Id,
            Summary = "User changed password."
        }, ct);
    }

    public async Task VerifyEmailAsync(VerifyEmailRequest request, CancellationToken ct = default)
    {
        var hash = _tokens.HashToken(request.Token);
        var token = await _users.GetEmailVerificationTokenByHashAsync(hash, ct);
        if (token is null || token.IsUsed || token.ExpiresAt <= DateTimeOffset.UtcNow)
        {
            throw new ValidationDomainException("Invalid or expired verification token.", "invalid_verification_token");
        }

        var user = await _users.GetByIdAsync(token.UserId, ct)
            ?? throw new NotFoundDomainException("User account not found.");

        user.EmailVerified = true;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await _users.UpdateAsync(user, ct);

        token.IsUsed = true;
        await _users.UpdateEmailVerificationTokenAsync(token, ct);
    }

    public async Task<UserProfileDto> GetProfileAsync(string userId, CancellationToken ct = default)
    {
        var user = await _users.GetByIdAsync(userId, ct)
            ?? throw new NotFoundDomainException("User account not found.");
        return ToProfileDto(user);
    }

    public async Task<UserProfileDto> UpdateProfileAsync(string userId, UpdateProfileRequest request, CancellationToken ct = default)
    {
        var user = await _users.GetByIdAsync(userId, ct)
            ?? throw new NotFoundDomainException("User account not found.");

        user.DisplayName = request.DisplayName.Trim();
        user.PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();
        user.ProfileImageUrl = string.IsNullOrWhiteSpace(request.ProfileImageUrl) ? null : request.ProfileImageUrl.Trim();
        user.PreferredCurrency = CurrencyRegistry.Normalize(request.PreferredCurrency);
        user.Locale = request.Locale.Trim();
        user.Timezone = request.Timezone.Trim();
        user.UpdatedAt = DateTimeOffset.UtcNow;

        var updated = await _users.UpdateAsync(user, ct);
        return ToProfileDto(updated);
    }

    public async Task DeactivateAccountAsync(string userId, CancellationToken ct = default)
    {
        var user = await _users.GetByIdAsync(userId, ct)
            ?? throw new NotFoundDomainException("User account not found.");

        user.IsActive = false;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await _users.UpdateAsync(user, ct);

        await _audit.AppendAsync(new AuditEvent
        {
            AggregateId = user.Id,
            AggregateType = "User",
            Action = "AccountDeactivated",
            ActorUserId = user.Id,
            Summary = "User deactivated their account."
        }, ct);
    }

    private async Task<AuthResponse> IssueAuthResponseAsync(User user, CancellationToken ct)
    {
        var (accessToken, accessExp) = _tokens.GenerateAccessToken(user);
        var rawRefresh = _tokens.GenerateOpaqueToken();

        await _users.SaveRefreshTokenAsync(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = _tokens.HashToken(rawRefresh),
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(14)
        }, ct);

        return new AuthResponse(accessToken, accessExp, rawRefresh, ToProfileDto(user));
    }

    private static void EnsureAccountAllowed(User user)
    {
        if (!user.IsActive)
        {
            throw new ForbiddenDomainException("This account has been deactivated.", "account_inactive");
        }

        if (user.IsSuspended)
        {
            throw new ForbiddenDomainException("This account has been suspended by an administrator.", "account_suspended");
        }
    }

    public static string NormalizeEmail(string email) => email.Trim().ToUpperInvariant();

    public static UserProfileDto ToProfileDto(User user) => new(
        user.Id,
        user.Email,
        user.DisplayName,
        user.PhoneNumber,
        user.ProfileImageUrl,
        user.PreferredCurrency,
        user.Locale,
        user.Timezone,
        user.EmailVerified,
        user.IsActive,
        user.IsSuspended,
        user.Role,
        user.CreatedAt,
        user.ETag);
}
