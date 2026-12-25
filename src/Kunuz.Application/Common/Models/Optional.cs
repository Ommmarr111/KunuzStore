using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kunuz.Application.Common.Models;

/// <summary>
/// A PATCH field. Tells "not sent" (HasValue is false, keep the current value) apart from
/// "sent as null" (HasValue is true and Value is null, clear it).
/// </summary>
[JsonConverter(typeof(OptionalJsonConverterFactory))]
public readonly record struct Optional<T>
{
    public bool HasValue { get; }
    public T? Value { get; }

    public Optional(T? value) => (HasValue, Value) = (true, value);

    public T? Or(T? current) => HasValue ? Value : current;
}

public sealed class OptionalJsonConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type type)
        => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Optional<>);

    public override JsonConverter CreateConverter(Type type, JsonSerializerOptions options)
        => (JsonConverter)Activator.CreateInstance(
            typeof(OptionalJsonConverter<>).MakeGenericType(type.GetGenericArguments()))!;

    private sealed class OptionalJsonConverter<T> : JsonConverter<Optional<T>>
    {
        public override bool HandleNull => true;

        // Only called when the property is present. Null for a non-nullable T is a JsonException, hence a 400.
        public override Optional<T> Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => new(JsonSerializer.Deserialize<T>(ref reader, options));

        public override void Write(Utf8JsonWriter writer, Optional<T> value, JsonSerializerOptions options)
            => JsonSerializer.Serialize(writer, value.Value, options);
    }
}
