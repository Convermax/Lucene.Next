using Lucene.Codecs;
using Lucene.Internal.Tests;
using Lucene.Tests.Util;
using Lucene.Util;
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

namespace Lucene.Index;

[RunWith(typeof(RandomizedRunner))]
public class TestClassloadingDeadlock : JUnitAssert
{
    private static readonly int MAX_TIME_SECONDS = 30;
    [SuppressForbidden(reason: "Uses Path.toFile because ProcessBuilder requires it.")]
    public virtual void TestDeadlock()
    {
        // pick random codec names for stress test in separate process:
        Random rnd = RandomizedContext.Current().GetRandom();
        ISet<string> avail = Codec.AvailableCodecs();
        string codecName = new List<string>(avail)[rnd.NextInt(avail.Count)];
        string pfName = new List<string>(avail = PostingsFormat.AvailablePostingsFormats())[rnd.NextInt(avail.Count)];
        string dvfName = new List<string>(avail = DocValuesFormat.AvailableDocValuesFormats())[rnd.NextInt(avail.Count)];
        JavaSystem.@out.Printf(Locale.ROOT, "codec: %s, pf: %s, dvf: %s%n", codecName, pfName, dvfName);
        IList<string> args = new List<string>();
        args.Add(System.IO.Path.Combine(JavaSystem.GetProperty("java.home"), "bin", "java"));
        args.AddAll(LuceneTestCase.GetJvmForkArguments());
        args.AddAll(ListUtils.Of(GetType().GetName(), codecName, pfName, dvfName));
        // Fork a separate JVM to reinitialize classes.
        System.IO.FileSystemInfo output = LuceneTestCase.CreateTempFile();
        System.Diagnostics.Process p = new ProcessBuilder(args).RedirectErrorStream(true).RedirectOutput(output.ToFile()).Start();
        bool success = false;
        try
        {
            if (p.WaitForExit(MAX_TIME_SECONDS * 2 * 1000))
            {
                p.WaitForExit();
                AssertEquals("Process died abnormally?", 0, p.ExitCode);
                success = true;
            }
            else
            {
                p.Kill();
                p.WaitForExit();
                Fail("Process did not exit after 60 secs?");
            }
        }
        finally
        {
            if (!success)
            {
                JavaSystem.@out.Println("Subprocess emitted the following output:");
                JavaSystem.@out.Write(Files.ReadAllBytes(output));
            }
        }
    }

    // This method is called in a spawned process.
    public static void Entry(params string[] args)
    {
        string codecName = args[0];
        string pfName = args[1];
        string dvfName = args[2];
        var lookup = MethodHandles.GetLookup();
        IList<Callable<object>> tasks = ListUtils.Of<Callable<object>>((() => Codec.GetDefault()), (() => Codec.ForName(codecName)), (() => PostingsFormat.ForName(pfName)), (() => DocValuesFormat.ForName(dvfName)), (() => Codec.AvailableCodecs()), (() => PostingsFormat.AvailablePostingsFormats()), (() => DocValuesFormat.AvailableDocValuesFormats()), (() => TestSecrets.GetIndexWriterAccess()), (() => lookup.EnsureInitialized(typeof(Lucene.Index.IndexWriter))), (() => lookup.EnsureInitialized(typeof(SegmentReader))));
        int numTasks = tasks.Count, numThreads = numTasks * 2;
        CopyOnWriteArrayList<ThreadWrapper> allThreads = new CopyOnWriteArrayList<ThreadWrapper>();
        ExecutorService pool = Executors.NewFixedThreadPool(numThreads, new AnonymousNamedThreadFactory("deadlockchecker", allThreads));
        CyclicBarrier barrier = new CyclicBarrier(numThreads);
        IntStream.Range(0, numThreads).ForEach(((taskNo) => pool.Execute((() =>
        {
            try
            {
                // Await a common barrier point for all threads and then
                // run racy code. This is intentional.
                barrier.Await();
                tasks[taskNo % numTasks]();
            }
            catch (Exception t)
            {
                lock (args)
                {
                    JavaSystem.err.Println(Thread.CurrentThread.GetName() + " failed to call racy method:");
                    t.PrintStackTrace(JavaSystem.err);
                }

                // signal failure to caller
                Runtime.GetRuntime().Halt(1);
            }
        }))));
        pool.Shutdown();
        if (!pool.AwaitTermination(MAX_TIME_SECONDS, TimeUnit.SECONDS))
        {
            // Try to collect stacks so that we can better diagnose the failure.
            JavaSystem.err.Println("Pool didn't return after " + MAX_TIME_SECONDS + " seconds, classloader deadlock? Dumping stack traces.");
            foreach (ThreadWrapper t in allThreads)
            {
                JavaSystem.err.Println("# Thread: " + t + ", " + "state: " + t.GetState() + ", " + "stack:\n\t" + Arrays.Stream(t.GetStackTrace()).Map(Convert.ToString).Collect(Collectors.Joining("\t")) + "\n");
            }

            // signal failure to caller
            Runtime.GetRuntime().Halt(1);
        }
    }

    private sealed class AnonymousNamedThreadFactory : NamedThreadFactory
    {
        private readonly CopyOnWriteArrayList<ThreadWrapper> allThreads;
        public AnonymousNamedThreadFactory(string threadNamePrefix, CopyOnWriteArrayList<ThreadWrapper> allThreads) : base(threadNamePrefix)
        {
            this.allThreads = allThreads;
        }

        public override ThreadWrapper NewThread(Runnable r)
        {
            ThreadWrapper t = base.NewThread(r);
            allThreads.Add(t);
            return t;
        }
    }
}
