using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.Compression;
using Xunit;

namespace Sigurn.Serialize.Tests;

// Bytes that come from somebody else must at worst be refused: never take the process down, never make it set aside
// far more than they hold.
public class UntrustedDataTests
{
    private sealed class Node : ISerializable
    {
        public Node? Next { get; set; }

        public async ValueTask FromStreamAsync(Stream stream, SerializationContext context, CancellationToken cancellationToken) =>
            Next = await Serializer.FromStreamAsync<Node>(stream, context, cancellationToken);

        public ValueTask ToStreamAsync(Stream stream, SerializationContext context, CancellationToken cancellationToken) =>
            Serializer.ToStreamAsync(stream, Next, context, cancellationToken);
    }

    private sealed class UntypedNode : ISerializable
    {
        public UntypedNode? Next { get; set; }

        public async ValueTask FromStreamAsync(Stream stream, SerializationContext context, CancellationToken cancellationToken) =>
            Next = (UntypedNode?)await Serializer.FromStreamAsync(stream, typeof(UntypedNode), context, cancellationToken);

        public ValueTask ToStreamAsync(Stream stream, SerializationContext context, CancellationToken cancellationToken) =>
            Serializer.ToStreamAsync(stream, typeof(UntypedNode), Next, context, cancellationToken);
    }

    private struct Nothing : ISerializable
    {
        public readonly ValueTask FromStreamAsync(Stream stream, SerializationContext context, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public readonly ValueTask ToStreamAsync(Stream stream, SerializationContext context, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }

    private static readonly SerializationContext _context = SerializationContext.Default;

    private static Task<T?> ReadAsync<T>(byte[] bytes) =>
        Serializer.FromStreamAsync<T>(new MemoryStream(bytes), _context, CancellationToken.None).AsTask();

    private static async Task<byte[]> WrittenAsync<T>(T value)
    {
        using var stream = new MemoryStream();
        await Serializer.ToStreamAsync(stream, value, _context, CancellationToken.None);
        return stream.ToArray();
    }

    // One byte a level: "there is one more inside".
    private static byte[] Nested(int levels)
    {
        var bytes = new byte[levels + 1];
        bytes.AsSpan(0, levels).Fill(1);
        return bytes;
    }

    [Fact]
    public async Task DataNestedTooDeeply_IsRefused()
    {
        var sw = Stopwatch.StartNew();

        await Assert.ThrowsAsync<SerializationException>(() => ReadAsync<Node>(Nested(1_000_000)));
        await Assert.ThrowsAsync<SerializationException>(() => ReadAsync<UntypedNode>(Nested(1_000_000)));

        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(5), $"Refusing took {sw.Elapsed}.");
    }

    [Fact]
    public async Task AnObjectNestedTooDeeply_IsRefused_WhenWritten()
    {
        var loop = new Node();
        loop.Next = loop;
        await Assert.ThrowsAsync<SerializationException>(() => WrittenAsync(loop));

        var untyped = new UntypedNode();
        untyped.Next = untyped;
        await Assert.ThrowsAsync<SerializationException>(() => WrittenAsync(untyped));
    }

    [Fact]
    public async Task DataNestedAHundredLevels_IsReadAndWritten()
    {
        var node = await ReadAsync<Node>(Nested(100));
        Assert.Equal(Nested(100), await WrittenAsync(node));
    }

    [Theory]
    [InlineData(typeof(List<Nothing>))]
    [InlineData(typeof(Nothing[]))]
    public async Task ElementsThatTakeNoBytes_CannotBeClaimedWithoutLimit(Type type)
    {
        var bytes = new byte[1 + sizeof(int)];
        bytes[0] = 1;
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(1), 20_000_000);

        await Assert.ThrowsAsync<SerializationException>(() =>
            Serializer.FromStreamAsync(new MemoryStream(bytes), type, _context, CancellationToken.None).AsTask());
    }

    [Fact]
    public async Task AFewElementsThatTakeNoBytes_AreReadBack()
    {
        Assert.Equal(256, (await ReadAsync<Nothing[]>(await WrittenAsync(new Nothing[256])))!.Length);
    }

    [Fact]
    public async Task ManyElementsThatTakeBytes_AreReadBack_FromAStreamThatCannotSeek()
    {
        var values = Enumerable.Range(0, 200_000).ToList();

        var compressed = new MemoryStream();
        using (var target = new BrotliStream(compressed, CompressionMode.Compress, leaveOpen: true))
            target.Write(await WrittenAsync(values));
        compressed.Position = 0;

        using var source = new BrotliStream(compressed, CompressionMode.Decompress);
        Assert.Equal(values, await Serializer.FromStreamAsync<List<int>>(source, _context, CancellationToken.None));
    }
}
