using KiryanaPOS.Application.Common;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Infrastructure.Services;

internal static class PostingPermissions
{
    public static Task<bool> IsOwnerAsync(KiryanaDbContext db, User user, CancellationToken ct) =>
        (from userRole in db.UserRoles
         join role in db.Roles on userRole.RoleId equals role.Id
         where userRole.UserId == user.Id && role.NormalizedName == "OWNER" && role.IsActive && !role.IsDeleted
         select userRole.Id).AnyAsync(ct);

    public static async Task<bool> HasAsync(KiryanaDbContext db, User user, string code, CancellationToken ct)
    {
        if (await IsOwnerAsync(db, user, ct)) return true;
        var permissionId = await db.Permissions.Where(x => x.Code == code && x.IsActive).Select(x => (Guid?)x.Id).SingleOrDefaultAsync(ct);
        if (permissionId is null) return false;
        var overrideValue = await db.UserPermissionOverrides.Where(x => x.UserId == user.Id && x.PermissionId == permissionId)
            .Select(x => (bool?)x.IsGranted).SingleOrDefaultAsync(ct);
        var roleGrant = await (from userRole in db.UserRoles
                               join rolePermission in db.RolePermissions on userRole.RoleId equals rolePermission.RoleId
                               where userRole.UserId == user.Id && rolePermission.PermissionId == permissionId
                               select userRole.Id).AnyAsync(ct);
        return overrideValue ?? roleGrant;
    }

    public static async Task RequireAsync(KiryanaDbContext db, User user, string code, CancellationToken ct)
    {
        if (!await HasAsync(db, user, code, ct))
            throw new AppException("permission_denied", "Your account does not have permission for this action.", 403);
    }
}
