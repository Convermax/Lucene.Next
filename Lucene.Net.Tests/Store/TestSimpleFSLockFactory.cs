using Org.Apache.Lucene.Tests.Store;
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

namespace Org.Apache.Lucene.Store;
public class TestSimpleFSLockFactory : BaseLockFactoryTestCase
{
    protected override Org.Apache.Lucene.Store.Directory GetDirectory(System.IO.DirectoryInfo path)
    {
        return NewFSDirectory(path, SimpleFSLockFactory.INSTANCE);
    }

    /// <summary>
    /// delete the lockfile and test ensureValid fails
    /// </summary>
    public virtual void TestDeleteLockFile()
    {
        Org.Apache.Lucene.Store.Directory dir = GetDirectory(CreateTempDir());
        try
        {
            Org.Apache.Lucene.Store.Lock @lock = dir.ObtainLock("test.lock");
            @lock.EnsureValid();
            try
            {
                dir.DeleteFile("test.lock");
            }
            catch (Exception e)
            {
                // we can't delete a file for some reason, just clean up and assume the test.
                IOUtils.CloseWhileHandlingException(@lock);
                AssumeNoException("test requires the ability to delete a locked file", e);
            }

            ExpectThrows(typeof(System.IO.IOException), (() =>
            {
                @lock.EnsureValid();
            }));
            IOUtils.CloseWhileHandlingException(@lock);
        }
        finally
        {
            // Do this in finally clause in case the assumeNoException is false:
            dir.Dispose();
        }
    }
}