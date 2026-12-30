using System.Globalization;
using System.Text;

namespace KiryanaPOS.Desktop.Services;

/// <summary>
/// Presentation-only parsing and formatting. All money values remain integer paisa and all
/// quantities remain scaled integers; parsing is done with integer arithmetic, never floating point.
/// </summary>
public static class Formatters
{
    public static string Money(long paisa)
    {
        var negative = paisa < 0;
        var absolute = negative ? -(Int128)paisa : paisa;
        var rupees = absolute / 100;
        var fraction = (int)(absolute % 100);
        var text = $"{rupees.ToString("N0", CultureInfo.InvariantCulture)}.{fraction:00}";
        return negative ? $"-Rs {text}" : $"Rs {text}";
    }

    public static string Quantity(long milli)
    {
        var negative = milli < 0;
        var absolute = negative ? -(Int128)milli : milli;
        var whole = absolute / 1000;
        var fraction = (long)(absolute % 1000);
        var text = fraction == 0
            ? whole.ToString(CultureInfo.InvariantCulture)
            : $"{whole.ToString(CultureInfo.InvariantCulture)}.{fraction.ToString("000", CultureInfo.InvariantCulture).TrimEnd('0')}";
        return negative ? "-" + text : text;
    }

    public static string QuantityWithUnit(long milli, string? unitName) =>
        string.IsNullOrWhiteSpace(unitName) ? Quantity(milli) : $"{Quantity(milli)} {unitName}";

    public static string Rate(int basisPoints)
    {
        var whole = basisPoints / 100;
        var fraction = basisPoints % 100;
        return fraction == 0 ? $"{whole}%" : $"{whole}.{fraction:00}%".TrimEnd('0');
    }

    public static string DateTime(DateTimeOffset value) =>
        value.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    public static string Date(DateTimeOffset value) =>
        value.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static bool TryParseMoney(string? text, out long paisa) =>
        TryParseScaled(text, 2, "Rs", out paisa);

    public static bool TryParseQuantity(string? text, out long milli) =>
        TryParseScaled(text, 3, null, out milli);

    public static bool TryParseRate(string? text, out int basisPoints)
    {
        if (!TryParseScaled(text, 2, null, out var hundredths) || hundredths > 10_000)
        {
            basisPoints = 0;
            return false;
        }

        basisPoints = (int)hundredths;
        return true;
    }

    public static string InputMoney(long paisa) =>
        (paisa / 100).ToString(CultureInfo.InvariantCulture) + "." + (paisa % 100).ToString("00", CultureInfo.InvariantCulture);

    public static string InputQuantity(long milli)
    {
        var whole = milli / 1000;
        var fraction = milli % 1000;
        return fraction == 0
            ? whole.ToString(CultureInfo.InvariantCulture)
            : whole.ToString(CultureInfo.InvariantCulture) + "." + fraction.ToString("000", CultureInfo.InvariantCulture).TrimEnd('0');
    }

    public static string InputRate(int basisPoints)
    {
        var whole = basisPoints / 100;
        var fraction = basisPoints % 100;
        return fraction == 0
            ? whole.ToString(CultureInfo.InvariantCulture)
            : whole.ToString(CultureInfo.InvariantCulture) + "." + fraction.ToString("00", CultureInfo.InvariantCulture).TrimEnd('0');
    }

    private static bool TryParseScaled(string? text, int scale, string? optionalPrefix, out long value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var cleaned = text.Trim().Replace(",", string.Empty, StringComparison.Ordinal);
        if (optionalPrefix is not null && cleaned.StartsWith(optionalPrefix, StringComparison.OrdinalIgnoreCase))
        {
            cleaned = cleaned[optionalPrefix.Length..].Trim();
        }

        if (cleaned.Length == 0)
        {
            return false;
        }

        var parts = cleaned.Split('.', StringSplitOptions.None);
        if (parts.Length > 2)
        {
            return false;
        }

        var wholeText = parts[0];
        if (wholeText.Length == 0)
        {
            wholeText = "0";
        }

        if (!IsDigits(wholeText))
        {
            return false;
        }

        var fractionText = parts.Length == 2 ? parts[1] : string.Empty;
        if (fractionText.Length > scale || !IsDigits(fractionText))
        {
            return false;
        }

        var factor = 1L;
        for (var index = 0; index < scale; index++)
        {
            factor *= 10;
        }

        if (!long.TryParse(wholeText, NumberStyles.None, CultureInfo.InvariantCulture, out var whole))
        {
            return false;
        }

        var fraction = fractionText.Length == 0
            ? 0
            : long.Parse(fractionText.PadRight(scale, '0'), CultureInfo.InvariantCulture);
        var scaled = (Int128)whole * factor + fraction;
        if (scaled > long.MaxValue)
        {
            return false;
        }

        value = (long)scaled;
        return true;
    }

    private static bool IsDigits(string text)
    {
        if (text.Length == 0)
        {
            return true;
        }

        foreach (var character in text)
        {
            if (character is < '0' or > '9')
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Rounds a quantity times a per-base-unit price to paisa (half away from zero).</summary>
    public static long QuantityTimesPrice(long quantityMilli, long unitPricePaisa)
    {
        var product = (Int128)quantityMilli * unitPricePaisa;
        var rounded = (product + 500) / 1000;
        return rounded > long.MaxValue ? long.MaxValue : (long)rounded;
    }

    public static string BuildReceiptText(
        string storeName,
        string documentNumber,
        string date,
        string customer,
        IEnumerable<string> lines,
        string subtotalLabel,
        string subtotal,
        string discountLabel,
        string discount,
        string taxLabel,
        string tax,
        string totalLabel,
        string total,
        string paidLabel,
        string paid,
        string changeLabel,
        string change,
        string creditLabel,
        string credit)
    {
        var builder = new StringBuilder();
        builder.AppendLine(storeName);
        builder.AppendLine($"{documentNumber}  {date}");
        builder.AppendLine(customer);
        builder.AppendLine(new string('-', 32));
        foreach (var line in lines)
        {
            builder.AppendLine(line);
        }

        builder.AppendLine(new string('-', 32));
        builder.AppendLine($"{subtotalLabel}: {subtotal}");
        builder.AppendLine($"{discountLabel}: {discount}");
        builder.AppendLine($"{taxLabel}: {tax}");
        builder.AppendLine($"{totalLabel}: {total}");
        builder.AppendLine($"{paidLabel}: {paid}");
        builder.AppendLine($"{changeLabel}: {change}");
        builder.AppendLine($"{creditLabel}: {credit}");
        return builder.ToString();
    }
}
