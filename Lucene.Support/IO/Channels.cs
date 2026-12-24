namespace Lucene.Support;

public class Channels
{
    public static T NewChannel<T>(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (typeof(T) == typeof(ReadableByteChannel))
            return (T)(object)new ReadableByteChannel(stream);
        if (typeof(T) == typeof(WritableByteChannel))
            return (T)(object)new WritableByteChannel(stream);
        throw new NotSupportedException($"Unsupported channel type: {typeof(T)}");
    }

    public static Stream NewInputStream(SeekableByteChannel channel)
    {
        ArgumentNullException.ThrowIfNull(channel);
        return new SeekableChannelInputStream(channel);
    }

    private sealed class SeekableChannelInputStream(SeekableByteChannel channel) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (count == 0)
                return 0;
            int n = channel.Read(ByteBuffer.Wrap(buffer, offset, count));
            return n < 0 ? 0 : n;
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                channel.Dispose();
            base.Dispose(disposing);
        }
    }
}
