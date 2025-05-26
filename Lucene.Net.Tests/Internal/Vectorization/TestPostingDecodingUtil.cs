using Org.Apache.Lucene.Codecs.Lucene912;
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

namespace Org.Apache.Lucene.Internal.Vectorization;
public class TestPostingDecodingUtil : LuceneTestCase
{
    public virtual void TestDuelSplitLongs()
    {
        int iterations = AtLeast(100);
        using (Org.Apache.Lucene.Store.Directory dir = new MMapDirectory(CreateTempDir()))
        {
            using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("tests.bin", IOContext.DEFAULT))
            {
                @out.WriteInt(Random().NextInt());
                for (int i = 0; i < ForUtil.BLOCK_SIZE; ++i)
                {
                    @out.WriteLong(Random().NextInt());
                }
            }

            VectorizationProvider vectorizationProvider = VectorizationProvider.Lookup(true);
            using (IndexInput @in = dir.OpenInput("tests.bin", IOContext.DEFAULT))
            {
                long[] expectedB = new long[ForUtil.BLOCK_SIZE];
                long[] expectedC = new long[ForUtil.BLOCK_SIZE];
                long[] actualB = new long[ForUtil.BLOCK_SIZE];
                long[] actualC = new long[ForUtil.BLOCK_SIZE];
                for (int iter = 0; iter < iterations; ++iter)
                {
                    // Initialize arrays with random content.
                    for (int i = 0; i < expectedB.Length; ++i)
                    {
                        expectedB[i] = Random().NextLong();
                        actualB[i] = expectedB[i];
                        expectedC[i] = Random().NextLong();
                        actualC[i] = expectedC[i];
                    }

                    int bShift = TestUtil.NextInt(Random(), 1, 31);
                    int dec = TestUtil.NextInt(Random(), 1, bShift);
                    int numIters = (bShift + dec - 1) / dec;
                    int count = TestUtil.NextInt(Random(), 1, 64 / numIters);
                    long bMask = Random().NextLong();
                    int cIndex = Random().NextInt(64);
                    long cMask = Random().NextLong();
                    long startFP = Random().NextInt(4);
                    // Work on a slice that has just the right number of bytes to make the test fail with an
                    // index-out-of-bounds in case the implementation reads more than the allowed number of
                    // padding bytes.
                    IndexInput slice = @in.Slice("test", 0, startFP + count * sizeof(long) );
                    PostingDecodingUtil defaultUtil = new PostingDecodingUtil(slice);
                    PostingDecodingUtil optimizedUtil = vectorizationProvider.NewPostingDecodingUtil(slice);
                    slice.Seek(startFP);
                    defaultUtil.SplitLongs(count, expectedB, bShift, dec, bMask, expectedC, cIndex, cMask);
                    long expectedEndFP = slice.GetFilePointer();
                    slice.Seek(startFP);
                    optimizedUtil.SplitLongs(count, actualB, bShift, dec, bMask, actualC, cIndex, cMask);
                    AssertEquals(expectedEndFP, slice.GetFilePointer());
                    AssertArrayEquals(expectedB, actualB);
                    AssertArrayEquals(expectedC, actualC);
                }
            }
        }
    }
}