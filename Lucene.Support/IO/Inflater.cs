using System.Buffers;
using System.Buffers.Binary;
using System.IO.Compression;

namespace Lucene.Support;

/// <summary>
/// Java's Inflater with nowrap, on the decoder of .NET
/// </summary>
public sealed class Inflater
{
    private readonly DeflateDecoder decoder;
    private byte[] input = [];
    private int position, end;
    private bool finished;

    /// <param name="nowrap">always true</param>
    public Inflater(bool nowrap)
    {
        if (!nowrap)
            throw new NotSupportedException("only raw deflate");
        decoder = new DeflateDecoder();
    }

    public void Reset()
    {
        decoder.Reset();
        SetInput([], 0, 0);
        finished = false;
    }

    /// <summary>
    /// .NET takes no dictionary for deflate. In a raw stream one is nothing but text that went before, so the decoder reads it as a block that is
    /// not compressed, and what comes out is dropped
    /// </summary>
    public void SetDictionary(byte[] dictionary, int offset, int length)
    {
        ReadOnlySpan<byte> text = dictionary.AsSpan(offset, length);
        text = text[Math.Max(0, length - Deflater.Window)..];
        if (text.IsEmpty)
            return;
        // not the last block and not compressed: 0. Then the length, and the length again with every bit turned
        Span<byte> header = stackalloc byte[5];
        header[0] = 0;
        BinaryPrimitives.WriteUInt16LittleEndian(header[1..], (ushort)text.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(header[3..], (ushort)~text.Length);
        byte[] dropped = ArrayPool<byte>.Shared.Rent(text.Length);
        decoder.Decompress(header, dropped, out _, out _);
        decoder.Decompress(text, dropped, out _, out _);
        ArrayPool<byte>.Shared.Return(dropped);
    }

    public void SetInput(byte[] input, int offset, int length)
    {
        this.input = input;
        position = offset;
        end = offset + length;
    }

    public bool NeedsInput() => position == end;

    /// <summary>
    /// A raw stream does not say that it needs one
    /// </summary>
    public bool NeedsDictionary() => false;

    public bool Finished() => finished;

    /// <exception cref="DataFormatException">when the input is damaged</exception>
    public int Inflate(byte[] output, int offset, int length)
    {
        OperationStatus status = decoder.Decompress(input.AsSpan(position, end - position), output.AsSpan(offset, length), out int read, out int written);
        if (status == OperationStatus.InvalidData)
            throw new DataFormatException("invalid data", null);
        position += read;
        finished = status == OperationStatus.Done;
        return written;
    }

    public void End() => decoder.Dispose();
}
