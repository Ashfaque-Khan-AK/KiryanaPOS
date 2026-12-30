using System.Text.Json;
using System.Text.RegularExpressions;
using KiryanaPOS.Application.Common;
using KiryanaPOS.Application.Purchasing;
using KiryanaPOS.Application.Sales;

namespace KiryanaPOS.UnitTests;

public sealed class LocalizationAndCalculatorTests
{
    [Fact]
    public void Sale_calculator_allocates_invoice_discount_and_tax_exactly()
    {
        var result = SaleCalculator.Calculate(
            [
                new SaleCalculationLine(1_500, 12_000, 500, 1_700),
                new SaleCalculationLine(333, 100, 0, 0),
                new SaleCalculationLine(1_000, 9_999, 100, 500)
            ],
            1_000);

        Assert.Equal(result.InvoiceDiscountPaisa, result.Lines.Sum(line => line.InvoiceDiscountSharePaisa));
        Assert.Equal(result.GrandTotalPaisa, result.Lines.Sum(line => line.LineTotalPaisa) - result.InvoiceDiscountPaisa);
        Assert.Equal(result.NetRevenuePaisa, result.Lines.Sum(line => line.NetRevenuePaisa));
    }

    [Fact]
    public void Purchase_calculator_allocates_invoice_discount_and_capitalizes_tax()
    {
        var result = PurchaseCalculator.Calculate(
            [
                new PurchaseCalculationLine(1_500, 10_000, 300, 1_700),
                new PurchaseCalculationLine(2_000, 4_500, 0, 0)
            ],
            700);

        Assert.Equal(result.InvoiceDiscountPaisa, result.Lines.Sum(line => line.InvoiceDiscountSharePaisa));
        Assert.Equal(result.GrandTotalPaisa, result.Lines.Sum(line => line.CarryingCostPaisa));
        Assert.Equal(result.TaxTotalPaisa, result.Lines.Sum(line => line.TaxPaisa));
    }

    [Fact]
    public void Sale_and_purchase_calculators_reject_overflow_as_validation_error()
    {
        var saleError = Assert.Throws<AppException>(() => SaleCalculator.Calculate(
            [new SaleCalculationLine(long.MaxValue, long.MaxValue, 0, 0)],
            0));
        Assert.Equal("amount_invalid", saleError.Code);

        var purchaseError = Assert.Throws<AppException>(() => PurchaseCalculator.Calculate(
            [new PurchaseCalculationLine(long.MaxValue, long.MaxValue, 0, 0)],
            0));
        Assert.Equal("amount_invalid", purchaseError.Code);
    }

    [Fact]
    public void Localization_catalogs_have_identical_keys_and_placeholders()
    {
        var root = FindRepositoryRoot();
        var localizationPath = Path.Combine(root, "src", "KiryanaPOS.Desktop", "Localization");
        var catalogs = new[]
        {
            "en.json",
            "ur.json",
            "sd.json"
        }.ToDictionary(
            file => file,
            file => ReadCatalog(Path.Combine(localizationPath, file)));

        var english = catalogs["en.json"];
        var placeholderPattern = new Regex(@"\{[0-9]+\}", RegexOptions.Compiled);
        foreach (var (language, catalog) in catalogs)
        {
            Assert.Equal(english.Keys.OrderBy(key => key), catalog.Keys.OrderBy(key => key));
            foreach (var (key, value) in catalog)
            {
                Assert.False(string.IsNullOrWhiteSpace(value), $"{language}:{key} is empty.");
                var expectedPlaceholders = placeholderPattern.Matches(english[key]).Select(match => match.Value).OrderBy(value => value);
                var actualPlaceholders = placeholderPattern.Matches(value).Select(match => match.Value).OrderBy(value => value);
                Assert.Equal(expectedPlaceholders, actualPlaceholders);
            }
        }

        var prefixes = english.Keys
            .Select(key => key.Split('.')[0])
            .Where(prefix => prefix.Length > 0)
            .ToHashSet(StringComparer.Ordinal);
        var stringLiteral = new Regex("\"([^\"\\r\\n]+)\"", RegexOptions.Compiled);
        var xamlKey = new Regex("(?<!x:)Key=\"(?!\\{)([^\"]+)\"", RegexOptions.Compiled);
        var hardcodedEnglishPlaceholder = new Regex("PlaceholderText\\s*=\\s*\"[^\"]*[A-Za-z][^\"]*\"", RegexOptions.Compiled);
        var desktopRoot = Path.Combine(root, "src", "KiryanaPOS.Desktop");
        var referenced = new SortedSet<string>(StringComparer.Ordinal);
        var hardcodedPlaceholderFiles = new List<string>();

        foreach (var file in Directory.EnumerateFiles(desktopRoot, "*.*", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var extension = Path.GetExtension(file);
            if (extension.Equals(".axaml", StringComparison.OrdinalIgnoreCase))
            {
                var xaml = File.ReadAllText(file);
                foreach (Match match in xamlKey.Matches(xaml))
                {
                    referenced.Add(match.Groups[1].Value);
                }

                if (hardcodedEnglishPlaceholder.IsMatch(xaml))
                {
                    hardcodedPlaceholderFiles.Add(Path.GetFileName(file));
                }
            }
            else if (extension.Equals(".cs", StringComparison.OrdinalIgnoreCase))
            {
                foreach (Match match in stringLiteral.Matches(File.ReadAllText(file)))
                {
                    var value = match.Groups[1].Value;
                    var dotIndex = value.IndexOf('.');
                    if (dotIndex <= 0 || dotIndex == value.Length - 1)
                    {
                        continue;
                    }

                    if (prefixes.Contains(value[..dotIndex]))
                    {
                        referenced.Add(value);
                    }
                }
            }
        }

        Assert.Contains("Error.Generic", referenced);
        Assert.Contains("Pos.Title", referenced);
        var missing = referenced.Where(key => !english.ContainsKey(key)).ToList();
        Assert.True(missing.Count == 0, $"Missing localization keys: {string.Join(", ", missing)}");
        Assert.True(hardcodedPlaceholderFiles.Count == 0,
            $"Hardcoded English placeholders in: {string.Join(", ", hardcodedPlaceholderFiles)}");
    }

    private static Dictionary<string, string> ReadCatalog(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement
            .EnumerateObject()
            .ToDictionary(property => property.Name, property => property.Value.GetString() ?? string.Empty);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "KiryanaPOS.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate KiryanaPOS.sln from the test output directory.");
    }
}
