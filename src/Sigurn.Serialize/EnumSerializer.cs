namespace Sigurn.Serialize;

class EnumSerializer : IGeneralSerializer
{
    public async ValueTask<object> FromStreamAsync(Stream stream, Type type, SerializationContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(type);

        if (!type.IsEnum)
            throw new ArgumentException($"The enum serializer cannot serialize type '{type}'");

        var value = await Serializer.FromStreamAsync(stream, Enum.GetUnderlyingType(type), context, cancellationToken);
        
        if (value is null)
            throw new SerializationException($"Cannot deserialize null as instance of '{type}' enum.");

        // Any value of the underlying type is kept, a member the reader does not know included: adding a member to an enum (or a bit to
        // [Flags]) is an additive change, so an older reader gets the raw number and decides itself what to do with it. Enum.ToObject makes
        // no code at run time, so this holds under Native AOT.
        return Enum.ToObject(type, value);
    }

    public bool IsTypeSupported(Type type)
    {
        return type.IsEnum;
    }

    public async ValueTask ToStreamAsync(Stream stream, Type type, object value, SerializationContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(type);

        var underlyingType = Enum.GetUnderlyingType(type);
        await Serializer.ToStreamAsync(stream, underlyingType, Convert.ChangeType(value, underlyingType), context, cancellationToken);
    }
}