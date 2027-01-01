using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.System;
using KiryanaPOS.Desktop.Localization;
using KiryanaPOS.Desktop.ViewModels;

namespace KiryanaPOS.UnitTests;

public sealed class DesktopPresentationTests
{
    [Fact]
    public void Localized_product_display_uses_active_translation_with_fallback_and_search_matches_translation()
    {
        var product = BuildProduct(
            "Tea Pack",
            [
                new ProductTranslationDto("ur", "چائے پیک", Keywords: "چائے"),
                new ProductTranslationDto("sd", "چانه پيڪ", IsActive: false)
            ]);

        Assert.Equal("چائے پیک", DisplayText.ProductName(product, "ur"));
        Assert.Equal("Tea Pack", DisplayText.ProductName(product, "sd"));
        Assert.Equal("Tea Pack", DisplayText.ProductName(product, "en"));
        Assert.True(DisplayText.ProductMatches(product, "چائے"));
        Assert.True(DisplayText.ProductMatches(product, "Tea"));
        Assert.True(DisplayText.ProductMatches(product, "LOCAL-SKU"));
        Assert.False(DisplayText.ProductMatches(product, "coffee"));
    }

    [Fact]
    public void Cart_line_price_override_changes_effective_price_resets_on_unit_change_and_flags_invalid_input()
    {
        var product = BuildProduct("Tea Pack", []);
        var piece = new ProductUnitAdminDto(Guid.NewGuid(), Guid.NewGuid(), "Piece", "pc", 1, 1, true, true, 10_000, null, null);
        var dozen = new ProductUnitAdminDto(Guid.NewGuid(), Guid.NewGuid(), "Dozen", "dz", 12, 1, false, false, 120_000, null, null);
        var changes = 0;
        var line = new CartLineViewModel(product, [piece, dozen], piece, false, () => changes++, _ => { });

        Assert.Equal(10_000, line.UnitPricePaisa);
        Assert.False(line.HasUnitPriceOverride);

        line.UnitPriceOverrideText = "90.50";
        Assert.Equal(9_050, line.UnitPricePaisa);
        Assert.True(line.HasUnitPriceOverride);
        Assert.False(line.PriceOverrideInvalid);

        line.SelectedUnit = dozen;
        Assert.Equal(string.Empty, line.UnitPriceOverrideText);
        Assert.Equal(120_000, line.UnitPricePaisa);
        Assert.False(line.HasUnitPriceOverride);

        line.UnitPriceOverrideText = "not-a-price";
        Assert.True(line.PriceOverrideInvalid);

        line.UnitPriceOverrideText = "1200.00";
        Assert.False(line.PriceOverrideInvalid);
        Assert.False(line.HasUnitPriceOverride);
        Assert.True(changes > 0);
    }

    [Fact]
    public void Localization_overrides_apply_per_language_fall_back_and_ignore_inactive_rows()
    {
        var service = new LocalizationService();
        service.SetOverrides(
        [
            new LocalizedResourceDto(Guid.NewGuid(), "en", "Common", "Pos.Title", "Checkout", "custom", true),
            new LocalizedResourceDto(Guid.NewGuid(), "en", "Common", "Custom.OnlyEnglish", "Only English", null, false)
        ]);
        Assert.Equal("Checkout", service.Get("en", "Pos.Title"));
        Assert.NotEqual("Checkout", service.Get("ur", "Pos.Title"));
        Assert.Throws<KeyNotFoundException>(() => service.Get("ur", "Custom.OnlyEnglish"));

        service.SetOverrides(
        [
            new LocalizedResourceDto(Guid.NewGuid(), "en", "Common", "Custom.OnlyEnglish", "English fallback", null, true)
        ]);
        Assert.Equal("English fallback", service.Get("ur", "Custom.OnlyEnglish"));
    }

    private static ProductDto BuildProduct(string name, IReadOnlyList<ProductTranslationDto> translations) =>
        new(
            Guid.NewGuid(),
            "LOCAL-SKU",
            name,
            null,
            null,
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Piece",
            "pc",
            10_000,
            8_000,
            5_000,
            40_000,
            0,
            false,
            0,
            true,
            true,
            Translations: translations);
}
