using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OrderFlow.Modules.Catalog.Products;

public sealed class ProductPriceJsonConverter : JsonConverter<decimal?>
{
    public override decimal? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.Number)
            throw new JsonException("Price must be a JSON number.");
        using var document = JsonDocument.ParseValue(ref reader);
        var raw = document.RootElement.GetRawText();
        var exponentIndex = raw.IndexOfAny(['e', 'E']);
        var mantissa = exponentIndex < 0 ? raw.AsSpan() : raw.AsSpan(0, exponentIndex);
        var exponent = 0;
        if (exponentIndex >= 0 && !int.TryParse(raw.AsSpan(exponentIndex + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out exponent))
            throw new JsonException("Price exponent is out of range.");
        var dotIndex = mantissa.IndexOf('.');
        var fractionalDigits = dotIndex < 0 ? 0 : mantissa.Length - dotIndex - 1;
        var trailingZeros = 0;
        for (var index = mantissa.Length - 1; index >= 0; index--)
        {
            if (mantissa[index] == '.')
                continue;
            if (mantissa[index] != '0')
                break;
            trailingZeros++;
        }
        // Validate the original numeric token before decimal conversion can round it.
        if ((long)fractionalDigits - exponent - trailingZeros > 2 || !document.RootElement.TryGetDecimal(out var price))
            throw new JsonException("Price must have at most two decimal places and fit the supported range.");
        return price;
    }

    public override void Write(Utf8JsonWriter writer, decimal? value, JsonSerializerOptions options)
    {
        if (value is { } price)
            writer.WriteNumberValue(price);
        else
            writer.WriteNullValue();
    }
}
