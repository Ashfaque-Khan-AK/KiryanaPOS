using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using KiryanaPOS.Application.Common;
using KiryanaPOS.Contracts.Setup;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Api;

public static class SecurityApi
{
    private const string LocalOperatorSentinel = "!local-operator-mode";
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(12);
    private static readonly TimeSpan InactivityLifetime = TimeSpan.FromMinutes(30);
    private static readonly PasswordHasher<User> PasswordHasher = new();

    public static IEndpointRouteBuilder MapSecurityApi(this IEndpointRouteBuilder endpoints)
    {
        var auth = endpoints.MapGroup("/api/auth").WithTags("Authentication");

        auth.MapGet("/setup-status", async (KiryanaDbContext db, CancellationToken ct) =>
        {
            var owner = await FindOwnerAsync(db, ct);
            return Results.Ok(new AuthSetupStatusDto(owner?.PasswordHash == LocalOperatorSentinel));
        }).AllowAnonymous();

        auth.MapPost("/setup-owner", async (OwnerSetupRequest request, HttpContext http, KiryanaDbContext db, CancellationToken ct) =>
        {
            if (http.Connection.RemoteIpAddress is not { } remoteIp || !System.Net.IPAddress.IsLoopback(remoteIp))
                throw new AppException("owner_setup_local_only", "Initial Owner setup is available only from the local computer.", 403);
            ValidateCredentials(request.UserName, request.FullName, request.Password);
            await using var transaction = await db.BeginImmediateAsync(ct);
            var owner = await FindOwnerAsync(db, ct);
            if (owner is null || owner.PasswordHash != LocalOperatorSentinel)
                throw new AppException("owner_setup_closed", "Initial Owner setup has already been completed.", 409);

            var normalized = request.UserName.Trim().ToUpperInvariant();
            var duplicate = await db.Users.AnyAsync(x => x.StoreId == owner.StoreId && x.NormalizedUserName == normalized && x.Id != owner.Id, ct);
            if (duplicate) throw AppException.Validation("username_exists", "That username is already in use.");

            owner.UserName = request.UserName.Trim();
            owner.NormalizedUserName = normalized;
            owner.FullName = request.FullName.Trim();
            owner.PasswordHash = PasswordHasher.HashPassword(owner, request.Password);
            owner.SecurityStamp = Guid.CreateVersion7();
            owner.MustChangePassword = false;
            owner.UpdatedAtUtc = DateTimeOffset.UtcNow;
            AddAudit(db, owner, http, "auth.owner_setup", "Initial Owner account configured.");
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Results.Ok(new AuthSetupStatusDto(false));
        }).AllowAnonymous();

        auth.MapPost("/login", LoginAsync).AllowAnonymous();
        auth.MapPost("/logout", LogoutAsync).RequirePermission("auth.session");
        auth.MapGet("/me", MeAsync).RequirePermission("auth.session");
        auth.MapPost("/change-password", ChangePasswordAsync).RequirePermission("auth.session");

        auth.MapGet("/permissions", async (KiryanaDbContext db, CancellationToken ct) =>
            Results.Ok(await db.Permissions.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Module).ThenBy(x => x.Code)
                .Select(x => new { x.Code, x.Name, x.Module }).ToListAsync(ct)))
            .RequirePermission("users.manage");

        auth.MapGet("/users", async (HttpContext http, KiryanaDbContext db, CancellationToken ct) =>
            Results.Ok(await GetManagedUsersAsync(db, ((User)http.Items[typeof(User)]!).StoreId, ct)))
            .RequirePermission("users.manage");

        auth.MapPost("/users/cashiers", CreateCashierAsync).RequirePermission("users.manage");
        auth.MapPut("/users/{userId:guid}/permissions", SetCashierPermissionsAsync).RequirePermission("users.manage");
        auth.MapPost("/users/{userId:guid}/deactivate", (Guid userId, HttpContext http, KiryanaDbContext db, CancellationToken ct) =>
            SetCashierActiveAsync(userId, false, http, db, ct)).RequirePermission("users.manage");
        auth.MapPost("/users/{userId:guid}/activate", (Guid userId, HttpContext http, KiryanaDbContext db, CancellationToken ct) =>
            SetCashierActiveAsync(userId, true, http, db, ct)).RequirePermission("users.manage");
        auth.MapPost("/users/{userId:guid}/reset-password", ResetCashierPasswordAsync).RequirePermission("users.manage");

        return endpoints;
    }

    public static void UseSessionAuthorization(this WebApplication app)
    {
        app.Use(async (http, next) =>
        {
            var endpoint = http.GetEndpoint();
            if (endpoint is null || !http.Request.Path.StartsWithSegments("/api")
                || http.Request.Path.StartsWithSegments("/api/health")
                || endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            {
                await next();
                return;
            }

            var requirement = endpoint.Metadata.GetMetadata<PermissionRequirement>();
            if (requirement is null)
            {
                await ProblemWriter.WriteAsync(http, 403, "permission_required", "This operation has no authorization policy.");
                return;
            }

            var rawToken = GetBearerToken(http.Request);
            if (rawToken is null)
            {
                await ProblemWriter.WriteAsync(http, 401, "authentication_required", "Sign in to continue.");
                return;
            }

            var db = http.RequestServices.GetRequiredService<KiryanaDbContext>();
            var tokenHash = HashToken(rawToken);
            var session = await db.UserSessions.SingleOrDefaultAsync(x => x.RefreshTokenHash == tokenHash && x.RevokedAtUtc == null, http.RequestAborted);
            var now = DateTimeOffset.UtcNow;
            if (session is null || session.ExpiresAtUtc <= now || (session.LastUsedAtUtc ?? session.IssuedAtUtc) + InactivityLifetime <= now)
            {
                if (session is not null && session.RevokedAtUtc is null)
                {
                    session.RevokedAtUtc = now;
                    session.RevokedReason = "Expired";
                    await db.SaveChangesAsync(http.RequestAborted);
                }
                await ProblemWriter.WriteAsync(http, 401, "session_expired", "Your session expired. Sign in again.");
                return;
            }

            var user = await db.Users.SingleOrDefaultAsync(x => x.Id == session.UserId && x.IsActive && !x.IsDeleted && !x.IsLocked, http.RequestAborted);
            if (user is null)
            {
                session.RevokedAtUtc = now;
                session.RevokedReason = "AccountInactive";
                await db.SaveChangesAsync(http.RequestAborted);
                await ProblemWriter.WriteAsync(http, 401, "account_inactive", "This account is inactive. Contact the Owner.");
                return;
            }

            var roleNames = await (from userRole in db.UserRoles
                                   join role in db.Roles on userRole.RoleId equals role.Id
                                   where userRole.UserId == user.Id && role.IsActive && !role.IsDeleted
                                   select role.NormalizedName).ToListAsync(http.RequestAborted);
            var isOwner = roleNames.Contains("OWNER", StringComparer.Ordinal);
            if (!isOwner && requirement.Code != "auth.session")
            {
                var permission = await db.Permissions.SingleOrDefaultAsync(x => x.Code == requirement.Code && x.IsActive, http.RequestAborted);
                var overrideValue = permission is null ? null : await db.UserPermissionOverrides
                    .Where(x => x.UserId == user.Id && x.PermissionId == permission.Id)
                    .Select(x => (bool?)x.IsGranted).SingleOrDefaultAsync(http.RequestAborted);
                var grantedByRole = permission is not null && await (from up in db.UserRoles
                    join rp in db.RolePermissions on up.RoleId equals rp.RoleId
                    where up.UserId == user.Id && rp.PermissionId == permission.Id
                    select rp.Id).AnyAsync(http.RequestAborted);
                var granted = overrideValue ?? grantedByRole;
                if (!granted && requirement.Code == "sales.view.own")
                    granted = (await EffectivePermissionCodesAsync(db, user.Id, false, http.RequestAborted)).Contains("sales.view.all", StringComparer.Ordinal);
                if (!granted)
                {
                    await ProblemWriter.WriteAsync(http, 403, "permission_denied", "Your account does not have permission for this action.");
                    return;
                }
            }

            http.Items[typeof(User)] = user;
            http.Items["IsOwner"] = isOwner;
            db.CurrentUserId = user.Id;
            if (now - (session.LastUsedAtUtc ?? session.IssuedAtUtc) >= TimeSpan.FromMinutes(5))
            {
                session.LastUsedAtUtc = now;
                await db.SaveChangesAsync(http.RequestAborted);
            }
            await next();
        });
    }

    public static async Task RequireCurrentUserPermissionAsync(HttpContext http, KiryanaDbContext db, string code, CancellationToken ct)
    {
        if (!await HasCurrentUserPermissionAsync(http, db, code, ct))
            throw new AppException("permission_denied", "Your account does not have permission for this action.", 403);
    }

    public static async Task<bool> HasCurrentUserPermissionAsync(HttpContext http, KiryanaDbContext db, string code, CancellationToken ct)
    {
        if (http.Items["IsOwner"] is true) return true;
        return http.Items[typeof(User)] is User user
            && (await EffectivePermissionCodesAsync(db, user.Id, false, ct)).Contains(code, StringComparer.Ordinal);
    }

    private static async Task<IResult> LoginAsync(LoginRequest request, HttpContext http, KiryanaDbContext db, CancellationToken ct)
    {
        var userName = request.UserName?.Trim() ?? string.Empty;
        var password = request.Password ?? string.Empty;
        if (userName.Length == 0 || password.Length == 0)
            throw new AppException("invalid_credentials", "The username or password is incorrect.", 401);
        var normalized = userName.ToUpperInvariant();
        var user = await db.Users.SingleOrDefaultAsync(x => x.NormalizedUserName == normalized && !x.IsDeleted, ct);
        var now = DateTimeOffset.UtcNow;
        if (user is null || !user.IsActive || user.PasswordHash == LocalOperatorSentinel)
        {
            await Task.Delay(Random.Shared.Next(100, 220), ct);
            throw new AppException("invalid_credentials", "The username or password is incorrect.", 401);
        }

        if (user.IsLocked && user.LockoutEndUtc > now)
            throw new AppException("account_locked", "This account is temporarily locked. Try again later or contact the Owner.", 423);
        if (user.IsLocked)
        {
            user.IsLocked = false;
            user.FailedAccessCount = 0;
            user.LockoutEndUtc = null;
        }

        var verification = PasswordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (verification == PasswordVerificationResult.Failed)
        {
            user.FailedAccessCount++;
            if (user.FailedAccessCount >= 5)
            {
                user.IsLocked = true;
                user.LockoutEndUtc = now.AddMinutes(15);
            }
            AddAudit(db, user, http, "auth.login_failed", "Invalid password.", "Failure");
            await db.SaveChangesAsync(ct);
            throw new AppException(user.IsLocked ? "account_locked" : "invalid_credentials",
                user.IsLocked ? "This account is temporarily locked. Try again later or contact the Owner." : "The username or password is incorrect.",
                user.IsLocked ? 423 : 401);
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
            user.PasswordHash = PasswordHasher.HashPassword(user, password);
        user.FailedAccessCount = 0;
        user.IsLocked = false;
        user.LockoutEndUtc = null;
        user.LastLoginAtUtc = now;
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var role = await GetRoleNameAsync(db, user.Id, ct);
        var session = new UserSession
        {
            UserId = user.Id,
            BranchId = user.HomeBranchId,
            RefreshTokenHash = HashToken(token),
            IssuedAtUtc = now,
            ExpiresAtUtc = now.Add(SessionLifetime),
            LastUsedAtUtc = now,
            IpAddress = http.Connection.RemoteIpAddress?.ToString(),
            UserAgent = http.Request.Headers.UserAgent.ToString()
        };
        db.UserSessions.Add(session);
        AddAudit(db, user, http, "auth.login", "User signed in.");
        await db.SaveChangesAsync(ct);
        return Results.Ok(new LoginResultDto(token, session.ExpiresAtUtc, user.Id, user.UserName, user.FullName, role));
    }

    private static async Task<IResult> LogoutAsync(HttpContext http, KiryanaDbContext db, CancellationToken ct)
    {
        var token = GetBearerToken(http.Request)!;
        var hash = HashToken(token);
        var session = await db.UserSessions.SingleAsync(x => x.RefreshTokenHash == hash && x.RevokedAtUtc == null, ct);
        session.RevokedAtUtc = DateTimeOffset.UtcNow;
        session.RevokedReason = "Logout";
        AddAudit(db, (User)http.Items[typeof(User)]!, http, "auth.logout", "User signed out.");
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> MeAsync(HttpContext http, KiryanaDbContext db, CancellationToken ct)
    {
        var user = (User)http.Items[typeof(User)]!;
        var role = await GetRoleNameAsync(db, user.Id, ct);
        var permissions = await EffectivePermissionCodesAsync(db, user.Id, role == "Owner", ct);
        return Results.Ok(new AuthenticatedUserDto(user.Id, user.UserName, user.FullName, role, permissions));
    }

    private static async Task<IResult> ChangePasswordAsync(ChangePasswordRequest request, HttpContext http, KiryanaDbContext db, CancellationToken ct)
    {
        var user = (User)http.Items[typeof(User)]!;
        if (PasswordHasher.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword ?? string.Empty) == PasswordVerificationResult.Failed)
            throw new AppException("current_password_invalid", "The current password is incorrect.", 400);
        if (request.NewPassword is null || request.NewPassword.Length < 12) throw AppException.Validation("password_too_short", "Use a password with at least 12 characters.");
        user.PasswordHash = PasswordHasher.HashPassword(user, request.NewPassword);
        user.SecurityStamp = Guid.CreateVersion7();
        user.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await RevokeAllSessionsAsync(db, user.Id, "PasswordChanged", ct);
        AddAudit(db, user, http, "auth.password_changed", "Password changed; all sessions revoked.");
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> CreateCashierAsync(CreateCashierRequest request, HttpContext http, KiryanaDbContext db, CancellationToken ct)
    {
        ValidateCredentials(request.UserName, request.FullName, request.Password);
        var actor = (User)http.Items[typeof(User)]!;
        var normalized = request.UserName.Trim().ToUpperInvariant();
        if (await db.Users.AnyAsync(x => x.StoreId == actor.StoreId && x.NormalizedUserName == normalized, ct))
            throw AppException.Validation("username_exists", "That username is already in use.");
        var cashierRole = await db.Roles.SingleAsync(x => x.StoreId == actor.StoreId && x.NormalizedName == "CASHIER" && x.IsActive, ct);
        var user = new User
        {
            StoreId = actor.StoreId,
            HomeBranchId = actor.HomeBranchId,
            UserName = request.UserName.Trim(),
            NormalizedUserName = normalized,
            FullName = request.FullName.Trim(),
            PasswordHash = string.Empty,
            SecurityStamp = Guid.CreateVersion7(),
            CreatedAtUtc = DateTimeOffset.UtcNow,
            RowVersion = 1
        };
        user.PasswordHash = PasswordHasher.HashPassword(user, request.Password);
        db.Users.Add(user);
        db.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = cashierRole.Id, AssignedAtUtc = DateTimeOffset.UtcNow, AssignedByUserId = actor.Id });
        AddAudit(db, actor, http, "users.cashier_created", $"Created cashier {user.UserName}.", entityId: user.Id.ToString());
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/auth/users/{user.Id}", await ToManagedUserAsync(db, user, ct));
    }

    private static async Task<IResult> SetCashierPermissionsAsync(Guid userId, CashierPermissionRequest request, HttpContext http, KiryanaDbContext db, CancellationToken ct)
    {
        if (request.MaximumDiscountPercent is < 0 or > 100)
            throw AppException.Validation("discount_limit_invalid", "Cashier discount limit must be between 0 and 100 percent.");
        var actor = (User)http.Items[typeof(User)]!;
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == userId && x.StoreId == actor.StoreId && x.IsActive && !x.IsDeleted, ct)
            ?? throw new AppException("user_not_found", "Cashier account was not found.", 404);
        if (!await IsCashierAsync(db, user.Id, ct)) throw AppException.Validation("owner_permissions_immutable", "Owner permissions cannot be changed.");
        if (request.MaximumDiscountPercent is { } maximumDiscountPercent)
            user.MaximumDiscountPercent = maximumDiscountPercent;
        var codes = request.GrantedPermissions.Distinct(StringComparer.Ordinal).ToArray();
        var known = await db.Permissions.Where(x => x.IsActive && codes.Contains(x.Code)).ToDictionaryAsync(x => x.Code, x => x.Id, ct);
        if (known.Count != codes.Length) throw AppException.Validation("permission_unknown", "One or more permission codes are invalid.");
        var existing = await db.UserPermissionOverrides.Where(x => x.UserId == user.Id).ToListAsync(ct);
        var existingByPermissionId = existing.ToDictionary(x => x.PermissionId);
        foreach (var permission in await db.Permissions.Where(x => x.IsActive).ToListAsync(ct))
        {
            var defaultGranted = await (from ur in db.UserRoles
                join rp in db.RolePermissions on ur.RoleId equals rp.RoleId
                where ur.UserId == user.Id && rp.PermissionId == permission.Id
                select rp.Id).AnyAsync(ct);
            var granted = known.ContainsKey(permission.Code);
            if (defaultGranted == granted)
            {
                if (existingByPermissionId.TryGetValue(permission.Id, out var obsolete)) db.UserPermissionOverrides.Remove(obsolete);
            }
            else if (existingByPermissionId.TryGetValue(permission.Id, out var current))
            {
                current.IsGranted = granted;
                current.ChangedByUserId = actor.Id;
                current.ChangedAtUtc = DateTimeOffset.UtcNow;
            }
            else
            {
                db.UserPermissionOverrides.Add(new UserPermissionOverride
                {
                    UserId = user.Id,
                    PermissionId = permission.Id,
                    IsGranted = granted,
                    ChangedByUserId = actor.Id,
                    ChangedAtUtc = DateTimeOffset.UtcNow
                });
            }
        }
        AddAudit(db, actor, http, "users.permissions_changed", $"Changed permissions and discount limit for {user.UserName}.", entityId: user.Id.ToString(),
            after: System.Text.Json.JsonSerializer.Serialize(new { Permissions = codes, user.MaximumDiscountPercent }));
        await db.SaveChangesAsync(ct);
        return Results.Ok(await ToManagedUserAsync(db, user, ct));
    }

    private static async Task<IResult> SetCashierActiveAsync(Guid userId, bool active, HttpContext http, KiryanaDbContext db, CancellationToken ct)
    {
        var actor = (User)http.Items[typeof(User)]!;
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == userId && x.StoreId == actor.StoreId && !x.IsDeleted, ct)
            ?? throw new AppException("user_not_found", "Cashier account was not found.", 404);
        if (user.Id == actor.Id || !await IsCashierAsync(db, user.Id, ct))
            throw AppException.Validation("owner_account_protected", "Only another Cashier account can be activated or deactivated.");
        user.IsActive = active;
        user.UpdatedAtUtc = DateTimeOffset.UtcNow;
        if (!active) await RevokeAllSessionsAsync(db, user.Id, "AccountDeactivated", ct);
        AddAudit(db, actor, http, active ? "users.cashier_activated" : "users.cashier_deactivated", $"{(active ? "Activated" : "Deactivated")} cashier {user.UserName}.", entityId: user.Id.ToString());
        await db.SaveChangesAsync(ct);
        return Results.Ok(await ToManagedUserAsync(db, user, ct));
    }

    private static async Task<IResult> ResetCashierPasswordAsync(Guid userId, ResetCashierPasswordRequest request, HttpContext http, KiryanaDbContext db, CancellationToken ct)
    {
        if (request.NewPassword is null || request.NewPassword.Length < 12) throw AppException.Validation("password_too_short", "Use a password with at least 12 characters.");
        var actor = (User)http.Items[typeof(User)]!;
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == userId && x.StoreId == actor.StoreId && !x.IsDeleted, ct)
            ?? throw new AppException("user_not_found", "Cashier account was not found.", 404);
        if (!await IsCashierAsync(db, user.Id, ct)) throw AppException.Validation("owner_account_protected", "Owner password changes must be completed by the Owner while signed in.");
        user.PasswordHash = PasswordHasher.HashPassword(user, request.NewPassword);
        user.SecurityStamp = Guid.CreateVersion7();
        user.FailedAccessCount = 0;
        user.IsLocked = false;
        user.LockoutEndUtc = null;
        user.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await RevokeAllSessionsAsync(db, user.Id, "PasswordReset", ct);
        AddAudit(db, actor, http, "users.cashier_password_reset", $"Reset password for {user.UserName}.", entityId: user.Id.ToString());
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<List<ManagedUserDto>> GetManagedUsersAsync(KiryanaDbContext db, Guid storeId, CancellationToken ct)
    {
        var users = await db.Users.AsNoTracking().Where(x => x.StoreId == storeId && !x.IsDeleted)
            .OrderBy(x => x.NormalizedUserName).ToListAsync(ct);
        var result = new List<ManagedUserDto>();
        foreach (var user in users) result.Add(await ToManagedUserAsync(db, user, ct));
        return result;
    }

    private static async Task<ManagedUserDto> ToManagedUserAsync(KiryanaDbContext db, User user, CancellationToken ct)
    {
        var role = await GetRoleNameAsync(db, user.Id, ct);
        var permissions = await EffectivePermissionCodesAsync(db, user.Id, role == "Owner", ct);
        return new ManagedUserDto(user.Id, user.UserName, user.FullName, user.IsActive, role, permissions, user.MaximumDiscountPercent);
    }

    private static Task<bool> IsCashierAsync(KiryanaDbContext db, Guid userId, CancellationToken ct) =>
        (from ur in db.UserRoles join role in db.Roles on ur.RoleId equals role.Id
         where ur.UserId == userId && role.NormalizedName == "CASHIER" select ur.Id).AnyAsync(ct);

    private static async Task<string> GetRoleNameAsync(KiryanaDbContext db, Guid userId, CancellationToken ct) =>
        await (from ur in db.UserRoles join role in db.Roles on ur.RoleId equals role.Id
               where ur.UserId == userId && role.IsActive && !role.IsDeleted
               select role.Name).FirstOrDefaultAsync(ct) ?? "Cashier";

    private static async Task<IReadOnlyList<string>> EffectivePermissionCodesAsync(KiryanaDbContext db, Guid userId, bool isOwner, CancellationToken ct)
    {
        if (isOwner) return await db.Permissions.Where(x => x.IsActive).OrderBy(x => x.Code).Select(x => x.Code).ToListAsync(ct);
        var roleCodes = await (from ur in db.UserRoles join rp in db.RolePermissions on ur.RoleId equals rp.RoleId
            join permission in db.Permissions on rp.PermissionId equals permission.Id
            where ur.UserId == userId && permission.IsActive select permission.Code).Distinct().ToListAsync(ct);
        var overrides = await (from ov in db.UserPermissionOverrides join permission in db.Permissions on ov.PermissionId equals permission.Id
            where ov.UserId == userId && permission.IsActive select new { permission.Code, ov.IsGranted }).ToListAsync(ct);
        var result = new HashSet<string>(roleCodes, StringComparer.Ordinal);
        foreach (var item in overrides) { if (item.IsGranted) result.Add(item.Code); else result.Remove(item.Code); }
        return result.Order(StringComparer.Ordinal).ToArray();
    }

    private static async Task<User?> FindOwnerAsync(KiryanaDbContext db, CancellationToken ct) =>
        await (from user in db.Users join userRole in db.UserRoles on user.Id equals userRole.UserId
               join role in db.Roles on userRole.RoleId equals role.Id
               where role.NormalizedName == "OWNER" && !user.IsDeleted
               select user).FirstOrDefaultAsync(ct);

    private static async Task RevokeAllSessionsAsync(KiryanaDbContext db, Guid userId, string reason, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var sessions = await db.UserSessions.Where(x => x.UserId == userId && x.RevokedAtUtc == null).ToListAsync(ct);
        foreach (var session in sessions) { session.RevokedAtUtc = now; session.RevokedReason = reason; }
    }

    private static void ValidateCredentials(string? userName, string? fullName, string? password)
    {
        if (string.IsNullOrWhiteSpace(userName) || userName.Trim().Length is < 3 or > 64)
            throw AppException.Validation("username_invalid", "Username must contain 3 to 64 characters.");
        if (string.IsNullOrWhiteSpace(fullName) || fullName.Trim().Length > 128)
            throw AppException.Validation("name_invalid", "Enter a name up to 128 characters.");
        if (password is null || password.Length < 12) throw AppException.Validation("password_too_short", "Use a password with at least 12 characters.");
    }

    private static string? GetBearerToken(HttpRequest request)
    {
        var header = request.Headers.Authorization.ToString();
        return header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? header[7..].Trim() : null;
    }

    private static string HashToken(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static void AddAudit(KiryanaDbContext db, User user, HttpContext http, string action, string details, string outcome = "Success", string? entityId = null, string? after = null) =>
        db.AuditLogs.Add(new AuditLog
        {
            StoreId = user.StoreId,
            BranchId = user.HomeBranchId,
            UserId = user.Id,
            OccurredAtUtc = DateTimeOffset.UtcNow,
            Action = action,
            EntityType = nameof(User),
            EntityId = entityId ?? user.Id.ToString(),
            CorrelationId = http.TraceIdentifier.Length <= 36 ? Guid.TryParse(http.TraceIdentifier, out var correlation) ? correlation : null : null,
            HttpMethod = http.Request.Method,
            Path = http.Request.Path,
            IpAddress = http.Connection.RemoteIpAddress?.ToString(),
            Outcome = outcome,
            AfterJson = after,
            Details = details
        });
}

public sealed record PermissionRequirement(string Code);

public static class PermissionEndpointExtensions
{
    public static RouteHandlerBuilder RequirePermission(this RouteHandlerBuilder builder, string code) =>
        builder.WithMetadata(new PermissionRequirement(code));
}
