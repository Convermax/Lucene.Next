namespace Lucene.Support;

public class StreamSupport
{
    public static Stream<T> Stream<T>(IEnumerable<T> value, bool v)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new Stream<T>(value);
    }
}
