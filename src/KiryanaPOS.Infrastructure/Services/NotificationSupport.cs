using KiryanaPOS.Domain.Catalog;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Domain.Finance;
using KiryanaPOS.Domain.SystemManagement;
using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Infrastructure.Services;

internal static class NotificationSupport
{
    public const string LowStockTemplateCode = "LOW_STOCK";
    public const string ExpenseRecordedTemplateCode = "EXPENSE_RECORDED";

    public static async Task CreateLowStockAlertsAsync(
        KiryanaDbContext db,
        PostingContext context,
        IEnumerable<(Product Product, long QuantityMilli, long ReorderLevelMilli)> candidates,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var owners = await LoadActiveOwnersAsync(db, context.Store.Id, cancellationToken);
        if (owners.Count == 0)
        {
            return;
        }

        foreach (var candidate in candidates
                     .Where(item => PostingSupport.IsLowStock(item.Product.IsStockTracked, item.QuantityMilli, item.ReorderLevelMilli))
                     .GroupBy(item => item.Product.Id)
                     .Select(group => group.Last()))
        {
            var product = candidate.Product;
            foreach (var owner in owners)
            {
                var alreadyOpen = await db.NotificationLogs.AnyAsync(
                    item => item.StoreId == context.Store.Id
                            && item.BranchId == context.Branch.Id
                            && item.UserId == owner.Id
                            && item.TemplateCode == LowStockTemplateCode
                            && item.RelatedDocumentId == product.Id
                            && item.Status != NotificationStatus.Read,
                    cancellationToken);
                if (alreadyOpen)
                {
                    continue;
                }

                var alert = new NotificationLog
                {
                    StoreId = context.Store.Id,
                    BranchId = context.Branch.Id,
                    UserId = owner.Id,
                    Channel = NotificationChannel.InApp,
                    TemplateCode = LowStockTemplateCode,
                    Recipient = owner.UserName,
                    Subject = $"Low stock: {product.Name}",
                    Body = $"{product.Name} ({product.Sku}) is at {FormatQuantity(candidate.QuantityMilli)} with reorder level {FormatQuantity(candidate.ReorderLevelMilli)}.",
                    Status = NotificationStatus.Sent,
                    RelatedDocumentId = product.Id,
                    CreatedAtUtc = now,
                    SentAtUtc = now
                };
                db.NotificationLogs.Add(alert);
                PostingSupport.AddAudit(
                    db,
                    context,
                    "notification.low_stock",
                    nameof(NotificationLog),
                    alert.Id,
                    $"{product.Sku}: {FormatQuantity(candidate.QuantityMilli)} / {FormatQuantity(candidate.ReorderLevelMilli)}");
            }
        }
    }

    public static async Task CreateExpenseAlertAsync(
        KiryanaDbContext db,
        PostingContext context,
        Expense expense,
        string categoryName,
        string methodName,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var owners = await LoadActiveOwnersAsync(db, context.Store.Id, cancellationToken);
        foreach (var owner in owners)
        {
            var alert = new NotificationLog
            {
                StoreId = context.Store.Id,
                BranchId = context.Branch.Id,
                UserId = owner.Id,
                Channel = NotificationChannel.InApp,
                TemplateCode = ExpenseRecordedTemplateCode,
                Recipient = owner.UserName,
                Subject = $"Expense recorded: {expense.DocumentNumber}",
                Body = $"{expense.DocumentNumber}: {categoryName} expense of {expense.AmountPaisa / 100m:0.00} paid by {methodName}. {expense.Description}",
                Status = NotificationStatus.Sent,
                RelatedDocumentType = DocumentType.Expense,
                RelatedDocumentId = expense.Id,
                CreatedAtUtc = now,
                SentAtUtc = now
            };
            db.NotificationLogs.Add(alert);
            PostingSupport.AddAudit(
                db,
                context,
                "notification.expense",
                nameof(NotificationLog),
                alert.Id,
                $"{expense.DocumentNumber}: {expense.AmountPaisa} paisa");
        }
    }

    private static async Task<List<User>> LoadActiveOwnersAsync(
        KiryanaDbContext db,
        Guid storeId,
        CancellationToken cancellationToken)
    {
        return await (
                from userRole in db.UserRoles
                join role in db.Roles on userRole.RoleId equals role.Id
                join user in db.Users on userRole.UserId equals user.Id
                where role.StoreId == storeId
                      && role.NormalizedName == "OWNER"
                      && role.IsActive
                      && !role.IsDeleted
                      && user.StoreId == storeId
                      && user.IsActive
                      && !user.IsDeleted
                select user)
            .Distinct()
            .OrderBy(user => user.UserName)
            .ToListAsync(cancellationToken);
    }

    private static string FormatQuantity(long quantityMilli) =>
        (quantityMilli / 1000m).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
}
