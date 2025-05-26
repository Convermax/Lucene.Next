using Org.Apache.Lucene.Tests.Mockfile;
using static Org.Apache.Lucene.Tests.Util.LuceneTestCase;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Tests.Util;
internal sealed class TestRuleTemporaryFilesCleanup : TestRuleAdapter
{
    /// <summary>
    /// Retry to create temporary file name this many times.
    /// </summary>
    private static readonly int TEMP_NAME_RETRY_THRESHOLD = 9999;
    /// <summary>
    /// Writeable temporary base folder.
    /// </summary>
    private System.IO.DirectoryInfo javaTempDir;
    /// <summary>
    /// Per-test class temporary folder.
    /// </summary>
    private System.IO.DirectoryInfo tempDirBase;
    /// <summary>
    /// Per-test filesystem
    /// </summary>
    private FileSystem fileSystem;
    /// <summary>
    /// Suite failure marker.
    /// </summary>
    private readonly TestRuleMarkFailure failureMarker;
    /// <summary>
    /// A queue of temporary resources to be removed after the suite completes.
    /// </summary>
    /// <remarks>@see#registerToRemoveAfterSuite(Path)</remarks>
    private static readonly IList<System.IO.DirectoryInfo> cleanupQueue = new List<System.IO.DirectoryInfo>();
    public TestRuleTemporaryFilesCleanup(TestRuleMarkFailure failureMarker)
    {
        this.failureMarker = failureMarker;
    }

    /// <summary>
    /// Register temporary folder for removal after the suite completes.
    /// </summary>
    internal void RegisterToRemoveAfterSuite(System.IO.DirectoryInfo f)
    {
        if (!(f != null))
            Debug.Fail("f!=null");
        if (LuceneTestCase.LEAVE_TEMPORARY)
        {
            System.err.Println("INFO: Will leave temporary file: " + f.ToAbsolutePath());
            return;
        }

        lock (cleanupQueue)
        {
            cleanupQueue.Add(f);
        }
    }

    protected void Before()
    {
        base.Before();
        if (!(tempDirBase == null))
            Debug.Fail("tempDirBase==null");
        fileSystem = InitializeFileSystem();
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
        Type targetClass = RandomizedContext.Current().GetTargetClass();
        HashSet<string> avoid = new HashSet();
        if (targetClass.IsAnnotationPresent(typeof(SuppressFileSystems)))
        {
            SuppressFileSystems a = targetClass.GetAnnotation(typeof(SuppressFileSystems));
            avoid.AddAll(Arrays.AsList(a.Value()));
        }

        FileSystem fs = FileSystems.GetDefault();
        if (LuceneTestCase.VERBOSE && Allowed(avoid, typeof(VerboseFS)))
        {
            fs = new VerboseFS(fs, new TestRuleSetupAndRestoreClassEnv.ThreadNameFixingPrintStreamInfoStream(System.@out)).GetFileSystem(null);
        }

        Random random = RandomizedContext.Current().GetRandom();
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
                fs = new ShuffleFS(fs, random.NextLong()).GetFileSystem(null);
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
                int limit = HandleLimitFS.MaxOpenHandles.MAX_OPEN_FILES;
                if (targetClass.IsAnnotationPresent(typeof(HandleLimitFS.MaxOpenHandles)))
                {
                    limit = targetClass.GetAnnotation(typeof(HandleLimitFS.MaxOpenHandles)).Limit();
                }

                fs = new HandleLimitFS(fs, limit).GetFileSystem(null);
            }

            // windows is currently slow
            if (random.NextInt(10) == 0)
            {
                // don't try to emulate windows on windows: they don't get along
                if (!Constants.WINDOWS && Allowed(avoid, typeof(WindowsFS)))
                {
                    fs = new WindowsFS(fs).GetFileSystem(null);
                }
            }

            if (Allowed(avoid, typeof(ExtrasFS)))
            {
                fs = new ExtrasFS(fs, random.NextInt(4) == 0, random.NextBoolean()).GetFileSystem(null);
            }
        }

        if (LuceneTestCase.VERBOSE)
        {
            System.@out.Println("filesystem: " + fs.Provider());
        }

        return fs.Provider().GetFileSystem(URI.Create("file:///"));
    }

    private System.IO.DirectoryInfo InitializeJavaTempDir()
    {
        System.IO.DirectoryInfo javaTempDir = fileSystem.GetPath(System.GetProperty("tempDir", System.GetProperty("java.io.tmpdir")));
        Files.CreateDirectories(javaTempDir);
        if (!(Files.IsDirectory(javaTempDir) && Files.IsWritable(javaTempDir)))
            Debug.Fail("Files.IsDirectory(javaTempDir)&&Files.IsWritable(javaTempDir)");
        return javaTempDir.ToRealPath();
    }

    protected void AfterAlways(IList<Exception> errors)
    {
        // Drain cleanup queue and clear it.
        System.IO.DirectoryInfo[] everything;
        string tempDirBasePath;
        lock (cleanupQueue)
        {
            tempDirBasePath = (tempDirBase != null ? tempDirBase.ToAbsolutePath().ToString() : null);
            tempDirBase = null;
            Collections.Reverse(cleanupQueue);
            everything = new System.IO.DirectoryInfo[cleanupQueue.Count];
            cleanupQueue.ToArray(everything);
            cleanupQueue.Clear();
        }

        // Only check and throw an IOException on un-removable files if the test
        // was successful. Otherwise just report the path of temporary files
        // and leave them there.
        if (failureMarker.WasSuccessful())
        {
            try
            {
                IOUtils.Rm(everything);
            }
            catch (System.IO.IOException e)
            {
                Type suiteClass = RandomizedContext.Current().GetTargetClass();
                if (suiteClass.IsAnnotationPresent(typeof(SuppressTempFileChecks)))
                {
                    System.err.Println("WARNING: Leftover undeleted temporary files (bugUrl: " + suiteClass.GetAnnotation(typeof(SuppressTempFileChecks)).BugUrl() + "): " + e.GetMessage());
                    return;
                }

                throw e;
            }

            if (fileSystem != FileSystems.GetDefault())
            {
                fileSystem.Dispose();
            }
        }
        else
        {
            if (tempDirBasePath != null)
            {
                System.err.Println("NOTE: leaving temporary files on disk at: " + tempDirBasePath);
            }
        }
    }

    internal System.IO.DirectoryInfo GetPerTestClassTempDir()
    {
        if (tempDirBase == null)
        {
            RandomizedContext ctx = RandomizedContext.Current();
            Type clazz = ctx.GetTargetClass();
            string prefix = clazz.GetName();
            prefix = prefix.ReplaceFirst("^org.apache.lucene.", "lucene.");
            int attempt = 0;
            System.IO.DirectoryInfo f;
            bool success = false;
            do
            {
                if (attempt++ >= TEMP_NAME_RETRY_THRESHOLD)
                {
                    throw new Exception("Failed to get a temporary name too many times, check your temp directory and consider manually cleaning it: " + javaTempDir.ToAbsolutePath());
                }

                f = javaTempDir.Resolve(prefix + "_" + ctx.GetRunnerSeedAsString() + "-" + String.Format(Locale.ENGLISH, "%03d", attempt));
                try
                {
                    Files.CreateDirectory(f);
                    success = true;
                }
                catch (System.IO.IOException ignore)
                {
                }
            }
            while (!success);
            tempDirBase = f;
            RegisterToRemoveAfterSuite(tempDirBase);
        }

        return tempDirBase;
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeLuceneTestCase#createTempDir()</remarks>
    public System.IO.DirectoryInfo CreateTempDir(string prefix)
    {
        System.IO.DirectoryInfo @base = GetPerTestClassTempDir();
        int attempt = 0;
        System.IO.DirectoryInfo f;
        bool success = false;
        do
        {
            if (attempt++ >= TEMP_NAME_RETRY_THRESHOLD)
            {
                throw new Exception("Failed to get a temporary name too many times, check your temp directory and consider manually cleaning it: " + @base.ToAbsolutePath());
            }

            f = @base.Resolve(prefix + "-" + String.Format(Locale.ENGLISH, "%03d", attempt));
            try
            {
                Files.CreateDirectory(f);
                success = true;
            }
            catch (System.IO.IOException ignore)
            {
            }
        }
        while (!success);
        RegisterToRemoveAfterSuite(f);
        return f;
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeLuceneTestCase#createTempFile()</remarks>
    public System.IO.DirectoryInfo CreateTempFile(string prefix, string suffix)
    {
        System.IO.DirectoryInfo @base = GetPerTestClassTempDir();
        int attempt = 0;
        System.IO.DirectoryInfo f;
        bool success = false;
        do
        {
            if (attempt++ >= TEMP_NAME_RETRY_THRESHOLD)
            {
                throw new Exception("Failed to get a temporary name too many times, check your temp directory and consider manually cleaning it: " + @base.ToAbsolutePath());
            }

            f = @base.Resolve(prefix + "-" + String.Format(Locale.ENGLISH, "%03d", attempt) + suffix);
            try
            {
                Files.CreateFile(f);
                success = true;
            }
            catch (System.IO.IOException ignore)
            {
            }
        }
        while (!success);
        RegisterToRemoveAfterSuite(f);
        return f;
    }
}