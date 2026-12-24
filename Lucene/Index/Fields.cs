namespace Lucene.Index;

public abstract class Fields : IEnumerable<string>
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected Fields()
    {
    }

    /// <summary>
    /// Returns an iterator that will step through all fields names. This will not return null.
    /// </summary>
    public abstract IEnumerator<string> GetEnumerator();
    /// <summary>
    /// Get the {@link Terms} for this field. This will return null if the field does not exist.
    /// </summary>
    public abstract Terms Terms(string field);
    /// <summary>
    /// Returns the number of fields or -1 if the number of distinct field names is unknown. If &gt;=
    /// 0, {@link #iterator} will return as many field names.
    /// </summary>
    public abstract int Size();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
