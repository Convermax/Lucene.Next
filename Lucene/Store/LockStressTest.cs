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
/// Simple standalone tool that forever acquires and releases a lock using a specific <see cref="LockFactory"/>. Run without any args to see usage.
/// </summary>
/// <seealso cref="VerifyingLockFactory"/>
/// <seealso cref="LockVerifyServer"/>
public class LockStressTest
{
    internal static readonly string LOCK_FILE_NAME = "test.lock";
    [SuppressForbidden(reason: "System.out required: command line tool")]
    //public static void DoMain(string[] args)
    //{
    //    if (args.Length != 7)
    //    {
    //        JavaSystem.Out.Println("Usage: java lucene.store.LockStressTest myID verifierHost verifierPort lockFactoryClassName lockDirName sleepTimeMS count\n" + "\n" + "  myID = int from 0 .. 255 (should be unique for test process)\n" + "  verifierHost = hostname that LockVerifyServer is listening on\n" + "  verifierPort = port that LockVerifyServer is listening on\n" + "  lockFactoryClassName = primary FSLockFactory class that we will use\n" + "  lockDirName = path to the lock directory\n" + "  sleepTimeMS = milliseconds to pause betweeen each lock obtain/release\n" + "  count = number of locking tries\n" + "\n" + "You should run multiple instances of this process, each with its own\n" + "unique ID, and each pointing to the same lock directory, to verify\n" + "that locking is working correctly.\n" + "\n" + "Make sure you are first running LockVerifyServer.");
    //        System.Exit(1);
    //    }

    //    int arg = 0;
    //    int myID = int.Parse(args[arg++]);
    //    string verifierHost = args[arg++];
    //    int verifierPort = int.Parse(args[arg++]);
    //    string lockFactoryClassName = args[arg++];
    //    System.IO.FileSystemInfo lockDirPath = Paths[args[arg++]];
    //    int sleepTimeMS = int.Parse(args[arg++]);
    //    int count = int.Parse(args[arg++]);
    //    int exitCode = Run(myID, verifierHost, verifierPort, lockFactoryClassName, lockDirPath, sleepTimeMS, count);
    //    JavaSystem.Exit(exitCode);
    //}

    [SuppressForbidden(reason: "System.out required: command line tool")]
    private static int Run(int myID, string verifierHost, int verifierPort, string lockFactoryClassName, System.IO.FileSystemInfo lockDirPath, int sleepTimeMS, int count)
    {
        if (myID < 0 || myID > 255)
        {
            JavaSystem.Out.Println("myID must be a unique int 0..255");
            return 1;
        }

        LockFactory lockFactory = GetNewLockFactory(lockFactoryClassName);
        // we test the lock factory directly, so we don't need it on the directory itself (the directory
        // is just for testing)
        FSDirectory lockDir = new NIOFSDirectory(lockDirPath, NoLockFactory.INSTANCE);
        InetSocketAddress addr = new InetSocketAddress(verifierHost, verifierPort);
        JavaSystem.Out.Println("Connecting to server " + addr + " and registering as client " + myID + "...");
        using (Socket socket = new Socket())
        {
            // wait at most 3 seconds to successfully connect, else fail
            socket.Connect(addr, 3000);
            System.IO.Stream @out = socket.GetOutputStream();
            System.IO.Stream @in = socket.GetInputStream();
            @out.Write(myID);
            @out.Flush();
            LockFactory verifyLF = new VerifyingLockFactory(lockFactory, @in, @out);
            Random rnd = new Random();
            // wait for starting gun
            if (@in.Read() != LockVerifyServer.START_GUN_SIGNAL)
            {
                throw new System.IO.IOException("Protocol violation");
            }

            for (int i = 0; i < count; i++)
            {
                try
                {
                    using (var _ = verifyLF.ObtainLock(lockDir, LOCK_FILE_NAME))
                    {
                        if (rnd.NextInt(10) == 0)
                        {
                            if (rnd.NextBoolean())
                            {
                                verifyLF = new VerifyingLockFactory(GetNewLockFactory(lockFactoryClassName), @in, @out);
                            }

                            try
                            {
                                using (var _ = verifyLF.ObtainLock(lockDir, LOCK_FILE_NAME))
                                {
                                    throw new System.IO.IOException("Double obtain");
                                }
                            }
                            catch (LockObtainFailedException)
                            {
                            }
                        }

                        Thread.Sleep(sleepTimeMS);
                    }
                }
                catch (LockObtainFailedException)
                {
                }

                if (i % 500 == 0)
                {
                    JavaSystem.Out.Println((i * 100. / count) + "% done.");
                }

                Thread.Sleep(sleepTimeMS);
            }
        }

        JavaSystem.Out.Println("Finished " + count + " tries.");
        return 0;
    }

    private static FSLockFactory GetNewLockFactory(string lockFactoryClassName)
    {
        // try to get static INSTANCE field of class
        try
        {
            return (FSLockFactory)(Class.ForName(lockFactoryClassName).GetField("INSTANCE")[null]);
        }
        catch (ReflectiveOperationException)
        {
        }

        // try to create a new instance
        try
        {
            return Class.ForName(lockFactoryClassName).AsSubclass(typeof(FSLockFactory)).GetConstructor().NewInstance();
        }
        catch (ReflectiveOperationException)
        {
        }
        catch (InvalidCastException)
        {
        }

        throw new System.IO.IOException("Cannot get lock factory singleton of " + lockFactoryClassName);
    }
}
