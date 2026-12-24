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

    public static Stream? NewInputStream(SeekableByteChannel channel)
    {
        throw new NotImplementedException();
    }
}
