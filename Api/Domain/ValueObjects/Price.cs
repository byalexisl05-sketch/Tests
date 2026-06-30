using Vogen;

namespace Api.Domain.ValueObjects;

[ValueObject<decimal>(conversions: Conversions.EfCoreValueConverter)]
public partial struct Price
{
    private static Validation Validate(decimal value)
    {
        if (value < 0)
            return Validation.Invalid("El precio no puede ser negativo.");

        return Validation.Ok;
    }
}
