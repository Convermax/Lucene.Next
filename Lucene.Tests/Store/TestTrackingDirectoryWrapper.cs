using Lucene.Tests.Store;

namespace Lucene.Store;

public class TestTrackingDirectoryWrapper : BaseDirectoryTestCase
{
    protected override Lucene.Store.Directory GetDirectory(System.IO.FileSystemInfo path)
    {
        return new TrackingDirectoryWrapper(new ByteBuffersDirectory());
    }

    public virtual void TestTrackEmpty()
    {
        TrackingDirectoryWrapper dir = new TrackingDirectoryWrapper(new ByteBuffersDirectory());
        AssertEquals(Collections.EmptySet<string>(), dir.GetCreatedFiles());
    }

    public virtual void TestTrackCreate()
    {
        TrackingDirectoryWrapper dir = new TrackingDirectoryWrapper(new ByteBuffersDirectory());
        dir.CreateOutput("foo", NewIOContext(Random())).Dispose();
        AssertEquals(AsSet("foo"), dir.GetCreatedFiles());
    }

    public virtual void TestTrackDelete()
    {
        TrackingDirectoryWrapper dir = new TrackingDirectoryWrapper(new ByteBuffersDirectory());
        dir.CreateOutput("foo", NewIOContext(Random())).Dispose();
        AssertEquals(AsSet("foo"), dir.GetCreatedFiles());
        dir.DeleteFile("foo");
        AssertEquals(Collections.EmptySet<string>(), dir.GetCreatedFiles());
    }

    public virtual void TestTrackRename()
    {
        TrackingDirectoryWrapper dir = new TrackingDirectoryWrapper(new ByteBuffersDirectory());
        dir.CreateOutput("foo", NewIOContext(Random())).Dispose();
        AssertEquals(AsSet("foo"), dir.GetCreatedFiles());
        dir.Rename("foo", "bar");
        AssertEquals(AsSet("bar"), dir.GetCreatedFiles());
    }

    public virtual void TestTrackCopyFrom()
    {
        TrackingDirectoryWrapper source = new TrackingDirectoryWrapper(new ByteBuffersDirectory());
        TrackingDirectoryWrapper dest = new TrackingDirectoryWrapper(new ByteBuffersDirectory());
        source.CreateOutput("foo", NewIOContext(Random())).Dispose();
        AssertEquals(AsSet("foo"), source.GetCreatedFiles());
        dest.CopyFrom(source, "foo", "bar", NewIOContext(Random()));
        AssertEquals(AsSet("bar"), dest.GetCreatedFiles());
        AssertEquals(AsSet("foo"), source.GetCreatedFiles());
    }
}
