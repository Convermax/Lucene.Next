using System.Collections.Concurrent;
using J2N;

namespace Lucene.Tests.Mockfile;

public class LeakFS : HandleTrackingFS
{
    // we explicitly use reference hashcode/equality in our keys
    private readonly IDictionary<object, Exception> openHandles = new ConcurrentDictionary<object, Exception>();
    /// <summary>
    /// Create a new instance, tracking file handle leaks for the specified delegate filesystem.
    /// </summary>
    /// <param name = "delegate">delegate filesystem to wrap.</param>
    public LeakFS(FileSystem @delegate) : base("leakfs://", @delegate)
    {
    }

    protected override void OnOpen(System.IO.FileSystemInfo path, object stream)
    {
        openHandles.Put(stream, new Exception());
    }

    protected override void OnClose(System.IO.FileSystemInfo path, object stream)
    {
        openHandles.Remove(stream);
    }

    internal override void OnClose()
    {
        lock (this)
        {
            if (!openHandles.IsEmpty())
            {
                // print the first one as it's very verbose otherwise
                Exception cause = null;
                IEnumerator<Exception> stacktraces = openHandles.Values().GetEnumerator();
                if (stacktraces.MoveNext())
                {
                    cause = stacktraces.Current;
                }

                throw new Exception("file handle leaks: " + openHandles.KeySet(), cause);
            }
        }
    }
}
