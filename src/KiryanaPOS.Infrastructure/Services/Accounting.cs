using KiryanaPOS.Domain.Common;

namespace KiryanaPOS.Infrastructure.Services;

/// <summary>Stable system-account codes used by posting workflows.</summary>
internal static class AccountCodes
{
    public const string CashInDrawer = "1000";
    public const string CardClearing = "1010";
    public const string BankClearing = "1020";
    public const string WalletClearing = "1030";
    public const string OtherClearing = "1090";
    public const string AccountsReceivable = "1100";
    public const string Inventory = "1200";
    public const string InventoryInTransit = "1210";
    public const string AccountsPayable = "2000";
    public const string TaxPayable = "2100";
    public const string OwnerEquity = "3000";
    public const string OpeningBalanceEquity = "3100";
    public const string SalesRevenue = "4000";
    public const string SalesReturns = "4100";
    public const string InventoryAdjustmentGain = "4200";
    public const string PurchasePriceVariance = "4300";
    public const string CostOfGoodsSold = "5000";
    public const string InventoryWriteOff = "5100";
    public const string CashOverShort = "5200";
    public const string RentExpense = "6000";
    public const string UtilitiesExpense = "6100";
    public const string SalariesExpense = "6200";
    public const string TransportExpense = "6300";
    public const string OtherExpense = "6400";
}

internal static class DocumentNumbering
{
    public static (string Prefix, SequenceResetPolicy ResetPolicy) For(DocumentType documentType) => documentType switch
    {
        DocumentType.Sale => ("INV-", SequenceResetPolicy.Yearly),
        DocumentType.SaleReturn => ("SR-", SequenceResetPolicy.Yearly),
        DocumentType.Purchase => ("PUR-", SequenceResetPolicy.Yearly),
        DocumentType.PurchaseReturn => ("PR-", SequenceResetPolicy.Yearly),
        DocumentType.StockAdjustment => ("ADJ-", SequenceResetPolicy.Yearly),
        DocumentType.StockCount => ("SC-", SequenceResetPolicy.Yearly),
        DocumentType.StockTransfer => ("TR-", SequenceResetPolicy.Yearly),
        DocumentType.Payment => ("PAY-", SequenceResetPolicy.Yearly),
        DocumentType.Expense => ("EXP-", SequenceResetPolicy.Yearly),
        DocumentType.JournalEntry => ("JV-", SequenceResetPolicy.Yearly),
        DocumentType.CashSession => ("CS-", SequenceResetPolicy.Yearly),
        _ => ("DOC-", SequenceResetPolicy.Yearly)
    };
}

internal static class BusinessTime
{
    private static readonly TimeSpan PakistanFallbackOffset = TimeSpan.FromHours(5);

    public static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
    {
        if (!string.IsNullOrWhiteSpace(timeZoneId))
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            }
            catch (TimeZoneNotFoundException)
            {
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        return TimeZoneInfo.CreateCustomTimeZone("KiryanaPOS-Fallback", PakistanFallbackOffset, "Pakistan Time", "Pakistan Time");
    }

    public static DateOnly ToBusinessDate(DateTimeOffset utc, string? timeZoneId)
    {
        var zone = ResolveTimeZone(timeZoneId);
        var local = TimeZoneInfo.ConvertTime(utc, zone);
        return DateOnly.FromDateTime(local.DateTime);
    }

    public static DateTimeOffset StartOfDayUtc(DateOnly date, string? timeZoneId)
    {
        var zone = ResolveTimeZone(timeZoneId);
        var localNoon = date.ToDateTime(new TimeOnly(12, 0));
        var offset = zone.GetUtcOffset(localNoon);
        return new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), offset).ToUniversalTime();
    }

    public static DateTimeOffset EndOfDayExclusiveUtc(DateOnly date, string? timeZoneId)
    {
        return StartOfDayUtc(date.AddDays(1), timeZoneId);
    }
}
