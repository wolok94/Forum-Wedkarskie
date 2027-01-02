using System.Text.Json;
using System.Text.Json.Serialization;

namespace backend.Services;

// Wszystkie daty w bazie są w UTC, ale SQLite nie zapisuje strefy, więc po odczycie mają Kind = Unspecified
// i trafiały do JSON-a bez "Z". Przeglądarka brała je wtedy za czas lokalny i pokazywała złą godzinę.
public class UtcDateTimeConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        ToUtc(reader.GetDateTime());

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options) =>
        writer.WriteStringValue(ToUtc(value));

    private static DateTime ToUtc(DateTime value) => value.Kind == DateTimeKind.Unspecified
        ? DateTime.SpecifyKind(value, DateTimeKind.Utc)
        : value.ToUniversalTime();
}
