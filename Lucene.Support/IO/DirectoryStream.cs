using System.Collections;

namespace Lucene.Support;

public class DirectoryStream<T1> : IEnumerable<T1>, IDisposable
{
    private List<T1>? entries;
    private bool iteratorReturned;
    private bool closed;

    public DirectoryStream(List<T1> entries)
    {
        this.entries = entries;
    }

    public DirectoryStream()
    {
    }

    public virtual void Dispose()
    {
        closed = true;
        entries = null;
    }

    public virtual IEnumerator<T1> GetEnumerator()
    {
        if (closed || iteratorReturned)
            throw new InvalidOperationException();
        iteratorReturned = true;
        return (entries ?? []).GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
