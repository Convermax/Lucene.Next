using J2N.IO;

namespace J2N;
public class WritableByteChannel
{
    private readonly Stream stream;

    public WritableByteChannel(Stream stream)
    {
        this.stream = stream ?? throw new ArgumentNullException(nameof(stream));
    }

    public void Write(Special.ByteBuffer src)
    {
        int count = src.Remaining;
        if (count == 0)
            return;
        stream.Write(src.Array, src.ArrayOffset + src.Position, count);
        src.Position += count;
    }
}