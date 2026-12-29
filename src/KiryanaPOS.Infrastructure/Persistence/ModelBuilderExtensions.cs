using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KiryanaPOS.Infrastructure.Persistence;

internal static class ModelBuilderExtensions
{
    public static void HasFk<TDependent>(
        this EntityTypeBuilder<TDependent> builder,
        Type principalType,
        Expression<Func<TDependent, object?>> foreignKey,
        DeleteBehavior deleteBehavior = DeleteBehavior.Restrict)
        where TDependent : class
    {
        var body = foreignKey.Body;
        if (body is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } unary)
        {
            body = unary.Operand;
        }

        if (body is not MemberExpression member)
        {
            throw new ArgumentException("Foreign key selector must be a direct property access.", nameof(foreignKey));
        }

        // Non-generic EF builder API: the dependent CLR type is already known from builder.
        ((EntityTypeBuilder)builder)
            .HasOne(principalType, null!)
            .WithMany()
            .HasForeignKey(member.Member.Name)
            .OnDelete(deleteBehavior);
    }

    public static PropertyBuilder<string> Text<T>(
        this EntityTypeBuilder<T> builder,
        Expression<Func<T, string>> property,
        int maxLength)
        where T : class
    {
        return builder.Property(property).HasMaxLength(maxLength).IsRequired();
    }

    public static PropertyBuilder<string?> OptionalText<T>(
        this EntityTypeBuilder<T> builder,
        Expression<Func<T, string?>> property,
        int maxLength)
        where T : class
    {
        return builder.Property(property).HasMaxLength(maxLength).IsRequired(false);
    }

    public static PropertyBuilder<TEnum> Enum<T, TEnum>(
        this EntityTypeBuilder<T> builder,
        Expression<Func<T, TEnum>> property,
        int maxLength = 32)
        where T : class
        where TEnum : struct, Enum
    {
        return builder.Property(property).HasConversion<string>().HasMaxLength(maxLength).IsRequired();
    }

    public static PropertyBuilder<TEnum?> NullableEnum<T, TEnum>(
        this EntityTypeBuilder<T> builder,
        Expression<Func<T, TEnum?>> property,
        int maxLength = 32)
        where T : class
        where TEnum : struct, Enum
    {
        return builder.Property(property).HasConversion<string>().HasMaxLength(maxLength).IsRequired(false);
    }
}
