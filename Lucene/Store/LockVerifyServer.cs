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

namespace Lucene.Store;

/// <summary>
/// Simple standalone server that must be running when you use <see cref="VerifyingLockFactory"/>. This
/// server simply verifies at most one process holds the lock at a time. Run without any args to see
/// usage.
/// </summary>
/// <seealso cref="VerifyingLockFactory"/>
/// <seealso cref="LockStressTest"/>
[SuppressForbidden(reason: "System.out required: command line tool")]
public class LockVerifyServer
{
    public static readonly int START_GUN_SIGNAL = 43;
    // method pkg-private for tests
    internal static void Run(string hostname, int maxClients, Action<InetSocketAddress> startClients)
    {
        using (ServerSocket s = new ServerSocket())
        {
            // give clients at most 30 secs to connect and send bytes
            s.SetSoTimeout(30000);
            s.Bind(new InetSocketAddress(hostname, 0));
            InetSocketAddress localAddr = (InetSocketAddress)(s.GetLocalSocketAddress());
            JavaSystem.Out.Println("Listening on " + localAddr + "...");
            // callback only for the test to start the clients:
            startClients.Accept(localAddr);
            object localLock = new object();
            int[] lockedID = new int[1];
            lockedID[0] = -1;
            CountDownLatch startingGun = new CountDownLatch(1);
            ThreadWrapper[] threads = new ThreadWrapper[maxClients];
            for (int count = 0; count < maxClients; count++)
            {
                Socket cs = s.Accept();
                threads[count] = new AnonymousThreadWrapper(cs, startingGun, localLock, lockedID);
                threads[count].Start();
            }

            // start
            JavaSystem.Out.Println("All clients started, fire gun...");
            startingGun.CountDown();
            // wait for all threads to finish
            foreach (ThreadWrapper t in threads)
            {
                t.Join();
            }

            JavaSystem.Out.Println("Server terminated.");
        }
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public override void Run()
        {
            try
            {
                using (System.IO.Stream @in = cs.GetInputStream())
                using (System.IO.Stream os = cs.GetOutputStream())
                {
                    int id = @in.Read();
                    if (id < 0)
                    {
                        throw new System.IO.IOException("Client closed connection before communication started.");
                    }

                    startingGun.Await();
                    os.Write(START_GUN_SIGNAL);
                    os.Flush();
                    while (true)
                    {
                        int command = @in.Read();
                        if (command < 0)
                        {
                            // closed
                            return;
                        }

                        lock (localLock)
                        {
                            int currentLock = lockedID[0];
                            if (currentLock == -2)
                            {
                                // another thread got error, so we exit, too!
                                return;
                            }

                            switch (command)
                            {
                                case VerifyingLockFactory.MSG_LOCK_ACQUIRED:
                                    // Locked
                                    if (currentLock != -1)
                                    {
                                        lockedID[0] = -2;
                                        throw new InvalidOperationException("id " + id + " got lock, but " + currentLock + " already holds the lock");
                                    }

                                    lockedID[0] = id;
                                    break;
                                case VerifyingLockFactory.MSG_LOCK_RELEASED:
                                    // Unlocked
                                    if (currentLock != id)
                                    {
                                        lockedID[0] = -2;
                                        throw new InvalidOperationException("id " + id + " released the lock, but " + currentLock + " is the one holding the lock");
                                    }

                                    lockedID[0] = -1;
                                    break;
                                default:
                                    throw new Exception("Unrecognized command: " + command);
                                    break;
                            }

                            os.Write(command);
                            os.Flush();
                        }
                    }
                }
            }
            catch (Exception e)
            {
                throw;
            }
            catch (Exception e)
            {
                throw;
            }
            catch (Exception ioe)
            {
                throw new Exception(ioe);
            }
            finally
            {
                IOUtils.CloseWhileHandlingException(cs);
            }
        }

        private readonly Socket cs;
        private readonly CountDownLatch startingGun;
        private readonly object localLock;
        private readonly int[] lockedID;
        public AnonymousThreadWrapper(Socket cs, CountDownLatch startingGun, object localLock, int[] lockedID)
        {
            this.cs = cs;
            this.startingGun = startingGun;
            this.localLock = localLock;
            this.lockedID = lockedID;
        }
    }

    //public static void DoMain(string[] args)
    //{
    //    if (args.Length != 2)
    //    {
    //        JavaSystem.Out.Println("Usage: java lucene.store.LockVerifyServer bindToIp clients\n");
    //        System.Exit(1);
    //    }

    //    Run(args[0], int.Parse(args[1]), ((addr) =>
    //    {
    //    }));
    //}
}
