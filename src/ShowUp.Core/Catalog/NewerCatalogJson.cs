using System.Text.Json;
using System.Text.Json.Serialization;

namespace ShowUp.Core.Catalog;

/// <summary>
/// Reads JSON that a newer version of the app may have written: unknown fields are skipped, and unknown values become
/// something harmless. An unknown <see cref="VerificationLevel"/> still fails, because trust is never guessed.
/// </summary>
internal static class NewerCatalogJson
{
    public static CatalogJsonContext Context { get; } = new(new JsonSerializerOptions(CatalogJsonContext.Default.Options)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
        Converters =
        {
            new FallbackConverter<WorkoutKind>(WorkoutKind.Mixed),
            new FallbackConverter<MetricUnit>(MetricUnit.Text),
            new IntensityConverter(),
        },
    });

    private static T? ReadEnum<T>(ref Utf8JsonReader reader)
        where T : struct, Enum =>
        reader.TokenType != JsonTokenType.String ? throw new JsonException($"{typeof(T).Name} has to be a string.")
            : Enum.TryParse(reader.GetString(), ignoreCase: true, out T value) && Enum.IsDefined(value) ? value
            : null;

    private sealed class FallbackConverter<T>(T fallback) : JsonConverter<T>
        where T : struct, Enum
    {
        public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            ReadEnum<T>(ref reader) ?? fallback;

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) => throw new NotSupportedException();
    }

    private sealed class IntensityConverter : JsonConverter<ProgramIntensity?>
    {
        public override ProgramIntensity? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            reader.TokenType == JsonTokenType.Null ? null : ReadEnum<ProgramIntensity>(ref reader);

        public override void Write(Utf8JsonWriter writer, ProgramIntensity? value, JsonSerializerOptions options) => throw new NotSupportedException();
    }
}
