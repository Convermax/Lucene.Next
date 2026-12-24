namespace Lucene.Support;

public class ReadableByteChannel
{
    private readonly Stream stream;

    public ReadableByteChannel(Stream stream)
    {
        this.stream = stream ?? throw new ArgumentNullException(nameof(stream));
    }

    public int Read(ByteBuffer dst)
    {
        if (dst.IsReadOnly)
            throw new ArgumentException("Read-only buffer");
        int requested = dst.Remaining;
        if (requested == 0)
            return 0;
        int total = 0;
        while (dst.Remaining > 0)
        {
            int n = stream.Read(dst.Array, dst.ArrayOffset + dst.Position, dst.Remaining);
            if (n <= 0)
                break;
            dst.Position += n;
            total += n;
        }
        return total == 0 ? -1 : total;
    }
}
