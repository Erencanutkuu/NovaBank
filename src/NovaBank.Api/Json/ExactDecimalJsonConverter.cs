using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NovaBank.Api.Json;

// Varsayılan okuyucu, decimal'a sığmayan sayıyı sessizce yuvarlar (10.0000000000000000000000000001 -> 10).
// Para tutarında bu kabul edilemez: sayı tam olarak okunamıyorsa istek reddedilir.
// Bilimsel yazım (1e3) da reddedilir; tutar düz yazılmalıdır.
public sealed class ExactDecimalJsonConverter : JsonConverter<decimal>
{
    public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.Number)
        {
            throw new JsonException();
        }

        var text = Encoding.UTF8.GetString(reader.HasValueSequence ? reader.ValueSequence.ToArray() : reader.ValueSpan);

        if (!decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var value)
            || Digits(text) != Digits(value.ToString(CultureInfo.InvariantCulture)))
        {
            throw new JsonException();
        }

        return value;
    }

    public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options) =>
        writer.WriteNumberValue(value);

    // Yalnızca anlamlı rakamlar: "-010.500" -> ("10", "5"). Yuvarlama olduysa iki taraf farklı çıkar.
    private static (string Whole, string Fraction) Digits(string number)
    {
        var parts = number.TrimStart('-').Split('.');
        return (parts[0].TrimStart('0'), parts.Length > 1 ? parts[1].TrimEnd('0') : "");
    }
}
