using MAMO.Contracts.Auth;
using MAMO.Core.Entities;
using MAMO.Core.Enums;
using MAMO.Core.Interfaces;
using MAMO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MAMO.Infrastructure.Services;

public sealed class AuthService : IAuthService
{
    private readonly IDbContextFactory<MamoDbContext> _contextFactory;
    private readonly IPasswordHasher _passwordHasher;
    private readonly SqliteWriteCoordinator _writeCoordinator;

    public AuthService(
        IDbContextFactory<MamoDbContext> contextFactory,
        IPasswordHasher passwordHasher,
        SqliteWriteCoordinator writeCoordinator)
    {
        _contextFactory = contextFactory;
        _passwordHasher = passwordHasher;
        _writeCoordinator = writeCoordinator;
    }

    public async Task<bool> AnyUserExistsAsync(CancellationToken ct = default)
    {
        await using var db = await _contextFactory.CreateDbContextAsync(ct);
        return await db.Users.AnyAsync(ct);
    }

    public async Task<User> CreateFirstAdminAsync(SetupFirstAdminRequest request, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Username);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.DisplayName);
        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 6)
        {
            throw new InvalidOperationException("يجب أن تتكون كلمة مرور المدير الرئيسي من 6 أحرف على الأقل.");
        }

        if (!string.IsNullOrWhiteSpace(request.Pin) && request.Pin.Length < 4)
        {
            throw new InvalidOperationException("يجب أن يتكون رمز PIN من 4 أرقام على الأقل.");
        }

        await _writeCoordinator.WriteLock.WaitAsync(ct);
        try
        {
            await using var db = await _contextFactory.CreateDbContextAsync(ct);
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            if (await db.Users.AnyAsync(ct))
            {
                throw new InvalidOperationException("تم إنشاء حساب المدير الرئيسي مسبقاً.");
            }

            var normalizedUsername = request.Username.Trim().ToLowerInvariant();
            var admin = new User
            {
                Username = normalizedUsername,
                DisplayName = request.DisplayName.Trim(),
                PasswordHash = _passwordHasher.HashSecret(request.Password),
                PinHash = string.IsNullOrWhiteSpace(request.Pin) ? null : _passwordHasher.HashSecret(request.Pin.Trim()),
                Role = UserRole.MainAdmin,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            };

            db.Users.Add(admin);

            foreach (PermissionModule module in Enum.GetValues<PermissionModule>())
            {
                db.RolePermissions.Add(new RolePermission
                {
                    UserId = admin.Id,
                    Module = module,
                    CanView = true,
                    CanCreate = true,
                    CanEdit = true,
                    CanReverse = true
                });
            }

            db.AuditLogs.Add(new AuditLog
            {
                UserId = admin.Id,
                ActorName = admin.DisplayName,
                Action = "SETUP_FIRST_ADMIN",
                EntityName = nameof(User),
                EntityId = admin.Id.ToString(),
                Details = $"تم إنشاء حساب المدير الرئيسي الأول ({admin.Username}).",
                SourceDevice = "WindowsDesktop",
                OccurredAtUtc = DateTime.UtcNow
            });

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return admin;
        }
        finally
        {
            _writeCoordinator.WriteLock.Release();
        }
    }

    public async Task<User?> ValidateCredentialsAsync(LoginRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Secret))
        {
            return null;
        }

        var normalizedUsername = request.Username.Trim().ToLowerInvariant();

        await _writeCoordinator.WriteLock.WaitAsync(ct);
        try
        {
            await using var db = await _contextFactory.CreateDbContextAsync(ct);
            var user = await db.Users
                .Include(u => u.Permissions)
                .FirstOrDefaultAsync(u => u.Username == normalizedUsername, ct);

            if (user is null || !user.IsActive)
            {
                db.AuditLogs.Add(new AuditLog
                {
                    ActorName = request.Username.Trim(),
                    Action = "LOGIN_FAILED",
                    EntityName = nameof(User),
                    Details = "محاولة تسجيل دخول فاشلة (مستخدم غير موجود أو معطل).",
                    SourceDevice = request.DeviceName ?? "WindowsDesktop",
                    OccurredAtUtc = DateTime.UtcNow
                });
                await db.SaveChangesAsync(ct);
                return null;
            }

            var isValid = request.IsPinLogin
                ? user.PinHash is not null && _passwordHasher.VerifySecret(request.Secret.Trim(), user.PinHash)
                : _passwordHasher.VerifySecret(request.Secret, user.PasswordHash);

            if (!isValid)
            {
                db.AuditLogs.Add(new AuditLog
                {
                    UserId = user.Id,
                    ActorName = user.DisplayName,
                    Action = "LOGIN_FAILED",
                    EntityName = nameof(User),
                    EntityId = user.Id.ToString(),
                    Details = "محاولة تسجيل دخول بكلمة مرور أو PIN غير صحيحة.",
                    SourceDevice = request.DeviceName ?? "WindowsDesktop",
                    OccurredAtUtc = DateTime.UtcNow
                });
                await db.SaveChangesAsync(ct);
                return null;
            }

            user.LastLoginAtUtc = DateTime.UtcNow;
            db.AuditLogs.Add(new AuditLog
            {
                UserId = user.Id,
                ActorName = user.DisplayName,
                Action = "LOGIN_SUCCESS",
                EntityName = nameof(User),
                EntityId = user.Id.ToString(),
                Details = "تم تسجيل الدخول بنجاح.",
                SourceDevice = request.DeviceName ?? "WindowsDesktop",
                OccurredAtUtc = DateTime.UtcNow
            });

            await db.SaveChangesAsync(ct);
            return user;
        }
        finally
        {
            _writeCoordinator.WriteLock.Release();
        }
    }

    public async Task<IReadOnlyList<PermissionModule>> GetUserModulesAsync(Guid userId, CancellationToken ct = default)
    {
        await using var db = await _contextFactory.CreateDbContextAsync(ct);
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null)
        {
            return Array.Empty<PermissionModule>();
        }

        if (user.Role == UserRole.MainAdmin)
        {
            return Enum.GetValues<PermissionModule>();
        }

        return await db.RolePermissions
            .AsNoTracking()
            .Where(p => p.UserId == userId && p.CanView)
            .Select(p => p.Module)
            .ToListAsync(ct);
    }
}
