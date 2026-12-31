namespace Sigurn.Serialize.Tests;

enum ByteEnum : byte
{
    Value1 = 1,
    Value2 = 178
}

enum SByteEnum : sbyte
{
    Value1 = -5,
    Value2 = -120
}

enum IntEnum : int
{
    Value1 = int.MinValue,
    Value2 = int.MaxValue
}

enum LongEnum : long
{
    Value1 = long.MinValue,
    Value2 = long.MaxValue
}

[Flags]
enum FlagsEnum : byte
{
    None = 0,
    A = 1,
    B = 2,
}

public class EnumSerializerTests
{
    [Fact]
    public async Task SerializeByteEnum()
    {
        using var stream = new MemoryStream();
        await Serializer.ToStreamAsync(stream, ByteEnum.Value2, SerializationContext.Default, CancellationToken.None);
        byte[] data = stream.ToArray();
        Assert.Equal([178], data);
    }

    [Fact]
    public async Task DeserializeByteEnum()
    {
        using var stream = new MemoryStream([178]);
        var value = await Serializer.FromStreamAsync<ByteEnum>(stream, SerializationContext.Default, CancellationToken.None);
        Assert.Equal(ByteEnum.Value2, value);
    }

    [Fact]
    public async Task SerializeSByteEnum()
    {
        using var stream = new MemoryStream();
        await Serializer.ToStreamAsync(stream, SByteEnum.Value2, SerializationContext.Default, CancellationToken.None);
        byte[] data = stream.ToArray();
        Assert.Equal([136], data);
    }

    [Fact]
    public async Task DeserializeSByteEnum()
    {
        using var stream = new MemoryStream([136]);
        var value = await Serializer.FromStreamAsync<SByteEnum>(stream, SerializationContext.Default, CancellationToken.None);
        Assert.Equal(SByteEnum.Value2, value);
    }

    [Fact]
    public async Task SerializeIntEnum()
    {
        using var stream = new MemoryStream();
        await Serializer.ToStreamAsync(stream, IntEnum.Value2, SerializationContext.Default, CancellationToken.None);
        byte[] data = stream.ToArray();
        Assert.Equal([127, 255, 255, 255], data);
    }

    [Fact]
    public async Task DeserializeIntEnum()
    {
        using var stream = new MemoryStream([127, 255, 255, 255]);
        var value = await Serializer.FromStreamAsync<IntEnum>(stream, SerializationContext.Default, CancellationToken.None);
        Assert.Equal(IntEnum.Value2, value);
    }

    [Fact]
    public async Task SerializeLongEnum()
    {
        using var stream = new MemoryStream();
        await Serializer.ToStreamAsync(stream, LongEnum.Value2, SerializationContext.Default, CancellationToken.None);
        byte[] data = stream.ToArray();
        Assert.Equal([127, 255, 255, 255, 255, 255, 255, 255], data);
    }

    [Fact]
    public async Task DeserializeLongEnum()
    {
        using var stream = new MemoryStream([127, 255, 255, 255, 255, 255, 255, 255]);
        var value = await Serializer.FromStreamAsync<LongEnum>(stream, SerializationContext.Default, CancellationToken.None);
        Assert.Equal(LongEnum.Value2, value);
    }

    // Adding a member to an enum is an additive change: a reader that does not know the new member yet
    // gets the raw number, which an enum can always hold, and decides itself what to do with it.
    [Fact]
    public async Task DeserializeUnknownLongEnum_ReturnsTheRawValue()
    {
        using var stream = new MemoryStream([127, 0, 0, 0, 0, 0, 0, 0]);
        var value = await Serializer.FromStreamAsync<LongEnum>(stream, SerializationContext.Default, CancellationToken.None);
        Assert.Equal((LongEnum)0x7F00000000000000, value);
        Assert.False(Enum.IsDefined(value));
    }

    [Fact]
    public async Task UnknownIntEnum_RoundTripsAsTheSameNumber()
    {
        var unknown = (IntEnum)4;
        Assert.Equal(unknown, await RoundTripAsync(unknown));
    }

    [Fact]
    public async Task UnknownByteEnum_RoundTripsAsTheSameNumber()
    {
        var unknown = (ByteEnum)99;
        Assert.Equal(unknown, await RoundTripAsync(unknown));
    }

    [Fact]
    public async Task UnknownSByteEnum_RoundTripsAsTheSameNumber()
    {
        var unknown = (SByteEnum)(-1);
        Assert.Equal(unknown, await RoundTripAsync(unknown));
    }

    [Fact]
    public async Task FlagsEnum_CombinationAndUnknownBits_RoundTrip()
    {
        Assert.Equal(FlagsEnum.A | FlagsEnum.B, await RoundTripAsync(FlagsEnum.A | FlagsEnum.B));
        Assert.Equal(FlagsEnum.A | (FlagsEnum)0x40, await RoundTripAsync(FlagsEnum.A | (FlagsEnum)0x40));
    }

    [Fact]
    public async Task UnknownEnumInsideNullable_RoundTrips()
    {
        IntEnum? unknown = (IntEnum)7;
        Assert.Equal(unknown, await RoundTripAsync(unknown));
    }

    private static async Task<T?> RoundTripAsync<T>(T value)
    {
        using var stream = new MemoryStream();
        await Serializer.ToStreamAsync(stream, value, SerializationContext.Default, CancellationToken.None);
        stream.Position = 0;
        return await Serializer.FromStreamAsync<T>(stream, SerializationContext.Default, CancellationToken.None);
    }
}