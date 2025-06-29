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

namespace Lucene.Store;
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
            DummySystem.@out.Println("Listening on " + localAddr + "...");
            // callback only for the test to start the clients:
            startClients.Accept(localAddr);
            object localLock = new object ();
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
            DummySystem.@out.Println("All clients started, fire gun...");
            startingGun.CountDown();
            // wait for all threads to finish
            foreach (ThreadWrapper t in threads)
            {
                t.Join();
            }

            DummySystem.@out.Println("Server terminated.");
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
                throw e;
            }
            catch (Exception e)
            {
                throw e;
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
    //        DummySystem.@out.Println("Usage: java lucene.store.LockVerifyServer bindToIp clients\n");
    //        System.Exit(1);
    //    }

    //    Run(args[0], int.Parse(args[1]), ((addr) =>
    //    {
    //    }));
    //}
}