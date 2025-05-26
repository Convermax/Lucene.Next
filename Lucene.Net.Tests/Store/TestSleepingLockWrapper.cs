using Org.Apache.Lucene.Tests.Store;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Store;
public class TestSleepingLockWrapper : BaseLockFactoryTestCase
{
    protected override Org.Apache.Lucene.Store.Directory GetDirectory(System.IO.DirectoryInfo path)
    {
        long lockWaitTimeout = TestUtil.NextLong(Random(), 20, 100);
        long pollInterval = TestUtil.NextLong(Random(), 2, 10);
        int which = Random().NextInt(3);
        switch (which)
        {
            case 0:
                return new SleepingLockWrapper(NewDirectory(Random(), new SingleInstanceLockFactory()), lockWaitTimeout, pollInterval);
            case 1:
                return new SleepingLockWrapper(NewFSDirectory(path), lockWaitTimeout, pollInterval);
            default:
                return new SleepingLockWrapper(NewFSDirectory(path), lockWaitTimeout, pollInterval);
                break;
        }
    } // TODO: specific tests to this impl
}