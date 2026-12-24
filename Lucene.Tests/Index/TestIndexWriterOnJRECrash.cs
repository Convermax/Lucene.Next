using Lucene.Tests.Store;
using Lucene.Tests.Util;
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
using System.Diagnostics;

namespace Lucene.Index;

public class TestIndexWriterOnJRECrash : TestNRTThreads
{
    private System.IO.FileSystemInfo tempDir;
    public override void SetUp()
    {
        base.SetUp();
        tempDir = CreateTempDir("jrecrash");
    }

    public override void DoTestNRTThreads()
    {
        // if we are not the fork
        if (DummySystem.GetProperty("tests.crashmode") == null)
        {
            // try up to 10 times to create an index
            for (int i = 0; i < 10; i++)
            {
                int crashDelayMs = TestUtil.NextInt(Random(), 3000, 4000);
                ForkTest(crashDelayMs);
                // if we succeeded in finding an index, we are done.
                if (CheckIndexes(tempDir))
                    return;
            }
        }
        else
        {
            // note: re-enable this if we create a 4.x impersonator,
            // and if its format is actually different than the real 4.x (unlikely)
            // TODO: the non-fork code could simply enable impersonation?
            // assumeFalse("does not support PreFlex, see LUCENE-3992",
            //    Codec.getDefault().getName().equals("Lucene4x"));
            // Effectively an endless loop until the process is killed from the outside.
            for (int i = 0; i < int.MaxValue; i++)
            {
                base.DoTestNRTThreads();
            }
        }
    }

    /// <summary>
    /// fork ourselves in a new jvm. sets -Dtests.crashmode=true
    /// </summary>
    [SuppressForbidden(reason: "ProcessBuilder requires java.io.File for setting ProcessBuilder.directory")]
    public virtual void ForkTest(int crashDelayMs)
    {
        IList<string> cmd = new List<string>();
        cmd.Add(new FileSystemInfo(Path.Join(DummySystem.GetProperty("java.home"), "bin", "java")).ToString());
        cmd.Add("-Xmx512m");
        cmd.Add("-Dtests.crashmode=true");
        // passing NIGHTLY to this test makes it run for much longer, easier to catch it in the act...
        cmd.Add("-Dtests.nightly=true");
        cmd.Add("-DtempDir=" + tempDir);
        cmd.Add("-Dtests.seed=" + Random().NextInt());
        cmd.Add("-ea");
        cmd.AddAll(GetJvmForkArguments());
        cmd.Add("org.junit.runner.JUnitCore");
        cmd.Add(GetType().GetName());
        ProcessBuilder pb = new ProcessBuilder(cmd).Directory(tempDir.ToFile()).RedirectInput(Redirect.INHERIT).RedirectErrorStream(true);
        Process p = pb.Start();
        // We pump everything to stderr.
        System.IO.TextWriter childOut = DummySystem.err;
        ThreadWrapper stdoutPumper = ThreadPumper.Start(p.StandardInput.BaseStream, childOut);
        try
        {
            if (VERBOSE)
                childOut.Println(">>> Begin subprocess output");
            if (p.WaitForExit(crashDelayMs))
            {
                // This means the process has exited before the timeout. This is odd because it should
                // run in an endless loop?
                throw new InvalidOperationException("Subprocess has exited unexpectedly.");
            }
        }
        finally
        {
            // Try to kill the process and wait until it terminates. destroyForcibly is a no-op in case
            // the process is not alive, so no need for additional checks.
            p.Dispose();
        }

        stdoutPumper.Join();
        if (VERBOSE)
            childOut.Println("<<< End subprocess output");
    }

    /// <summary>
    /// A pipe thread. It'd be nice to reuse guava's implementation for this...
    /// </summary>
    internal class ThreadPumper
    {
        public static ThreadWrapper Start(System.IO.Stream from, System.IO.Stream to)
        {
            ThreadWrapper t = new AnonymousThreadWrapper(from, to);
            t.Start();
            return t;
        }

        private sealed class AnonymousThreadWrapper : ThreadWrapper
        {
            public override void Run()
            {
                try
                {
                    byte[] buffer = new byte[1024];
                    int len;
                    while ((len = from.Read(buffer)) != -1)
                    {
                        if (VERBOSE)
                        {
                            to.Write(buffer, 0, len);
                        }
                    }
                }
                catch (System.IO.IOException e)
                {
                    DummySystem.err.Println("Couldn't pipe from the forked process: " + e);
                }
            }

            private readonly System.IO.Stream from;
            private readonly System.IO.Stream to;
            public AnonymousThreadWrapper(System.IO.Stream from, System.IO.Stream to)
            {
                this.from = from;
                this.to = to;
            }
        }
    }

    /// <summary>
    /// Recursively looks for indexes underneath <code>file</code>, and runs checkindex on them.
    /// returns true if it found any indexes.
    /// </summary>
    public virtual bool CheckIndexes(System.IO.FileSystemInfo path)
    {
        AtomicBoolean found = new AtomicBoolean();
        Files.WalkFileTree(path, new AnonymousSimpleFileVisitor(found));
        return found.Get();
    }

    private sealed class AnonymousSimpleFileVisitor : SimpleFileVisitor<System.IO.FileSystemInfo>
    {
        private AtomicBoolean found;

        public AnonymousSimpleFileVisitor(AtomicBoolean found)
        {
            this.found = found;
        }

        public FileVisitResult PostVisitDirectory(System.IO.FileSystemInfo dirPath, System.IO.IOException exc)
        {
            if (exc != null)
            {
                throw exc;
            }
            else
            {
                using (BaseDirectoryWrapper dir = NewFSDirectory(dirPath))
                {
                    // don't double-checkindex
                    dir.SetCheckIndexOnClose(false);
                    if (DirectoryReader.IndexExists(dir))
                    {
                        if (VERBOSE)
                        {
                            DummySystem.err.Println("Checking index: " + dirPath);
                        }

                        // LUCENE-4738: if we crashed while writing first
                        // commit it's possible index will be corrupt (by
                        // design we don't try to be smart about this case
                        // since that too risky):
                        if (SegmentInfos.GetLastCommitGeneration(dir) > 1)
                        {
                            TestUtil.CheckIndex(dir);
                        }

                        found.Set(true);
                    }
                }

                return FileVisitResult.CONTINUE;
            }
        }
    }
}
