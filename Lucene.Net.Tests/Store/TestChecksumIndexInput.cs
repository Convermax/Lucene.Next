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
public class TestChecksumIndexInput : LuceneTestCase
{
    public virtual void TestSkipBytes()
    {
        int numTestBytes = TestUtil.NextInt(Random(), 100, 1000);
        byte[] testBytes = new byte[numTestBytes];
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Store.IndexOutput os = dir.CreateOutput("foo", NewIOContext(Random()));
        os.WriteBytes(testBytes, numTestBytes);
        os.Dispose();
        IndexInput @is = dir.OpenInput("foo", NewIOContext(Random()));
        InterceptingChecksumIndexInput checksumIndexInput = new InterceptingChecksumIndexInput(@is, numTestBytes);
        // skip random chunks of bytes until everything has been skipped
        for (int skipped = 0; skipped < numTestBytes;)
        {
            int remaining = numTestBytes - skipped;
            // when remaining gets small enough, just skip the rest
            int step = remaining < 10 ? remaining : Random().NextInt(remaining);
            checksumIndexInput.SkipBytes(step);
            skipped += step;
        }

        // ensure all skipped bytes are still "read" in so the checksum can be updated properly
        AssertArrayEquals(testBytes, checksumIndexInput.readBytes);
        @is.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Captures read bytes into a separate buffer for confirming that all #skipByte invocations
    /// delegate to #readBytes.
    /// </summary>
    private sealed class InterceptingChecksumIndexInput : BufferedChecksumIndexInput
    {
        internal readonly byte[] readBytes;
        private int off = 0;
        public InterceptingChecksumIndexInput(IndexInput main, int len) : base(main)
        {
            readBytes = new byte[len];
        }

        public override void ReadBytes(byte[] b, int offset, int len)
        {
            base.ReadBytes(b, offset, len);
            Array.Copy(b, offset, readBytes, off, len);
            off += len;
        }
    }
}