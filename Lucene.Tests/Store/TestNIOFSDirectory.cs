using Lucene.Tests.MockFile;
using Lucene.Tests.Store;

namespace Lucene.Store;

public class TestNIOFSDirectory : BaseDirectoryTestCase
{
    protected override Directory GetDirectory(FileSystemInfo path)
    {
        return new NIOFSDirectory(path);
    }

    public virtual void TestHandleExceptionInConstructor()
    {
        FileSystemInfo path = CreateTempDir().ToRealPath();
        LeakFS leakFS = new AnonymousLeakFS(path.GetFileSystem());
        FileSystemInfo wrapped = leakFS.WrapPath(path);
        using (Directory dir = new NIOFSDirectory(wrapped))
        {
            using (IndexOutput @out = dir.CreateOutput("test.bin", IOContext.Default))
            {
                @out.WriteString("hello");
            }

            IOException error = ExpectThrows<IOException>(typeof(IOException), () => dir.OpenInput("test.bin", IOContext.Default));
            AssertEquals("simulated", error.GetMessage());
        }
    }

    private sealed class AnonymousFilterFileChannel : FilterFileChannel
    {
        public AnonymousFilterFileChannel(FileChannel @delegate) : base(@delegate)
        {
        }

        public override long Count
        {
            get
            {
                throw new IOException("simulated");
            }
        }
    }

    private sealed class AnonymousLeakFS : LeakFS
    {
        public AnonymousLeakFS(FileSystem @delegate) : base(@delegate)
        {
        }

        public override FileChannel NewFileChannel(FileSystemInfo path, HashSet<OpenOption> options, params FileAttribute<object>[] attrs)
        {
            return new AnonymousFilterFileChannel(base.NewFileChannel(path, options, attrs));
        }
    }
}
