using System.Text.Json;
using System.Text.Json.Serialization;

namespace PaymentService.Domain.ValueObjects;

[JsonConverter(typeof(MoneyJsonConverter))]
public readonly record struct Money(long Value)
{
    public static Money Zero => new(0);

    // Implicit conversions
    public static implicit operator Money(long value)
        => new(value);

    public static implicit operator long(Money money)
        => money.Value;

    // Arithmetic operators
    public static Money operator +(Money left, Money right)
        => new(checked(left.Value + right.Value));

    public static Money operator -(Money left, Money right)
        => new(checked(left.Value - right.Value));

    public static Money operator *(Money money, long multiplier)
        => new(checked(money.Value * multiplier));

    // Comparison operators
    public static bool operator >(Money left, Money right)
        => left.Value > right.Value;

    public static bool operator <(Money left, Money right)
        => left.Value < right.Value;

    public static bool operator >=(Money left, Money right)
        => left.Value >= right.Value;

    public static bool operator <=(Money left, Money right)
        => left.Value <= right.Value;
}

public sealed class MoneyJsonConverter : JsonConverter<Money>
{
    public override Money Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number &&
            reader.TryGetInt64(out var value))
        {
            return new Money(value);
        }

        throw new JsonException("Amount must be a valid integer.");
    }

    public override void Write(
        Utf8JsonWriter writer,
        Money value,
        JsonSerializerOptions options)
    {
        writer.WriteNumberValue(value.Value);
    }
}
