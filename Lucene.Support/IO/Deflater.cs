using System.Buffers;
using System.IO.Compression;

namespace Lucene.Support;

/// <summary>
/// Java's Deflater with nowrap, on the encoder of .NET: Lucene writes raw deflate, without a header and a checksum
/// </summary>
public sealed class Deflater
{
    internal const int Window = 1 << 15; // as far back as deflate can look

    private readonly DeflateEncoder encoder;
    private byte[] input = [];
    private int position, end;
    private bool finish, finished;

    /// <param name="level">1 to 9, or 0 to store only</param>
    /// <param name="nowrap">always true</param>
    public Deflater(int level, bool nowrap)
    {
        if (!nowrap)
            throw new NotSupportedException("only raw deflate");
        encoder = new DeflateEncoder(level);
    }

    public void Reset()
    {
        encoder.Reset();
        SetInput([], 0, 0);
        finish = finished = false;
    }

    /// <summary>
    /// .NET takes no dictionary for deflate. In a raw stream one is nothing but text that went before, so it is compressed first, up to the end
    /// of a byte, and what comes out is dropped
    /// </summary>
    public void SetDictionary(byte[] dictionary, int offset, int length)
    {
        ReadOnlySpan<byte> text = dictionary.AsSpan(offset, length);
        if (text.IsEmpty)
            return;
        Span<byte> dropped = stackalloc byte[1024];
        OperationStatus status;
        do
        {
            status = encoder.Compress(text, dropped, out int read, out _, isFinalBlock: false);
            text = text[read..];
        } while (status == OperationStatus.DestinationTooSmall);
        while (encoder.Flush(dropped, out _) == OperationStatus.DestinationTooSmall)
        {
        }
    }

    public void SetInput(byte[] input, int offset, int length)
    {
        this.input = input;
        position = offset;
        end = offset + length;
    }

    public bool NeedsInput() => position == end;

    /// <summary>
    /// What is there of the input is all of it
    /// </summary>
    public void Finish() => finish = true;

    public bool Finished() => finished;

    public int Deflate(byte[] output, int offset, int length)
    {
        OperationStatus status = encoder.Compress(input.AsSpan(position, end - position), output.AsSpan(offset, length), out int read, out int written, finish);
        position += read;
        finished = finish && status == OperationStatus.Done;
        return written;
    }

    public void End() => encoder.Dispose();
}
