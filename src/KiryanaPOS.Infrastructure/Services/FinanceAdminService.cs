using System.Globalization;
using System.Text.Json;
using KiryanaPOS.Application.Abstractions;
using KiryanaPOS.Application.Common;
using KiryanaPOS.Contracts.Finance;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Finance;
using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Infrastructure.Services;

public sealed class FinanceAdminService : IFinanceAdminService
{
    private const string ManagePermission = "finance.manage";
    private readonly KiryanaDbContext _db;

    public FinanceAdminService(KiryanaDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<AccountDto>> GetAccountsAsync(CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, ManagePermission, cancellationToken);
        return await _db.Accounts
            .Where(item => item.StoreId == context.Store.Id && !item.IsDeleted)
            .OrderBy(item => item.Code)
            .ThenBy(item => item.Name)
            .Select(item => ToDto(item))
            .ToListAsync(cancellationToken);
    }

    public async Task<AccountDto> SaveAccountAsync(SaveAccountRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var code = (request.Code ?? string.Empty).Trim().ToUpperInvariant();
        var name = (request.Name ?? string.Empty).Trim();
        var description = Clean(request.Description);
        if (code.Length is < 1 or > 32 || name.Length is < 1 or > 128 || description?.Length > 512)
        {
            throw AppException.Validation("account_invalid", "Account code, name or description is invalid or too long.");
        }

        if (!Enum.TryParse<AccountType>(request.AccountType?.Trim(), true, out var accountType)
            || !Enum.IsDefined(accountType))
        {
            throw AppException.Validation("account_type_invalid", "Select a valid account type.");
        }

        if (!Enum.TryParse<NormalBalance>(request.NormalBalance?.Trim(), true, out var normalBalance)
            || !Enum.IsDefined(normalBalance))
        {
            throw AppException.Validation("account_normal_balance_invalid", "Select a valid normal balance.");
        }

        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, ManagePermission, cancellationToken);

        if (request.ParentAccountId is { } parentId)
        {
            if (request.Id is { } selfId && parentId == selfId)
            {
                throw AppException.Validation("account_parent_invalid", "An account cannot be its own parent.");
            }

            var parent = await _db.Accounts.FirstOrDefaultAsync(
                item => item.Id == parentId && item.StoreId == context.Store.Id && !item.IsDeleted,
                cancellationToken) ?? throw AppException.Validation("account_parent_invalid", "Select a valid parent account.");
            var cursor = parent;
            var visited = new HashSet<Guid>();
            while (cursor is not null && visited.Add(cursor.Id))
            {
                if (cursor.Id == request.Id)
                {
                    throw AppException.Validation("account_parent_invalid", "Account hierarchy cannot contain a cycle.");
                }

                cursor = cursor.ParentAccountId is { } nextId
                    ? await _db.Accounts.FirstOrDefaultAsync(item => item.Id == nextId && item.StoreId == context.Store.Id, cancellationToken)
                    : null;
            }
        }

        var existing = request.Id is { } accountId
            ? await _db.Accounts.FirstOrDefaultAsync(
                item => item.Id == accountId && item.StoreId == context.Store.Id && !item.IsDeleted,
                cancellationToken) ?? throw AppException.NotFound("Account was not found.")
            : null;
        var existingId = existing?.Id ?? Guid.Empty;
        var duplicateCode = await _db.Accounts.AnyAsync(
            item => item.StoreId == context.Store.Id
                    && !item.IsDeleted
                    && item.Code == code
                    && item.Id != existingId,
            cancellationToken);
        if (duplicateCode)
        {
            throw AppException.Conflict("account_code_duplicate", "That account code is already in use.");
        }

        if (existing is not null)
        {
            if (existing.IsSystemAccount
                && (existing.Code != code
                    || existing.AccountType != accountType
                    || existing.NormalBalance != normalBalance
                    || existing.ParentAccountId != request.ParentAccountId
                    || existing.IsActive != request.IsActive))
            {
                throw AppException.Validation("system_account_protected", "System account code, type, balance, hierarchy and active state cannot be changed.");
            }

            if (existing.IsActive && !request.IsActive)
            {
                if (existing.IsControlAccount || existing.IsSystemAccount)
                {
                    throw AppException.Validation("account_in_use", "Control and system accounts cannot be deactivated.");
                }

                var used = await _db.JournalLines.AnyAsync(line => line.AccountId == existing.Id, cancellationToken);
                if (used)
                {
                    throw AppException.Validation("account_in_use", "An account referenced by journal entries cannot be deactivated.");
                }
            }
        }

        var beforeJson = existing is null
            ? null
            : JsonSerializer.Serialize(new
            {
                existing.Code,
                existing.Name,
                AccountType = existing.AccountType.ToString(),
                NormalBalance = existing.NormalBalance.ToString(),
                existing.ParentAccountId,
                existing.IsActive,
                existing.Description
            });
        var now = DateTimeOffset.UtcNow;
        var entity = existing ?? new Account
        {
            StoreId = context.Store.Id,
            IsSystemAccount = false,
            IsControlAccount = false,
            CreatedAtUtc = now,
            CreatedByUserId = context.Operator.Id,
            RowVersion = 1
        };
        entity.Code = code;
        entity.Name = name;
        entity.AccountType = accountType;
        entity.NormalBalance = normalBalance;
        entity.ParentAccountId = request.ParentAccountId;
        entity.Description = description;
        if (!entity.IsSystemAccount)
        {
            entity.IsActive = request.IsActive;
        }

        entity.UpdatedAtUtc = now;
        entity.UpdatedByUserId = context.Operator.Id;
        if (existing is null)
        {
            _db.Accounts.Add(entity);
        }

        var afterJson = JsonSerializer.Serialize(new
        {
            entity.Code,
            entity.Name,
            AccountType = entity.AccountType.ToString(),
            NormalBalance = entity.NormalBalance.ToString(),
            entity.ParentAccountId,
            entity.IsActive,
            entity.Description
        });
        PostingSupport.AddAudit(
            _db,
            context,
            existing is null ? "finance.account_created" : "finance.account_updated",
            nameof(Account),
            entity.Id,
            $"{entity.Code} · {entity.Name}",
            beforeJson,
            afterJson);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToDto(entity);
    }

    public async Task<IReadOnlyList<FiscalPeriodDto>> GetFiscalPeriodsAsync(CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, ManagePermission, cancellationToken);
        return await _db.FiscalPeriods
            .Where(item => item.StoreId == context.Store.Id)
            .OrderByDescending(item => item.StartDate)
            .ThenByDescending(item => item.Id)
            .Select(item => ToDto(item))
            .ToListAsync(cancellationToken);
    }

    public async Task<FiscalPeriodDto> SaveFiscalPeriodAsync(SaveFiscalPeriodRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var name = (request.Name ?? string.Empty).Trim();
        if (name.Length is < 1 or > 100)
        {
            throw AppException.Validation("fiscal_period_invalid", "Fiscal period name is required and must be at most 100 characters.");
        }

        if (!DateOnly.TryParseExact(request.StartDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var startDate)
            || !DateOnly.TryParseExact(request.EndDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var endDate)
            || startDate > endDate)
        {
            throw AppException.Validation("fiscal_period_dates_invalid", "Use valid yyyy-MM-dd dates with the start on or before the end.");
        }

        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, ManagePermission, cancellationToken);
        var existing = request.Id is { } periodId
            ? await _db.FiscalPeriods.FirstOrDefaultAsync(
                item => item.Id == periodId && item.StoreId == context.Store.Id,
                cancellationToken) ?? throw AppException.NotFound("Fiscal period was not found.")
            : null;
        if (existing?.Status == FiscalPeriodStatus.Closed)
        {
            throw AppException.Conflict("period_closed", "Reopen the fiscal period before editing its dates or name.");
        }

        var existingPeriodId = existing?.Id ?? Guid.Empty;
        var overlap = await _db.FiscalPeriods.AnyAsync(
            item => item.StoreId == context.Store.Id
                    && item.Id != existingPeriodId
                    && item.StartDate <= endDate
                    && item.EndDate >= startDate,
            cancellationToken);
        if (overlap)
        {
            throw AppException.Conflict("fiscal_period_overlap", "Fiscal periods cannot overlap.");
        }

        var beforeJson = existing is null
            ? null
            : JsonSerializer.Serialize(new
            {
                existing.Name,
                StartDate = existing.StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                EndDate = existing.EndDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Status = existing.Status.ToString()
            });
        var entity = existing ?? new FiscalPeriod
        {
            StoreId = context.Store.Id,
            Status = FiscalPeriodStatus.Open
        };
        entity.Name = name;
        entity.StartDate = startDate;
        entity.EndDate = endDate;
        if (existing is null)
        {
            _db.FiscalPeriods.Add(entity);
        }

        var afterJson = JsonSerializer.Serialize(new
        {
            entity.Name,
            StartDate = entity.StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            EndDate = entity.EndDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Status = entity.Status.ToString()
        });
        PostingSupport.AddAudit(
            _db,
            context,
            existing is null ? "finance.fiscal_period_created" : "finance.fiscal_period_updated",
            nameof(FiscalPeriod),
            entity.Id,
            $"{entity.Name}: {entity.StartDate:yyyy-MM-dd}..{entity.EndDate:yyyy-MM-dd}",
            beforeJson,
            afterJson);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToDto(entity);
    }

    public Task<FiscalPeriodDto> CloseFiscalPeriodAsync(Guid id, CancellationToken cancellationToken = default) =>
        SetFiscalPeriodStatusAsync(id, close: true, cancellationToken);

    public Task<FiscalPeriodDto> ReopenFiscalPeriodAsync(Guid id, CancellationToken cancellationToken = default) =>
        SetFiscalPeriodStatusAsync(id, close: false, cancellationToken);

    private async Task<FiscalPeriodDto> SetFiscalPeriodStatusAsync(
        Guid id,
        bool close,
        CancellationToken cancellationToken)
    {
        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, ManagePermission, cancellationToken);
        var period = await _db.FiscalPeriods.FirstOrDefaultAsync(
            item => item.Id == id && item.StoreId == context.Store.Id,
            cancellationToken) ?? throw AppException.NotFound("Fiscal period was not found.");
        if (close)
        {
            if (period.Status == FiscalPeriodStatus.Closed)
            {
                await transaction.CommitAsync(cancellationToken);
                return ToDto(period);
            }

            var hasLaterOpenPeriod = await _db.FiscalPeriods.AnyAsync(
                item => item.StoreId == context.Store.Id
                        && item.Id != period.Id
                        && item.Status == FiscalPeriodStatus.Open
                        && item.StartDate > period.StartDate,
                cancellationToken);
            if (hasLaterOpenPeriod)
            {
                throw AppException.Conflict("fiscal_period_close_order", "Close newer open fiscal periods before closing this one.");
            }

            period.Status = FiscalPeriodStatus.Closed;
            period.ClosedAtUtc = DateTimeOffset.UtcNow;
            period.ClosedByUserId = context.Operator.Id;
        }
        else
        {
            if (period.Status == FiscalPeriodStatus.Open)
            {
                await transaction.CommitAsync(cancellationToken);
                return ToDto(period);
            }

            var overlapsAnother = await _db.FiscalPeriods.AnyAsync(
                item => item.StoreId == context.Store.Id
                        && item.Id != period.Id
                        && item.StartDate <= period.EndDate
                        && item.EndDate >= period.StartDate,
                cancellationToken);
            if (overlapsAnother)
            {
                throw AppException.Conflict("fiscal_period_overlap", "The reopened fiscal period would overlap another period.");
            }

            period.Status = FiscalPeriodStatus.Open;
            period.ClosedAtUtc = null;
            period.ClosedByUserId = null;
        }

        PostingSupport.AddAudit(
            _db,
            context,
            close ? "finance.fiscal_period_closed" : "finance.fiscal_period_reopened",
            nameof(FiscalPeriod),
            period.Id,
            $"{period.Name}: {period.StartDate:yyyy-MM-dd}..{period.EndDate:yyyy-MM-dd}",
            afterJson: JsonSerializer.Serialize(new { Status = period.Status.ToString() }));
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToDto(period);
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static AccountDto ToDto(Account item) => new(
        item.Id,
        item.Code,
        item.Name,
        item.AccountType.ToString(),
        item.NormalBalance.ToString(),
        item.ParentAccountId,
        item.IsControlAccount,
        item.IsSystemAccount,
        item.IsActive,
        item.Description);

    private static FiscalPeriodDto ToDto(FiscalPeriod item) => new(
        item.Id,
        item.Name,
        item.StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        item.EndDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        item.Status.ToString(),
        item.ClosedAtUtc,
        item.ClosedByUserId);
}
