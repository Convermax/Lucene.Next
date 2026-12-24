namespace Lucene.Support;

public class StreamSupport
{
    public static Stream<T> Stream<T>(IEnumerable<T> value, bool v)
    {
        return new Stream<T>(value);
    }
}
