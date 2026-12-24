using System.Text;
using Lucene.Tests.MockFile;
using Lucene.Tests.Util;

using static Lucene.Support.MatcherAssert.Matchers;

namespace Lucene.Util;

public class TestIOUtils : LuceneTestCase
{
    public virtual void TestDeleteFileIgnoringExceptions()
    {
        FileSystemInfo dir = CreateTempDir();
        FileSystemInfo file1 = dir.Resolve("file1");
        Files.CreateFile(file1);
        IOUtils.DeleteFilesIgnoringExceptions(file1);
        AssertFalse(Files.Exists(file1)); // actually deletes
    }

    public virtual void TestDontDeleteFileIgnoringExceptions()
    {
        FileSystemInfo dir = CreateTempDir();
        FileSystemInfo file1 = dir.Resolve("file1");
        IOUtils.DeleteFilesIgnoringExceptions(file1); // no exception
    }

    public virtual void TestDeleteTwoFilesIgnoringExceptions()
    {
        FileSystemInfo dir = CreateTempDir();
        FileSystemInfo file1 = dir.Resolve("file1");
        FileSystemInfo file2 = dir.Resolve("file2");
        // only create file2
        Files.CreateFile(file2);
        IOUtils.DeleteFilesIgnoringExceptions(file1, file2);
        AssertFalse(Files.Exists(file2)); // no exception
                                          // actually deletes file2
    }

    public virtual void TestCloseExposesErrors()
    {
        IDisposable exceptionClose = WrapperUtils.Create(() =>
        {
            throw new IOException("IO");
        });
        IDisposable errorClose = WrapperUtils.Create(() =>
        {
            throw new IOError(new IOException("IOERR"));
        });
        Exception ex = new Exception("Ex");
        IOUtils.CloseWhileSuppressingExceptions(ex, exceptionClose);
        AssertThat(ex.GetSuppressed(), ArrayContaining(InstanceOf(typeof(IOException))));
        Exception topErr = new OutOfMemoryException("Err");
        Exception thrown = ExpectThrows(typeof(Exception), (() => IOUtils.CloseWhileSuppressingExceptions(topErr, exceptionClose, errorClose)));
        AssertThat(thrown, SameInstance(topErr));
        Exception[] suppressed = thrown.GetSuppressed();
        AssertEquals(2, suppressed.Length);
        AssertTrue(suppressed.Any(e => e is IOException));
        AssertTrue(suppressed.Any(e => e is IOError));
        // the IOError takes precedence, and is thrown in preference to the Exception
        Exception suppressedEx = new Exception("Ex");
        thrown = ExpectThrows(typeof(IOError), (() => IOUtils.CloseWhileSuppressingExceptions(suppressedEx, exceptionClose, errorClose)));
        AssertThat(thrown.GetSuppressed(), ArrayContaining(suppressedEx));
        AssertThat(thrown.GetSuppressed()[0].GetSuppressed(), ArrayContaining(InstanceOf(typeof(IOException))));
    }

    public virtual void TestDeleteFileIfExists()
    {
        FileSystemInfo dir = CreateTempDir();
        FileSystemInfo file1 = dir.Resolve("file1");
        Files.CreateFile(file1);
        IOUtils.DeleteFilesIfExist(file1);
        AssertFalse(Files.Exists(file1)); // actually deletes
    }

    public virtual void TestDontDeleteDoesntExist()
    {
        FileSystemInfo dir = CreateTempDir();
        FileSystemInfo file1 = dir.Resolve("file1");
        IOUtils.DeleteFilesIfExist(file1); // no exception
    }

    public virtual void TestDeleteTwoFilesIfExist()
    {
        FileSystemInfo dir = CreateTempDir();
        FileSystemInfo file1 = dir.Resolve("file1");
        FileSystemInfo file2 = dir.Resolve("file2");
        // only create file2
        Files.CreateFile(file2);
        IOUtils.DeleteFilesIfExist(file1, file2);
        AssertFalse(Files.Exists(file2)); // no exception
                                          // actually deletes file2
    }

    public virtual void TestFsyncDirectory()
    {
        FileSystemInfo dir = CreateTempDir();
        dir = FilterPath.Unwrap(dir).ToRealPath();
        FileSystemInfo devdir = dir.Resolve("dev");
        Files.CreateDirectories(devdir);
        IOUtils.Fsync(devdir, true); // no exception
    }

    private sealed class AccessDeniedWhileOpeningDirectoryFileSystem : FilterFileSystemProvider
    {
        internal AccessDeniedWhileOpeningDirectoryFileSystem(FileSystem @delegate) : base("access_denied://", Objects.RequireNonNull(@delegate))
        {
        }

        public override FileChannel NewFileChannel(FileSystemInfo path, HashSet<OpenOption> options, params FileAttribute<object>[] attrs)
        {
            if (Files.IsDirectory(path))
            {
                throw new AccessDeniedException(path.ToString());
            }

            return @delegate.NewFileChannel(path, options, attrs);
        }
    }

    public virtual void TestFsyncAccessDeniedOpeningDirectory()
    {
        FileSystemInfo path = CreateTempDir().ToRealPath();
        FilterFileSystemProvider provider = new AccessDeniedWhileOpeningDirectoryFileSystem(path.GetFileSystem());
        FileSystemInfo wrapped = provider.WrapPath(path);
        if (Constants.WINDOWS)
        {
            // no exception, we early return and do not even try to open the directory
            IOUtils.Fsync(wrapped, true);
        }
        else
        {
            ExpectThrows<AccessDeniedException>(typeof(AccessDeniedException), (() => IOUtils.Fsync(wrapped, true)));
        }
    }

    public virtual void TestFsyncNonExistentDirectory()
    {
        FileSystemInfo dir = FilterPath.Unwrap(CreateTempDir()).ToRealPath();
        FileSystemInfo nonExistentDir = dir.Resolve("non-existent");
        ExpectThrows<FileNotFoundException>(typeof(FileNotFoundException), (() => IOUtils.Fsync(nonExistentDir, true)));
    }

    public virtual void TestFsyncFile()
    {
        FileSystemInfo dir = CreateTempDir();
        dir = FilterPath.Unwrap(dir).ToRealPath();
        FileSystemInfo devdir = dir.Resolve("dev");
        Files.CreateDirectories(devdir);
        FileSystemInfo somefile = devdir.Resolve("somefile");
        using (Stream o = Files.NewOutputStream(somefile))
        {
            o.Write("0\n".GetBytes(Encoding.ASCII));
        }

        IOUtils.Fsync(somefile, false); // no exception
    }

    public virtual void TestApplyToAll()
    {
        List<int> closed = new List<int>();
        Exception runtimeException = ExpectThrows<Exception>(typeof(Exception), (() => IOUtils.ApplyToAll(Arrays.AsList(1, 2), ((i) =>
        {
            closed.Add(i);
            throw new Exception("" + i);
        }))));
        AssertEquals("1", runtimeException.GetMessage());
        AssertEquals(1, runtimeException.GetSuppressed().Length);
        AssertEquals("2", runtimeException.GetSuppressed()[0].GetMessage());
        AssertEquals(2, closed.Count);
        AssertEquals(1, closed[0]);
        AssertEquals(2, closed[1]);
    }
}
