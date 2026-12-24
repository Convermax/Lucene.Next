using System.Collections;

namespace Lucene.Support;

public class DirectoryStream<T1> : IEnumerable<T1>, IDisposable
{
    private List<T1>.Enumerator entries;

    public DirectoryStream(List<T1> entries)
    {
        this.entries = entries.GetEnumerator();
    }

    public DirectoryStream()
    {
    }

    public virtual void Dispose()
    {
        entries.Dispose();
    }

    public virtual IEnumerator<T1> GetEnumerator()
    {
        return entries;
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
