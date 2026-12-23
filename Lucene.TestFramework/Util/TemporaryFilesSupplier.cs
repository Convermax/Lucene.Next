using Lucene.Tests.Mockfile;
using static Lucene.Tests.Util.LuceneTestCase;
using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Tests.Util;
public sealed class TemporaryFilesSupplier : BeforeAfterCallback
{
    private readonly Func<Random> randomSupplier;
    private readonly Func<Type> targetClassSupplier;
    /// <summary>
    /// Retry to create temporary file name this many times.
    /// </summary>
    private static readonly int TEMP_NAME_RETRY_THRESHOLD = 9999;
    /// <summary>
    /// Writable temporary base folder.
    /// </summary>
    private System.IO.FileSystemInfo javaTempDir;
    /// <summary>
    /// Per-test class temporary folder.
    /// </summary>
    private System.IO.FileSystemInfo tempDirBase;
    /// <summary>
    /// Per-test filesystem
    /// </summary>
    private FileSystem fileSystem;
    /// <summary>
    /// Suite failure marker.
    /// </summary>
    private readonly SuiteFailureState failureMarker;
    /// <summary>
    /// A queue of paths to be removed after the suite completes.
    /// </summary>
    /// <remarks>@see#registerToCloseAfterSuite(Path)</remarks>
    private static readonly ArrayDeque<System.IO.FileSystemInfo> pathQueue = new ArrayDeque<System.IO.FileSystemInfo>();
    /// <summary>
    /// A queue of closeables to be closed after the suite completes.
    /// </summary>
    /// <remarks>@see#registerToCloseAfterSuite(Closeable)</remarks>
    private static readonly ArrayDeque<IDisposable> closeableQueue = new ArrayDeque<IDisposable>();
    public TemporaryFilesSupplier(SuiteFailureState failureMarker, Func<Random> randomSupplier, Func<Type> targetClassSupplier)
    {
        this.failureMarker = failureMarker;
        this.randomSupplier = randomSupplier;
        this.targetClassSupplier = targetClassSupplier;
    }

    /// <summary>
    /// Register temporary folder for removal after the suite completes.
    /// </summary>
    internal void RegisterToCloseAfterSuite(IDisposable c)
    {
        lock (closeableQueue)
        {
            closeableQueue.AddLast(c);
        }
    }

    /// <summary>
    /// Register temporary folder for removal after the suite completes.
    /// </summary>
    internal void RegisterToCloseAfterSuite(System.IO.FileSystemInfo f)
    {
        if (Asserts.Enabled && !(f != null))
            throw new InvalidOperationException("f!=null");
        if (LuceneTestCase.LEAVE_TEMPORARY)
        {
            DummySystem.err.Println("INFO: Will leave temporary file: " + f.ToAbsolutePath());
            return;
        }

        lock (pathQueue)
        {
            pathQueue.AddLast(f);
        }
    }

    public void Before()
    {
        if (Asserts.Enabled && !(tempDirBase == null))
            throw new InvalidOperationException("tempDirBase==null");
        if (Asserts.Enabled && !(pathQueue.IsEmpty() && closeableQueue.IsEmpty()))
            throw new InvalidOperationException("pathQueue.IsEmpty()&&closeableQueue.IsEmpty()");
        fileSystem = InitializeFileSystem();
        if (fileSystem != FileSystems.GetDefault())
        {
            RegisterToCloseAfterSuite(fileSystem);
        }

        javaTempDir = InitializeJavaTempDir();
    }

    private bool Allowed(HashSet<string> avoid, Type clazz)
    {
        if (avoid.Contains("*") || avoid.Contains(clazz.GetSimpleName()))
        {
            return false;
        }
        else
        {
            return true;
        }
    }

    private FileSystem InitializeFileSystem()
    {
        Type targetClass = targetClassSupplier.Get();
        HashSet<string> avoid = new HashSet<string>();
        if (targetClass.IsAnnotationPresent(typeof(SuppressFileSystemsAttribute)))
        {
            SuppressFileSystemsAttribute a = targetClass.GetAnnotation<SuppressFileSystemsAttribute>(typeof(SuppressFileSystemsAttribute));
            avoid.AddAll(DummyArrays.AsList(a.value));
        }

        FileSystem fs = FileSystems.GetDefault();
        if (LuceneTestCase.INFOSTREAM && Allowed(avoid, typeof(VerboseFS)))
        {
            fs = new VerboseFS(fs, new SetupAndRestoreStaticEnv.ThreadNameFixingPrintStreamInfoStream(DummySystem.@out)).GetFileSystem(null);
        }

        Random random = randomSupplier.Get();
        // speed up tests by omitting actual fsync calls to the hardware most of the time.
        if (targetClass.IsAnnotationPresent(typeof(SuppressFsync)) || random.NextInt(100) > 0)
        {
            if (Allowed(avoid, typeof(DisableFsyncFS)))
            {
                fs = new DisableFsyncFS(fs).GetFileSystem(null);
            }
        }

        // impacts test reproducibility across platforms.
        if (random.NextInt(100) > 0)
        {
            if (Allowed(avoid, typeof(ShuffleFS)))
            {
                fs = new ShuffleFS(fs, random.NextInt()).GetFileSystem(null);
            }
        }

        // otherwise, wrap with mockfilesystems for additional checks. some
        // of these have side effects (e.g. concurrency) so it doesn't always happen.
        if (random.NextInt(10) > 0)
        {
            if (Allowed(avoid, typeof(LeakFS)))
            {
                fs = new LeakFS(fs).GetFileSystem(null);
            }

            if (Allowed(avoid, typeof(HandleLimitFS)))
            {
                int limit = HandleLimitFS.MaxOpenHandlesAttribute.MAX_OPEN_FILES;
                if (targetClass.IsAnnotationPresent(typeof(HandleLimitFS.MaxOpenHandlesAttribute)))
                {
                    limit = targetClass.GetAnnotation<HandleLimitFS.MaxOpenHandlesAttribute>(typeof(HandleLimitFS.MaxOpenHandlesAttribute)).limit;
                }

                fs = new HandleLimitFS(fs, limit).GetFileSystem(null);
            }

            // windows is currently slow
            if (random.NextInt(10) == 0 && Allowed(avoid, typeof(WindowsFS)))
            {
                fs = new WindowsFS(fs).GetFileSystem(null);
            }

            if (Allowed(avoid, typeof(ExtrasFS)))
            {
                fs = new ExtrasFS(fs, random.NextInt(4) == 0, random.NextBoolean()).GetFileSystem(null);
            }
        }

        if (LuceneTestCase.VERBOSE)
        {
            DummySystem.@out.Println("filesystem: " + fs.Provider());
        }

        return fs.Provider().GetFileSystem(new Uri("file:///"));
    }

    private System.IO.FileSystemInfo InitializeJavaTempDir()
    {
        System.IO.FileSystemInfo javaTempDir = fileSystem.GetPath(DummySystem.GetProperty("tempDir", DummySystem.GetProperty("java.io.tmpdir")));
        Files.CreateDirectories(javaTempDir);
        if (Asserts.Enabled && !(Files.IsDirectory(javaTempDir)))
            throw new InvalidOperationException("Files.IsDirectory(javaTempDir)&&Files.IsWritable(javaTempDir)");
        return javaTempDir.ToRealPath();
    }

    public void After()
    {
        string tempDirBasePath = (tempDirBase != null ? tempDirBase.ToAbsolutePath().ToString() : null);
        tempDirBase = null;
        // Drain cleanup queue and clear it.
        System.IO.FileSystemInfo[] paths;
        lock (pathQueue)
        {
            paths = pathQueue.Reverse().ToArray();
            pathQueue.Clear();
        }

        // Only check and throw an IOException on un-removable files if the test
        // was successful. Otherwise, just report the path of temporary files
        // and leave them there.
        if (failureMarker.WasSuccessful())
        {
            RegisterToCloseAfterSuite(new ActionDisposable(() =>
            {
                try
                {
                    IOUtils.Rm(paths);
                }
                catch (System.IO.IOException e)
                {
                    Type suiteClass = targetClassSupplier.Get();
                    if (suiteClass.IsAnnotationPresent(typeof(SuppressTempFileChecksAttribute)))
                    {
                        DummySystem.err.Println("WARNING: Leftover undeleted temporary files (bugUrl: " + suiteClass.GetAnnotation<SuppressTempFileChecksAttribute>(typeof(SuppressTempFileChecksAttribute)).bugUrl + "): " + e.GetMessage());
                        return;
                    }

                    throw;
                }
            }));
        }
        else
        {
            if (tempDirBasePath != null)
            {
                DummySystem.err.Println("NOTE: leaving temporary files on disk at: " + tempDirBasePath);
            }
        }

        IDisposable[] toClose;
        lock (closeableQueue)
        {
            toClose = closeableQueue.Reverse().ToArray();
            closeableQueue.Clear();
        }

        IOUtils.Dispose(toClose);
    }

    internal System.IO.FileSystemInfo GetPerTestClassTempDir()
    {
        if (tempDirBase == null)
        {
            Type clazz = targetClassSupplier.Get();
            string prefix = clazz.GetName();
            prefix = prefix.ReplaceFirst("^Lucene.", "Lucene.");
            int attempt = 0;
            System.IO.FileSystemInfo f;
            bool success = false;
            do
            {
                if (attempt++ >= TEMP_NAME_RETRY_THRESHOLD)
                {
                    throw new Exception("Failed to get a temporary name too many times, check your temp directory and consider manually cleaning it: " + javaTempDir.ToAbsolutePath());
                }

                f = javaTempDir.Resolve(prefix + "_" + String.Format(Locale.ENGLISH, "{0:###}", attempt));
                try
                {
                    Files.CreateDirectory(f);
                    success = true;
                }
                catch (System.IO.IOException _)
                {
                }
            }
            while (!success);
            tempDirBase = f;
            RegisterToCloseAfterSuite(tempDirBase);
        }

        return tempDirBase;
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeLuceneTestCase#createTempDir()</remarks>
    public System.IO.FileSystemInfo CreateTempDir(string prefix)
    {
        System.IO.FileSystemInfo @base = GetPerTestClassTempDir();
        int attempt = 0;
        System.IO.FileSystemInfo f;
        bool success = false;
        do
        {
            if (attempt++ >= TEMP_NAME_RETRY_THRESHOLD)
            {
                throw new Exception("Failed to get a temporary name too many times, check your temp directory and consider manually cleaning it: " + @base.ToAbsolutePath());
            }

            f = (FileSystemInfo)@base.Resolve(prefix + "-" + String.Format(Locale.ENGLISH, "{0:###}", attempt));
            try
            {
                Files.CreateDirectory(f);
                success = true;
            }
            catch (System.IO.IOException _)
            {
            }
        }
        while (!success);
        RegisterToCloseAfterSuite(f);
        return f;
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeLuceneTestCase#createTempFile()</remarks>
    public System.IO.FileSystemInfo CreateTempFile(string prefix, string suffix)
    {
        System.IO.FileSystemInfo @base = GetPerTestClassTempDir();
        int attempt = 0;
        System.IO.FileSystemInfo f;
        bool success = false;
        do
        {
            if (attempt++ >= TEMP_NAME_RETRY_THRESHOLD)
            {
                throw new Exception("Failed to get a temporary name too many times, check your temp directory and consider manually cleaning it: " + @base.ToAbsolutePath());
            }

            f = @base.Resolve(prefix + "-" + String.Format(Locale.ENGLISH, "{0:###}", attempt) + suffix);
            try
            {
                Files.CreateFile(f);
                success = true;
            }
            catch (System.IO.IOException _)
            {
            }
        }
        while (!success);
        RegisterToCloseAfterSuite(f);
        return f;
    }
}