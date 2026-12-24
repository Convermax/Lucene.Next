using J2N;
using J2N.Threading.Atomic;
using Lucene.Index;
using Lucene.Tests.Util;

namespace Lucene.Tests.Mockfile;

public class VirusCheckingFS : FilterFileSystemProvider
{
    private volatile bool enabled = true;
    private readonly AtomicInt64 state;
    /// <summary>
    /// Create a new instance, wrapping {@code delegate}.
    /// </summary>
    public VirusCheckingFS(FileSystem @delegate, long salt) : base("viruschecking://", @delegate)
    {
        this.state = new AtomicInt64(salt);
    }

    public virtual void Enable()
    {
        enabled = true;
    }

    public virtual bool IsEnabled()
    {
        return enabled;
    }

    public virtual void Disable()
    {
        enabled = false;
    }

    public override void Delete(System.IO.FileSystemInfo path)
    {
        // Fake but deterministic and hopefully portable like-randomness:
        long hash = state.IncrementAndGet() * TestUtil.StableHashCode(path.GetFileName().ToString());
        if (enabled && Files.Exists(path) && path.GetFileName().ToString().Equals(IndexWriter.WRITE_LOCK_NAME) == false && (hash % 5) == 1)
        {
            if (LuceneTestCase.VERBOSE)
            {
                DummySystem.@out.Println("NOTE: VirusCheckingFS now refusing to delete " + path);
            }

            throw new AccessDeniedException("VirusCheckingFS is randomly refusing to delete file \"" + path + "\"");
        }

        base.Delete(path);
    } // TODO: we could be more evil here, e.g. rename, createOutput, deleteIfExists
}
