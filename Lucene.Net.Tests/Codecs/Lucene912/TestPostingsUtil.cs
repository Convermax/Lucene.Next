using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Codecs.Lucene912;
public class TestPostingsUtil : LuceneTestCase
{
    // checks for bug described in https://github.com/apache/lucene/issues/13373
    public virtual void TestIntegerOverflow()
    {
        int size = Random().NextInt(1, ForUtil.BLOCK_SIZE);
        long[] docDeltaBuffer = new long[size];
        long[] freqBuffer = new long[size];
        int delta = 1 << 30;
        docDeltaBuffer[0] = delta;
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("test", IOContext.DEFAULT))
            {
                // In old implementation, this would cause integer overflow exception.
                PostingsUtil.WriteVIntBlock(@out, docDeltaBuffer, freqBuffer, size, true);
            }

            long[] restoredDocs = new long[size];
            long[] restoredFreqs = new long[size];
            using (IndexInput @in = dir.OpenInput("test", IOContext.DEFAULT))
            {
                PostingsUtil.ReadVIntBlock(@in, restoredDocs, restoredFreqs, size, true, true);
            }

            AssertEquals(delta, restoredDocs[0]);
        }
    }
}