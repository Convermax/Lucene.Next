using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Codecs;
[RunWith(typeof(RandomizedRunner))]
public class TestCodecLoadingDeadlock : DummyAssert
{
    private static readonly int MAX_TIME_SECONDS = 30;
    [SuppressForbidden(reason: "Uses Path.toFile because ProcessBuilder requires it.")]
    public virtual void TestDeadlock()
    {
        // pick random codec names for stress test in separate process:
        Random rnd = RandomizedContext.Current().GetRandom();
        HashSet<string> avail;
        string codecName = new List(avail = Codec.AvailableCodecs())[rnd.NextInt(avail.Count)];
        string pfName = new List(avail = PostingsFormat.AvailablePostingsFormats())[rnd.NextInt(avail.Count)];
        string dvfName = new List(avail = DocValuesFormat.AvailableDocValuesFormats())[rnd.NextInt(avail.Count)];
        System.@out.Printf(Locale.ROOT, "codec: %s, pf: %s, dvf: %s%n", codecName, pfName, dvfName);
        IList<string> args = new List();
        args.Add(Paths.Get(System.GetProperty("java.home"), "bin", "java").ToString());
        args.AddAll(LuceneTestCase.GetJvmForkArguments());
        args.AddAll(List.Of(GetType().GetName(), codecName, pfName, dvfName));
        // Fork a separate JVM to reinitialize classes.
        System.IO.DirectoryInfo output = RandomizedTest.NewTempFile(LifecycleScope.TEST);
        Process p = new ProcessBuilder(args).RedirectErrorStream(true).RedirectOutput(output.ToFile()).Start();
        bool success = false;
        try
        {
            if (p.WaitFor(MAX_TIME_SECONDS * 2, TimeUnit.SECONDS))
            {
                AssertEquals("Process died abnormally?", 0, p.WaitFor());
                success = true;
            }
            else
            {
                p.DestroyForcibly().WaitFor();
                Fail("Process did not exit after 60 secs?");
            }
        }
        finally
        {
            if (!success)
            {
                System.@out.Println("Subprocess emitted the following output:");
                System.@out.Write(Files.ReadAllBytes(output));
            }
        }
    }

    // This method is called in a spawned process.
    public static void Main(params string[] args)
    {
        string codecName = args[0];
        string pfName = args[1];
        string dvfName = args[2];
        // two times the modulo in switch statement below
        int numThreads = 14;
        CopyOnWriteArrayList<ThreadWrapper> allThreads = new CopyOnWriteArrayList();
        ExecutorService pool = Executors.NewFixedThreadPool(numThreads, new AnonymousNamedThreadFactory("deadlockchecker"));
        CyclicBarrier barrier = new CyclicBarrier(numThreads);
        IntStream.Range(0, numThreads).ForEach(((taskNo) => pool.Execute((() =>
        {
            try
            {
                // Await a common barrier point for all threads and then
                // run racy code. This is intentional.
                barrier.Await();
                switch (taskNo % 7)
                {
                    case 0:
                        Codec.GetDefault();
                        break;
                    case 1:
                        Codec.ForName(codecName);
                        break;
                    case 2:
                        PostingsFormat.ForName(pfName);
                        break;
                    case 3:
                        DocValuesFormat.ForName(dvfName);
                        break;
                    case 4:
                        Codec.AvailableCodecs();
                        break;
                    case 5:
                        PostingsFormat.AvailablePostingsFormats();
                        break;
                    case 6:
                        DocValuesFormat.AvailableDocValuesFormats();
                        break;
                    default:
                        throw new InvalidOperationException();
                        break;
                }
            }
            catch (Exception t)
            {
                lock (args)
                {
                    System.err.Println(Thread.CurrentThread().GetName() + " failed to lookup codec service:");
                    t.PrintStackTrace(System.err);
                }

                // signal failure to caller
                Runtime.GetRuntime().Halt(1);
            }
        }))));
        pool.Shutdown();
        if (!pool.AwaitTermination(MAX_TIME_SECONDS, TimeUnit.SECONDS))
        {
            // Try to collect stacks so that we can better diagnose the failure.
            System.err.Println("Pool didn't return after " + MAX_TIME_SECONDS + " seconds, classloader deadlock? Dumping stack traces.");
            foreach (ThreadWrapper t in allThreads)
            {
                System.err.Println("# Thread: " + t + ", " + "state: " + t.GetState() + ", " + "stack:\n\t" + DummyArrays.Stream(t.GetStackTrace()).Map(@object.ToString()).Collect(Collectors.Joining("\t")) + "\n");
            }

            // signal failure to caller
            Runtime.GetRuntime().Halt(1);
        }
    }

    private sealed class AnonymousNamedThreadFactory : NamedThreadFactory
    {
        public override ThreadWrapper NewThread(Runnable r)
        {
            ThreadWrapper t = base.NewThread(r);
            allThreads.Add(t);
            return t;
        }
    }
}