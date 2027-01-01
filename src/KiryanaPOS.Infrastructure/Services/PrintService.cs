using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using KiryanaPOS.Application.Abstractions;
using KiryanaPOS.Application.Common;
using KiryanaPOS.Contracts.Printing;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Domain.Finance;
using KiryanaPOS.Domain.Purchasing;
using KiryanaPOS.Domain.Sales;
using KiryanaPOS.Domain.SystemManagement;
using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Infrastructure.Services;

/// <summary>
/// Durable receipt templates and print jobs. Templates are stored per store/language/document type
/// and print jobs retain the exact rendered payload and status history so reprinting and printer
/// recovery do not depend on mutating the source financial document.
/// </summary>
public sealed class PrintService : IPrintService
{
    private const int MaxPayloadLength = 16_000;
    private static readonly Regex PlaceholderPattern = new(@"\{\{\s*([A-Za-z0-9_.]+)\s*\}\}", RegexOptions.Compiled);

    private readonly KiryanaDbContext _db;

    public PrintService(KiryanaDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<ReceiptTemplateDto>> GetTemplatesAsync(CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, "settings.manage", cancellationToken);
        return await _db.ReceiptTemplates
            .Where(item => item.StoreId == context.Store.Id && !item.IsDeleted)
            .OrderBy(item => item.DocumentType)
            .ThenBy(item => item.LanguageCode)
            .ThenByDescending(item => item.IsDefault)
            .ThenBy(item => item.Name)
            .Select(item => new ReceiptTemplateDto(
                item.Id,
                item.Code,
                item.Name,
                item.DocumentType.ToString(),
                item.LanguageCode,
                item.PaperWidthMm,
                item.TemplateBody,
                item.HeaderText,
                item.FooterText,
                item.IsDefault,
                item.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<ReceiptTemplateDto> SaveTemplateAsync(
        SaveReceiptTemplateRequest request,
        CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, "settings.manage", cancellationToken);
        if (!Enum.TryParse<ReceiptDocumentType>(request.DocumentType, ignoreCase: true, out var documentType))
        {
            throw AppException.Validation("template_document_type_invalid", "Document type must be SaleReceipt, SaleReturnReceipt, PurchaseReceipt or PaymentReceipt.");
        }

        var code = (request.Code ?? string.Empty).Trim().ToUpperInvariant();
        var name = (request.Name ?? string.Empty).Trim();
        var languageCode = (request.LanguageCode ?? string.Empty).Trim().ToLowerInvariant();
        var body = string.IsNullOrWhiteSpace(request.TemplateBody) ? "{}" : request.TemplateBody.Trim();
        var header = string.IsNullOrWhiteSpace(request.HeaderText) ? null : request.HeaderText.Trim();
        var footer = string.IsNullOrWhiteSpace(request.FooterText) ? null : request.FooterText.Trim();
        if (code.Length is < 1 or > 32 || name.Length is < 1 or > 128 || request.PaperWidthMm is not (58 or 80)
            || body.Length > MaxPayloadLength || header?.Length > 1000 || footer?.Length > 1000)
        {
            throw AppException.Validation("template_invalid", "Template code/name/body/width is invalid (width must be 58 or 80 mm).");
        }

        if (body.StartsWith('{') && !LooksLikeJson(body))
        {
            throw AppException.Validation("template_body_invalid", "Template body starting with '{' must be valid JSON.");
        }

        if (request.IsDefault && !request.IsActive)
        {
            throw AppException.Validation("template_inactive_default", "An inactive template cannot be the default template.");
        }

        var languageExists = await _db.Languages.AnyAsync(item => item.Code == languageCode && item.IsActive, cancellationToken);
        if (!languageExists)
        {
            throw AppException.Validation("template_language_invalid", "Template language must be an active supported language.");
        }

        var duplicate = await _db.ReceiptTemplates.AnyAsync(
            item => item.StoreId == context.Store.Id && item.Code == code && item.LanguageCode == languageCode
                    && !item.IsDeleted && item.Id != request.Id,
            cancellationToken);
        if (duplicate)
        {
            throw AppException.Conflict("template_code_exists", "A template with this code and language already exists.");
        }

        ReceiptTemplate? existing = null;
        if (request.Id is Guid id)
        {
            existing = await _db.ReceiptTemplates.FirstOrDefaultAsync(
                item => item.Id == id && item.StoreId == context.Store.Id && !item.IsDeleted,
                cancellationToken) ?? throw AppException.NotFound("Receipt template was not found.");
        }

        if (request.IsDefault)
        {
            var others = await _db.ReceiptTemplates
                .Where(item => item.StoreId == context.Store.Id && item.DocumentType == documentType
                               && item.LanguageCode == languageCode && item.IsDefault && !item.IsDeleted
                               && item.Id != request.Id)
                .ToListAsync(cancellationToken);
            foreach (var other in others)
            {
                other.IsDefault = false;
                other.UpdatedAtUtc = DateTimeOffset.UtcNow;
                other.UpdatedByUserId = context.Operator.Id;
            }
        }

        using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        var entity = existing ?? new ReceiptTemplate
        {
            StoreId = context.Store.Id,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            CreatedByUserId = context.Operator.Id
        };
        entity.Code = code;
        entity.Name = name;
        entity.DocumentType = documentType;
        entity.LanguageCode = languageCode;
        entity.PaperWidthMm = request.PaperWidthMm;
        entity.TemplateBody = body;
        entity.HeaderText = header;
        entity.FooterText = footer;
        entity.IsDefault = request.IsDefault;
        entity.IsActive = request.IsActive;
        entity.UpdatedAtUtc = DateTimeOffset.UtcNow;
        entity.UpdatedByUserId = context.Operator.Id;
        if (existing is null)
        {
            _db.ReceiptTemplates.Add(entity);
        }

        PostingSupport.AddAudit(
            _db,
            context,
            "print.template_saved",
            nameof(ReceiptTemplate),
            entity.Id,
            $"{entity.Code} ({entity.DocumentType}/{entity.LanguageCode}) default={entity.IsDefault} active={entity.IsActive}");
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToDto(entity);
    }

    public async Task DeleteTemplateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, "settings.manage", cancellationToken);
        var template = await _db.ReceiptTemplates.FirstOrDefaultAsync(
            item => item.Id == id && item.StoreId == context.Store.Id && !item.IsDeleted,
            cancellationToken) ?? throw AppException.NotFound("Receipt template was not found.");
        template.IsDeleted = true;
        template.IsDefault = false;
        template.IsActive = false;
        template.DeletedAtUtc = DateTimeOffset.UtcNow;
        template.DeletedByUserId = context.Operator.Id;
        template.UpdatedAtUtc = DateTimeOffset.UtcNow;
        template.UpdatedByUserId = context.Operator.Id;
        PostingSupport.AddAudit(_db, context, "print.template_deleted", nameof(ReceiptTemplate), template.Id, template.Code);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<PrintJobDto> CreatePrintJobAsync(
        CreatePrintJobRequest request,
        CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var documentType = ParseDocumentType(request.DocumentType);
        if (request.Copies is < 1 or > 10)
        {
            throw AppException.Validation("print_copies_invalid", "Copies must be between 1 and 10.");
        }

        var printerName = string.IsNullOrWhiteSpace(request.PrinterName) ? null : request.PrinterName.Trim();
        if (printerName?.Length > 128)
        {
            throw AppException.Validation("print_printer_invalid", "Printer name is too long.");
        }

        var languageCode = string.IsNullOrWhiteSpace(request.LanguageCode)
            ? context.Store.DefaultLanguageCode
            : request.LanguageCode.Trim().ToLowerInvariant();
        if (!await _db.Languages.AnyAsync(item => item.Code == languageCode && item.IsActive, cancellationToken))
        {
            throw AppException.Validation("print_language_invalid", "Print language must be an active supported language.");
        }

        DeviceRegistration? device = null;
        if (request.DeviceRegistrationId is Guid deviceId)
        {
            device = await _db.DeviceRegistrations.FirstOrDefaultAsync(
                item => item.Id == deviceId && item.StoreId == context.Store.Id,
                cancellationToken);
            if (device is null || !device.IsActive || !device.IsTrusted || device.RevokedAtUtc is not null)
            {
                throw AppException.Validation("print_device_invalid", "Print device must be an active, trusted registered device.");
            }
        }

        ReceiptTemplate? template;
        if (request.ReceiptTemplateId is Guid templateId)
        {
            template = await _db.ReceiptTemplates.FirstOrDefaultAsync(
                item => item.Id == templateId && item.StoreId == context.Store.Id && !item.IsDeleted,
                cancellationToken);
            if (template is null || !template.IsActive)
            {
                throw AppException.Validation("print_template_invalid", "Selected receipt template is not active or was not found.");
            }

            if (template.DocumentType != documentType)
            {
                throw AppException.Validation("print_template_type_mismatch", "Selected receipt template is for a different document type.");
            }
        }
        else
        {
            template = await _db.ReceiptTemplates
                            .Where(item => item.StoreId == context.Store.Id && !item.IsDeleted && item.IsActive
                                           && item.DocumentType == documentType && item.LanguageCode == languageCode)
                            .OrderByDescending(item => item.IsDefault)
                            .ThenBy(item => item.Name)
                            .FirstOrDefaultAsync(cancellationToken)
                        ?? await _db.ReceiptTemplates
                            .Where(item => item.StoreId == context.Store.Id && !item.IsDeleted && item.IsActive
                                           && item.DocumentType == documentType)
                            .OrderByDescending(item => item.IsDefault)
                            .ThenBy(item => item.Name)
                            .FirstOrDefaultAsync(cancellationToken);
        }

        var rendered = await RenderDocumentAsync(context, documentType, request.DocumentId, template, languageCode, cancellationToken);
        if (rendered.Html.Length > MaxPayloadLength)
        {
            throw AppException.Validation("print_payload_too_large", "Rendered receipt exceeds the maximum print payload length.");
        }

        using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        var job = new PrintJob
        {
            StoreId = context.Store.Id,
            BranchId = context.Branch.Id,
            DeviceRegistrationId = device?.Id,
            ReceiptTemplateId = template?.Id,
            DocumentType = documentType,
            DocumentId = rendered.DocumentId,
            DocumentNumberSnapshot = rendered.DocumentNumber,
            LanguageCode = languageCode,
            PrinterName = printerName,
            Copies = request.Copies,
            Payload = rendered.Html,
            Status = PrintJobStatus.Pending,
            AttemptCount = 0,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            CreatedByUserId = context.Operator.Id
        };
        _db.PrintJobs.Add(job);
        PostingSupport.AddAudit(
            _db,
            context,
            "print.job_created",
            nameof(PrintJob),
            job.Id,
            $"{documentType} {job.DocumentNumberSnapshot} copies={job.Copies} language={job.LanguageCode} template={template?.Code ?? "built-in"}");
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToDto(job);
    }

    public async Task<IReadOnlyList<PrintJobDto>> GetPrintJobsAsync(
        Guid? documentId = null,
        string? status = null,
        int limit = 100,
        CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var query = _db.PrintJobs.Where(item => item.StoreId == context.Store.Id);
        if (documentId is Guid id)
        {
            query = query.Where(item => item.DocumentId == id);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            var parsed = ParseJobStatus(status);
            query = query.Where(item => item.Status == parsed);
        }

        var take = Math.Clamp(limit, 1, 200);
        return await query
            .OrderByDescending(item => item.CreatedAtUtc)
            .ThenByDescending(item => item.Id)
            .Take(take)
            .Select(item => new PrintJobDto(
                item.Id,
                item.ReceiptTemplateId,
                item.DeviceRegistrationId,
                item.DocumentType.ToString(),
                item.DocumentId,
                item.DocumentNumberSnapshot,
                item.LanguageCode,
                item.PrinterName,
                item.Copies,
                item.Payload,
                item.Status.ToString(),
                item.AttemptCount,
                item.LastError,
                item.CreatedAtUtc,
                item.PrintedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<PrintJobDto> UpdatePrintJobStatusAsync(
        Guid id,
        UpdatePrintJobStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var job = await _db.PrintJobs.FirstOrDefaultAsync(
            item => item.Id == id && item.StoreId == context.Store.Id,
            cancellationToken) ?? throw AppException.NotFound("Print job was not found.");
        var target = ParseJobStatus(request.Status);
        if (target == job.Status)
        {
            return ToDto(job);
        }

        var allowed = job.Status switch
        {
            PrintJobStatus.Pending => target is PrintJobStatus.Printing or PrintJobStatus.Printed or PrintJobStatus.Failed or PrintJobStatus.Cancelled,
            PrintJobStatus.Printing => target is PrintJobStatus.Printed or PrintJobStatus.Failed or PrintJobStatus.Cancelled,
            PrintJobStatus.Failed => target is PrintJobStatus.Pending or PrintJobStatus.Printing or PrintJobStatus.Printed or PrintJobStatus.Cancelled,
            _ => false
        };
        if (!allowed)
        {
            throw AppException.Conflict("print_job_status_invalid", $"Print job cannot move from {job.Status} to {target}.");
        }

        var error = string.IsNullOrWhiteSpace(request.Error) ? null : request.Error.Trim();
        if (error?.Length > 1000)
        {
            error = error[..1000];
        }

        if (target is PrintJobStatus.Printing || (target == PrintJobStatus.Printed && job.Status != PrintJobStatus.Printing))
        {
            job.AttemptCount++;
        }

        job.Status = target;
        job.LastError = target == PrintJobStatus.Failed ? error ?? "Printer failed." : null;
        job.PrintedAtUtc = target == PrintJobStatus.Printed ? DateTimeOffset.UtcNow : job.PrintedAtUtc;
        job.UpdatedAtUtc = DateTimeOffset.UtcNow;
        job.UpdatedByUserId = context.Operator.Id;
        PostingSupport.AddAudit(
            _db,
            context,
            "print.job_status",
            nameof(PrintJob),
            job.Id,
            $"{job.Status} attempt={job.AttemptCount}{(job.LastError is null ? string.Empty : $": {job.LastError}")}");
        await _db.SaveChangesAsync(cancellationToken);
        return ToDto(job);
    }

    private async Task<RenderedDocument> RenderDocumentAsync(
        PostingContext context,
        ReceiptDocumentType documentType,
        Guid documentId,
        ReceiptTemplate? template,
        string languageCode,
        CancellationToken cancellationToken)
    {
        var store = context.Store;
        var settings = await _db.AppSettings
            .Where(item => item.StoreId == store.Id && item.BranchId == null)
            .ToDictionaryAsync(item => item.SettingKey, item => item.SettingValue ?? string.Empty, cancellationToken);
        var headerText = template?.HeaderText ?? settings.GetValueOrDefault("receipt.header", string.Empty);
        var footerText = template?.FooterText ?? settings.GetValueOrDefault("receipt.footer", string.Empty);

        string documentNumber;
        DateTimeOffset documentDate;
        string partyLabel;
        string partyName;
        string partyDetail;
        long subtotal;
        long discount;
        long tax;
        long grandTotal;
        long paid;
        long credit;
        string? notes;
        var items = new List<PrintLine>();
        var payments = new List<PrintLine>();

        switch (documentType)
        {
            case ReceiptDocumentType.SaleReceipt:
            {
                var sale = await _db.Sales.FirstOrDefaultAsync(
                    item => item.Id == documentId && item.StoreId == store.Id,
                    cancellationToken) ?? throw AppException.NotFound("Sale was not found.");
                var customer = sale.CustomerId is Guid customerId
                    ? await _db.Customers.FirstOrDefaultAsync(item => item.Id == customerId, cancellationToken)
                    : null;
                documentNumber = sale.DocumentNumber;
                documentDate = sale.SaleDateUtc;
                partyLabel = "Customer";
                partyName = customer?.Name ?? "Walk-in customer";
                partyDetail = customer?.Phone ?? string.Empty;
                subtotal = sale.SubtotalPaisa;
                discount = sale.LineDiscountTotalPaisa + sale.InvoiceDiscountPaisa;
                tax = sale.TaxTotalPaisa;
                grandTotal = sale.GrandTotalPaisa;
                paid = sale.PaidTotalPaisa + sale.AdvanceAppliedPaisa;
                credit = sale.CreditPaisa;
                notes = sale.Notes;
                items = await _db.SaleItems
                    .Where(item => item.SaleId == sale.Id)
                    .OrderBy(item => item.LineNumber)
                    .Select(item => new PrintLine(
                        item.ProductNameSnapshot,
                        item.UnitNameSnapshot,
                        item.QuantityMilli,
                        item.UnitPricePaisa,
                        item.LineTotalPaisa))
                    .ToListAsync(cancellationToken);
                payments = await PaymentLinesAsync(_db, _db.Payments.Where(item => item.SaleId == sale.Id && item.Status == PaymentStatus.Posted), cancellationToken);
                break;
            }
            case ReceiptDocumentType.SaleReturnReceipt:
            {
                var saleReturn = await _db.SaleReturns.FirstOrDefaultAsync(
                    item => item.Id == documentId && item.StoreId == store.Id,
                    cancellationToken) ?? throw AppException.NotFound("Sale return was not found.");
                var customer = saleReturn.CustomerId is Guid customerId
                    ? await _db.Customers.FirstOrDefaultAsync(item => item.Id == customerId, cancellationToken)
                    : null;
                documentNumber = saleReturn.DocumentNumber;
                documentDate = saleReturn.ReturnDateUtc;
                partyLabel = "Customer";
                partyName = customer?.Name ?? "Walk-in customer";
                partyDetail = customer?.Phone ?? string.Empty;
                subtotal = saleReturn.SubtotalPaisa;
                discount = 0;
                tax = saleReturn.TaxTotalPaisa;
                grandTotal = saleReturn.GrandTotalPaisa;
                paid = saleReturn.RefundedPaisa;
                credit = saleReturn.CreditPaisa;
                notes = saleReturn.Reason ?? saleReturn.Notes;
                items = await _db.SaleReturnItems
                    .Where(item => item.SaleReturnId == saleReturn.Id)
                    .OrderBy(item => item.LineNumber)
                    .Select(item => new PrintLine(
                        item.ProductNameSnapshot,
                        item.UnitNameSnapshot,
                        item.QuantityMilli,
                        item.UnitPricePaisa,
                        item.LineTotalPaisa))
                    .ToListAsync(cancellationToken);
                payments = await PaymentLinesAsync(_db, _db.Payments.Where(item => item.SaleReturnId == saleReturn.Id && item.Status == PaymentStatus.Posted), cancellationToken);
                break;
            }
            case ReceiptDocumentType.PurchaseReceipt:
            {
                var purchase = await _db.Purchases.FirstOrDefaultAsync(
                    item => item.Id == documentId && item.StoreId == store.Id,
                    cancellationToken) ?? throw AppException.NotFound("Purchase was not found.");
                var supplier = await _db.Suppliers.FirstOrDefaultAsync(item => item.Id == purchase.SupplierId, cancellationToken);
                documentNumber = purchase.DocumentNumber;
                documentDate = purchase.PurchaseDateUtc;
                partyLabel = "Supplier";
                partyName = supplier?.Name ?? "Supplier";
                partyDetail = purchase.SupplierInvoiceNumber ?? supplier?.Phone ?? string.Empty;
                subtotal = purchase.GrossTotalPaisa;
                discount = purchase.LineDiscountTotalPaisa + purchase.InvoiceDiscountPaisa;
                tax = purchase.TaxTotalPaisa;
                grandTotal = purchase.GrandTotalPaisa;
                paid = purchase.PaidTotalPaisa + purchase.AdvanceAppliedPaisa;
                credit = purchase.CreditPaisa;
                notes = purchase.Notes;
                items = await _db.PurchaseItems
                    .Where(item => item.PurchaseId == purchase.Id)
                    .OrderBy(item => item.LineNumber)
                    .Select(item => new PrintLine(
                        item.ProductNameSnapshot,
                        item.UnitNameSnapshot,
                        item.QuantityMilli,
                        item.UnitCostPaisa,
                        item.LineTotalPaisa))
                    .ToListAsync(cancellationToken);
                payments = await PaymentLinesAsync(_db, _db.Payments.Where(item => item.PurchaseId == purchase.Id && item.Status == PaymentStatus.Posted), cancellationToken);
                break;
            }
            case ReceiptDocumentType.PaymentReceipt:
            {
                var payment = await _db.Payments.FirstOrDefaultAsync(
                    item => item.Id == documentId && item.StoreId == store.Id,
                    cancellationToken) ?? throw AppException.NotFound("Payment was not found.");
                var method = await _db.PaymentMethods.FirstOrDefaultAsync(item => item.Id == payment.PaymentMethodId, cancellationToken);
                string name;
                if (payment.CustomerId is Guid customerId)
                {
                    name = await _db.Customers.Where(item => item.Id == customerId).Select(item => item.Name).FirstOrDefaultAsync(cancellationToken) ?? "Customer";
                }
                else if (payment.SupplierId is Guid supplierId)
                {
                    name = await _db.Suppliers.Where(item => item.Id == supplierId).Select(item => item.Name).FirstOrDefaultAsync(cancellationToken) ?? "Supplier";
                }
                else
                {
                    name = payment.CustomerId is not null ? "Customer" : "Supplier";
                }

                documentNumber = payment.DocumentNumber;
                documentDate = payment.PaidAtUtc;
                partyLabel = payment.CustomerId is not null ? "Customer" : "Supplier";
                partyName = name;
                partyDetail = payment.ReferenceNumber ?? string.Empty;
                subtotal = payment.AmountPaisa;
                discount = 0;
                tax = 0;
                grandTotal = payment.AmountPaisa;
                paid = payment.AmountPaisa;
                credit = 0;
                notes = payment.Notes;
                payments.Add(new PrintLine(
                    method?.Name ?? "Payment",
                    string.Empty,
                    1000,
                    payment.AmountPaisa,
                    payment.AmountPaisa));
                break;
            }
            default:
                throw AppException.Validation("print_document_type_invalid", "Unsupported receipt document type.");
        }

        var tokens = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["StoreName"] = store.Name,
            ["StoreAddress"] = string.Join(", ", new[] { store.AddressLine1, store.AddressLine2, store.City, store.Province }.Where(value => !string.IsNullOrWhiteSpace(value))),
            ["StorePhone"] = store.Phone ?? string.Empty,
            ["DocumentNumber"] = documentNumber,
            ["DocumentType"] = documentType.ToString(),
            ["DocumentDate"] = documentDate.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            ["LanguageCode"] = languageCode,
            ["Currency"] = store.CurrencyCode,
            ["PartyLabel"] = partyLabel,
            ["PartyName"] = partyName,
            ["PartyDetail"] = partyDetail,
            ["HeaderText"] = headerText,
            ["FooterText"] = footerText,
            ["Subtotal"] = FormatMoney(subtotal),
            ["Discount"] = FormatMoney(discount),
            ["Tax"] = FormatMoney(tax),
            ["GrandTotal"] = FormatMoney(grandTotal),
            ["PaidTotal"] = FormatMoney(paid),
            ["Credit"] = FormatMoney(credit),
            ["Notes"] = notes ?? string.Empty,
            ["Items"] = BuildItemsHtml(items),
            ["Payments"] = BuildPaymentsHtml(payments)
        };
        var bodyTemplate = ResolveTemplateBody(template);
        var rendered = PlaceholderPattern.Replace(bodyTemplate, match =>
            tokens.TryGetValue(match.Groups[1].Value, out var value) ? WebUtility.HtmlEncode(value) : string.Empty);
        return new RenderedDocument(documentId, documentNumber, rendered);
    }

    private static async Task<List<PrintLine>> PaymentLinesAsync(
        KiryanaDbContext db,
        IQueryable<Payment> query,
        CancellationToken cancellationToken)
    {
        var payments = await query.OrderBy(item => item.PaidAtUtc).ToListAsync(cancellationToken);
        if (payments.Count == 0)
        {
            return [];
        }

        var methodIds = payments.Select(item => item.PaymentMethodId).Distinct().ToList();
        var methods = await db.PaymentMethods
            .Where(item => methodIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
        return payments
            .Select(item => new PrintLine(
                methods.GetValueOrDefault(item.PaymentMethodId, "Payment"),
                item.ReferenceNumber ?? string.Empty,
                1000,
                item.AmountPaisa,
                item.AmountPaisa))
            .ToList();
    }

    private static string ResolveTemplateBody(ReceiptTemplate? template)
    {
        if (template is null || string.IsNullOrWhiteSpace(template.TemplateBody) || template.TemplateBody.Trim() == "{}")
        {
            return DefaultTemplateBody;
        }

        var body = template.TemplateBody.Trim();
        if (!body.StartsWith('{'))
        {
            return body;
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.TryGetProperty("body", out var bodyElement)
                && bodyElement.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(bodyElement.GetString()))
            {
                return bodyElement.GetString()!;
            }
        }
        catch (JsonException)
        {
            // SaveTemplateAsync prevents invalid JSON; fall back safely if legacy data is malformed.
        }

        return DefaultTemplateBody;
    }

    private static string BuildItemsHtml(IReadOnlyList<PrintLine> items)
    {
        if (items.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        foreach (var item in items)
        {
            builder.Append("<tr><td>")
                .Append(WebUtility.HtmlEncode(item.Name))
                .Append("</td><td>")
                .Append(WebUtility.HtmlEncode(FormatQuantity(item.QuantityMilli, item.UnitName)))
                .Append("</td><td>")
                .Append(WebUtility.HtmlEncode(FormatMoney(item.UnitPricePaisa)))
                .Append("</td><td>")
                .Append(WebUtility.HtmlEncode(FormatMoney(item.TotalPaisa)))
                .Append("</td></tr>");
        }

        return builder.ToString();
    }

    private static string BuildPaymentsHtml(IReadOnlyList<PrintLine> payments)
    {
        if (payments.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        foreach (var payment in payments)
        {
            builder.Append("<tr><td>")
                .Append(WebUtility.HtmlEncode(payment.Name))
                .Append("</td><td>")
                .Append(WebUtility.HtmlEncode(payment.UnitName))
                .Append("</td><td>")
                .Append(WebUtility.HtmlEncode(FormatMoney(payment.TotalPaisa)))
                .Append("</td></tr>");
        }

        return builder.ToString();
    }

    private static string FormatQuantity(long quantityMilli, string unitName)
    {
        var quantity = quantityMilli / 1000m;
        return string.IsNullOrWhiteSpace(unitName)
            ? quantity.ToString("0.###", CultureInfo.InvariantCulture)
            : $"{quantity.ToString("0.###", CultureInfo.InvariantCulture)} {unitName}";
    }

    private static string FormatMoney(long paisa) =>
        (paisa / 100m).ToString("0.00", CultureInfo.InvariantCulture);

    private static bool LooksLikeJson(string value)
    {
        try
        {
            using var _ = JsonDocument.Parse(value);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static ReceiptDocumentType ParseDocumentType(string value)
    {
        if (!Enum.TryParse<ReceiptDocumentType>(value, ignoreCase: true, out var parsed))
        {
            throw AppException.Validation("print_document_type_invalid", "Document type must be SaleReceipt, SaleReturnReceipt, PurchaseReceipt or PaymentReceipt.");
        }

        return parsed;
    }

    private static PrintJobStatus ParseJobStatus(string value)
    {
        if (!Enum.TryParse<PrintJobStatus>(value, ignoreCase: true, out var parsed))
        {
            throw AppException.Validation("print_job_status_invalid", "Print job status must be Pending, Printing, Printed, Failed or Cancelled.");
        }

        return parsed;
    }

    private static ReceiptTemplateDto ToDto(ReceiptTemplate item) => new(
        item.Id,
        item.Code,
        item.Name,
        item.DocumentType.ToString(),
        item.LanguageCode,
        item.PaperWidthMm,
        item.TemplateBody,
        item.HeaderText,
        item.FooterText,
        item.IsDefault,
        item.IsActive);

    private static PrintJobDto ToDto(PrintJob item) => new(
        item.Id,
        item.ReceiptTemplateId,
        item.DeviceRegistrationId,
        item.DocumentType.ToString(),
        item.DocumentId,
        item.DocumentNumberSnapshot,
        item.LanguageCode,
        item.PrinterName,
        item.Copies,
        item.Payload,
        item.Status.ToString(),
        item.AttemptCount,
        item.LastError,
        item.CreatedAtUtc,
        item.PrintedAtUtc);

    private sealed record PrintLine(
        string Name,
        string UnitName,
        long QuantityMilli,
        long UnitPricePaisa,
        long TotalPaisa);

    private sealed record RenderedDocument(Guid DocumentId, string DocumentNumber, string Html);

    private const string DefaultTemplateBody = """
        <!doctype html>
        <html lang="{{LanguageCode}}">
        <head><meta charset="utf-8"><title>{{DocumentType}} {{DocumentNumber}}</title>
        <style>body{font-family:monospace;width:76mm;margin:0 auto;font-size:12px}table{width:100%;border-collapse:collapse}td,th{padding:2px;text-align:left}.right{text-align:right}hr{border:0;border-top:1px dashed #000}</style></head>
        <body>
        <header><h2>{{StoreName}}</h2><div>{{StoreAddress}}</div><div>{{StorePhone}}</div><div>{{HeaderText}}</div></header>
        <hr>
        <div><strong>{{DocumentType}}</strong> {{DocumentNumber}}</div>
        <div>{{DocumentDate}}</div>
        <div>{{PartyLabel}}: {{PartyName}} {{PartyDetail}}</div>
        <hr>
        <table><thead><tr><th>Item</th><th>Qty</th><th>Rate</th><th class="right">Total</th></tr></thead><tbody>{{Items}}</tbody></table>
        <hr>
        <table>
        <tr><td>Subtotal</td><td class="right">{{Subtotal}}</td></tr>
        <tr><td>Discount</td><td class="right">{{Discount}}</td></tr>
        <tr><td>Tax</td><td class="right">{{Tax}}</td></tr>
        <tr><th>Total {{Currency}}</th><th class="right">{{GrandTotal}}</th></tr>
        <tr><td>Paid/Refunded</td><td class="right">{{PaidTotal}}</td></tr>
        <tr><td>Credit</td><td class="right">{{Credit}}</td></tr>
        </table>
        <hr>
        <table><tbody>{{Payments}}</tbody></table>
        <div>{{Notes}}</div>
        <footer><hr><div>{{FooterText}}</div></footer>
        </body></html>
        """;
}
