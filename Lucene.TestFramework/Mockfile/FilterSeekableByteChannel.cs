namespace Lucene.Tests.Mockfile;

public class FilterSeekableByteChannel : SeekableByteChannel
{
    /// <summary>
    /// The underlying {@code SeekableByteChannel} instance.
    /// </summary>
    protected readonly SeekableByteChannel @delegate;
    /// <summary>
    /// Construct a {@code FilterSeekableByteChannel} based on the specified base channel.
    ///
    /// <p>Note that base channel is closed if this channel is closed.
    /// </summary>
    /// <param name = "delegate">specified base channel.</param>
    public FilterSeekableByteChannel(SeekableByteChannel @delegate)
    {
        this.@delegate = @delegate;
    }

    public override bool IsOpen()
    {
        return @delegate.IsOpen();
    }

    public override void Dispose()
    {
        @delegate.Dispose();
    }

    public override int Read(Special.ByteBuffer dst)
    {
        return @delegate.Read(dst);
    }

    public override int Write(Special.ByteBuffer src)
    {
        return @delegate.Write(src);
    }

    public override long Position()
    {
        return @delegate.Position();
    }

    public override SeekableByteChannel Position(long newPosition)
    {
        @delegate.Position(newPosition);
        return this;
    }

    public override long Size()
    {
        return @delegate.Size();
    }

    public override SeekableByteChannel Truncate(long size)
    {
        @delegate.Truncate(size);
        return this;
    }
}
