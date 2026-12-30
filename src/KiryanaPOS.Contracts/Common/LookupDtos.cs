namespace KiryanaPOS.Contracts.Common;

public sealed record UnitDto(Guid Id, string Code, string Name, string Symbol, string Dimension = "Other");

public sealed record CategoryDto(Guid Id, string Code, string Name);

public sealed record PaymentMethodDto(
    Guid Id,
    string Code,
    string Name,
    string Kind,
    bool IsCashDrawer,
    bool RequiresReference);
