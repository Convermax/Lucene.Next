using J2N;
using Lucene.Tests.Mockfile;
using Lucene.Tests.Store;

namespace Lucene.Store;

public class TestNIOFSDirectory : BaseDirectoryTestCase
{
    protected override Lucene.Store.Directory GetDirectory(System.IO.FileSystemInfo path)
    {
        return new NIOFSDirectory(path);
    }

    public virtual void TestHandleExceptionInConstructor()
    {
        System.IO.FileSystemInfo path = CreateTempDir().ToRealPath();
        LeakFS leakFS = new AnonymousLeakFS(path.GetFileSystem());
        System.IO.FileSystemInfo wrapped = leakFS.WrapPath(path);
        using (Lucene.Store.Directory dir = new NIOFSDirectory(wrapped))
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("test.bin", IOContext.DEFAULT))
            {
                @out.WriteString("hello");
            }

            System.IO.IOException error = ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() => dir.OpenInput("test.bin", IOContext.DEFAULT)));
            AssertEquals("simulated", error.GetMessage());
        }
    }

    private sealed class AnonymousFilterFileChannel : FilterFileChannel
    {
        public AnonymousFilterFileChannel(FileChannel @delegate) : base(@delegate)
        {
        }

        public override long Count()
        {
            throw new System.IO.IOException("simulated");
        }
    }

    private sealed class AnonymousLeakFS : LeakFS
    {
        public AnonymousLeakFS(FileSystem @delegate) : base(@delegate)
        {
        }

        public override FileChannel NewFileChannel(System.IO.FileSystemInfo path, HashSet<OpenOption> options, params FileAttribute<object>[] attrs)
        {
            return new AnonymousFilterFileChannel(base.NewFileChannel(path, options, attrs));
        }
    }
}
