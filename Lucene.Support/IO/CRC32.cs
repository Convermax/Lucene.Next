using System.IO.Hashing;

namespace Lucene.Support;

/// <summary>
/// Every byte that is written to an index goes through this, and once more when a merge checks what it reads. HotSpot has it built in,
/// and .NET takes many bytes at once too: a loop with a table takes fifty times as long
/// </summary>
public sealed class CRC32 : Checksum
{
    private readonly Crc32 crc = new();

    public override long GetValue() => crc.GetCurrentHashAsUInt32();
    public override void Reset() => crc.Reset();
    public override void Update(int b) => crc.Append([(byte)b]);
    public override void Update(byte[] buffer, int offset, int length)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (offset < 0 || length < 0 || offset > buffer.Length - length)
            throw new IndexOutOfRangeException();
        crc.Append(buffer.AsSpan(offset, length));
    }
}
