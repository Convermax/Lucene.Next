using Lucene.Tests.Util;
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

namespace Lucene.Analysis.Util;
public class TestRollingCharBuffer : LuceneTestCase
{
    public virtual void Test()
    {
        int ITERS = AtLeast(100);
        RollingCharBuffer buffer = new RollingCharBuffer();
        Random random = NonAssertingRandom(Random());
        for (int iter = 0; iter < ITERS; iter++)
        {
            int stringLen = random.NextBoolean() ? random.NextInt(50) : random.NextInt(20000);
            string s;
            if (stringLen == 0)
            {
                s = "";
            }
            else
            {
                s = TestUtil.RandomUnicodeString(random, stringLen);
            }

            if (VERBOSE)
            {
                DummySystem.@out.Println("\nTEST: iter=" + iter + " s.length()=" + s.Length);
            }

            buffer.Reset(new System.IO.StringReader(s));
            int nextRead = 0;
            int availCount = 0;
            while (nextRead < s.Length)
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  cycle nextRead=" + nextRead + " avail=" + availCount);
                }

                if (availCount == 0 || random.NextBoolean())
                {
                    // Read next char
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("    new char");
                    }

                    AssertEquals(s.CharAt(nextRead), buffer[nextRead]);
                    nextRead++;
                    availCount++;
                }
                else if (random.NextBoolean())
                {
                    // Read previous char
                    int pos = TestUtil.NextInt(random, nextRead - availCount, nextRead - 1);
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("    old char pos=" + pos);
                    }

                    AssertEquals(s.CharAt(pos), buffer[pos]);
                }
                else
                {
                    // Read slice
                    int length;
                    if (availCount == 1)
                    {
                        length = 1;
                    }
                    else
                    {
                        length = TestUtil.NextInt(random, 1, availCount);
                    }

                    int start;
                    if (length == availCount)
                    {
                        start = nextRead - availCount;
                    }
                    else
                    {
                        start = nextRead - availCount + random.NextInt(availCount - length);
                    }

                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("    slice start=" + start + " length=" + length);
                    }

                    AssertEquals(s.Substring(start, start + length), new string (buffer.Get(start, length)));
                }

                if (availCount > 0 && random.NextInt(20) == 17)
                {
                    int toFree = random.NextInt(availCount);
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("    free " + toFree + " (avail=" + (availCount - toFree) + ")");
                    }

                    buffer.FreeBefore(nextRead - (availCount - toFree));
                    availCount -= toFree;
                }
            }
        }
    }
}