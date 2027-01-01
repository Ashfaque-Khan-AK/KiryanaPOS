namespace KiryanaPOS.Contracts.Common;

public sealed record UnitDto(Guid Id, string Code, string Name, string Symbol, string Dimension = "Other");

public sealed record EntityTranslationDto(string LanguageCode, string Name, bool IsActive);

public sealed record SaveEntityTranslationRequest(string LanguageCode, string Name, bool IsActive = true);

public sealed record CategoryDto(
    Guid Id,
    string Code,
    string Name,
    IReadOnlyList<EntityTranslationDto>? Translations = null);

public sealed record PaymentMethodDto(
    Guid Id,
    string Code,
    string Name,
    string Kind,
    bool IsCashDrawer,
    bool RequiresReference,
    IReadOnlyList<EntityTranslationDto>? Translations = null);
