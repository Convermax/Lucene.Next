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

namespace Lucene.Store;

[LuceneTestCase.SuppressFileSystems("*")]
public class TestStressLockFactories : LuceneTestCase
{
    [SuppressForbidden(reason: "ProcessBuilder only allows to redirect to java.io.File")]
    private static ProcessBuilder ApplyRedirection(ProcessBuilder pb, int client, System.IO.FileSystemInfo dir)
    {
        if (VERBOSE)
        {
            return pb.InheritIO();
        }
        else
        {
            return pb.RedirectError(dir.Resolve("err-" + client + ".txt").ToFile()).RedirectOutput(dir.Resolve("out-" + client + ".txt").ToFile()).RedirectInput(Redirect.INHERIT);
        }
    }

    private string ReadIfExists(System.IO.FileSystemInfo path)
    {
        if (Files.Exists(path))
        {
            return Encoding.UTF8.GetString(Files.ReadAllBytes(path));
        }
        else
        {
            return null;
        }
    }

    private string ReadClientStdout(System.IO.FileSystemInfo dir, int client)
    {
        return ReadIfExists(dir.Resolve("out-" + client + ".txt"));
    }

    private string ReadClientStderr(System.IO.FileSystemInfo dir, int client)
    {
        return ReadIfExists(dir.Resolve("err-" + client + ".txt"));
    }

    private void RunImpl(Type impl)
    {
        int clients = TEST_NIGHTLY ? 5 : 2;
        string host = "127.0.0.1";
        int delay = 1;
        int rounds = (TEST_NIGHTLY ? 30000 : 500) * RANDOM_MULTIPLIER;
        System.IO.FileSystemInfo dir = CreateTempDir(impl.GetSimpleName());
        IList<Process> processes = new List<Process>(clients);
        try
        {
            LockVerifyServer.Run(host, clients, ((addr) =>
            {
                // spawn clients as separate Java processes
                for (int i = 0; i < clients; i++)
                {
                    try
                    {
                        IList<string> args = new List<string>();
                        args.Add(Paths.Get(System.GetProperty("java.home"), "bin", "java").ToString());
                        args.AddAll(GetJvmForkArguments());
                        args.AddAll(List.Of("-Xmx32M", typeof(LockStressTest).GetName(), Convert.ToString(i), addr.GetHostString(), Convert.ToString(addr.GetPort()), impl.GetName(), dir.ToString(), Convert.ToString(delay), Convert.ToString(rounds)));
                        processes.Add(ApplyRedirection(new ProcessBuilder(args), i, dir).Start());
                    }
                    catch (System.IO.IOException ioe)
                    {
                        throw new InvalidOperationException("Failed to start child process.", ioe);
                    }
                }
            }));
        }
        catch (Exception e)
        {
            DummySystem.err.Println("Server failed");
            int client = 0;
            foreach (Process p in processes)
            {
                DummySystem.err.Println("stderr for " + p.Pid() + ":\n" + ReadClientStderr(dir, client));
                DummySystem.err.Println("stdout for " + p.Pid() + ":\n" + ReadClientStdout(dir, client));
                client++;
            }

            throw e;
        }

        // wait for all processes to exit...
        try
        {
            int client = 0;
            foreach (Process p in processes)
            {
                int clientTimeoutSeconds = 15;
                bool doFail = false;
                string reason = null;
                if (p.WaitFor(clientTimeoutSeconds, TimeUnit.SECONDS))
                {
                    // process finished within our 15 second wait period; get its exit code
                    int exitCode = p.WaitFor();
                    if (exitCode != 0)
                    {
                        doFail = true;
                        reason = "Process " + p.Pid() + " (client " + client + ") exited abnormally: exit code " + exitCode;
                    }
                }
                else
                {
                    doFail = true;
                    reason = "Process " + p.Pid() + " (client " + client + ") did not finish within " + clientTimeoutSeconds + " second timeout";
                }

                if (doFail)
                {
                    DummySystem.err.Println(reason);
                    DummySystem.err.Println("stderr for " + p.Pid() + ":\n" + ReadClientStderr(dir, client));
                    DummySystem.err.Println("stdout for " + p.Pid() + ":\n" + ReadClientStdout(dir, client));
                    Fail(reason);
                }

                client++;
            }
        }
        finally
        {
            // kill all processes, which are still alive.
            foreach (Process p in processes)
            {
                if (p.IsAlive())
                {
                    p.DestroyForcibly().WaitFor();
                }
            }
        }
    }

    public virtual void TestNativeFSLockFactory()
    {
        RunImpl(typeof(NativeFSLockFactory));
    }

    public virtual void TestSimpleFSLockFactory()
    {
        RunImpl(typeof(SimpleFSLockFactory));
    }
}
