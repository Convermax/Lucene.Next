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
public class TestIndexOutputAlignment : LuceneTestCase
{
    public virtual void TestAlignmentCalculation()
    {
        AssertEquals(0L, IndexOutput.AlignOffset(0L, sizeof(long) ));
        AssertEquals(0L, IndexOutput.AlignOffset(0L, sizeof(int)));
        AssertEquals(0L, IndexOutput.AlignOffset(0L, sizeof(short)));
        AssertEquals(0L, IndexOutput.AlignOffset(0L, sizeof(byte)));
        AssertEquals(8L, IndexOutput.AlignOffset(1L, sizeof(long) ));
        AssertEquals(4L, IndexOutput.AlignOffset(1L, sizeof(int)));
        AssertEquals(2L, IndexOutput.AlignOffset(1L, sizeof(short)));
        AssertEquals(1L, IndexOutput.AlignOffset(1L, sizeof(byte)));
        AssertEquals(32L, IndexOutput.AlignOffset(25L, sizeof(long) ));
        AssertEquals(28L, IndexOutput.AlignOffset(25L, sizeof(int)));
        AssertEquals(26L, IndexOutput.AlignOffset(25L, sizeof(short)));
        AssertEquals(25L, IndexOutput.AlignOffset(25L, sizeof(byte)));
        long val = 1L << 48;
        AssertEquals(val, IndexOutput.AlignOffset(val - 1, sizeof(long) ));
        AssertEquals(val, IndexOutput.AlignOffset(val - 1, sizeof(int)));
        AssertEquals(val, IndexOutput.AlignOffset(val - 1, sizeof(short)));
        // byte alignment never changes anything:
        AssertEquals(val - 1, IndexOutput.AlignOffset(val - 1, sizeof(byte)));
        AssertEquals(long.MaxValue, IndexOutput.AlignOffset(long.MaxValue, sizeof(byte)));
    }

    public virtual void TestInvalidAlignments()
    {
        AssertInvalidAligment(0);
        AssertInvalidAligment(-1);
        AssertInvalidAligment(-2);
        AssertInvalidAligment(6);
        AssertInvalidAligment(43);
        AssertInvalidAligment(int.MinValue);
        AssertThrows(typeof(ArgumentException), (() => IndexOutput.AlignOffset(-1L, 1)));
        AssertThrows(typeof(ArithmeticException), (() => IndexOutput.AlignOffset(long.MaxValue, 2)));
    }

    private static void AssertInvalidAligment(int size)
    {
        AssertThrows(typeof(ArgumentException), (() => IndexOutput.AlignOffset(1L, size)));
    }

    public virtual void TestOutputAlignment()
    {
        IntStream.Of(sizeof(long) , sizeof(int), sizeof(short), sizeof(byte)).ForEach(TestIndexOutputAlignment.RunTestOutputAlignment());
    }

    private static void RunTestOutputAlignment(int alignment)
    {
        try
        {
            using (Org.Apache.Lucene.Store.IndexOutput @out = new OutputStreamIndexOutput("test output", "test", new System.IO.MemoryStream(), 8192))
            {
                for (int i = 0; i < 10 * RANDOM_MULTIPLIER; i++)
                {
                    // write some bytes
                    int length = Random().NextInt(32);
                    @out.WriteBytes(new byte[length], length);
                    long origPos = @out.GetFilePointer();
                    // align to next boundary
                    long newPos = @out.AlignFilePointer(alignment);
                    AssertEquals(@out.GetFilePointer(), newPos);
                    AssertTrue("not aligned", newPos % alignment == 0);
                    AssertTrue("newPos >=", newPos >= origPos);
                    AssertTrue("too much added", newPos - origPos < alignment);
                }
            }
        }
        catch (System.IO.IOException ioe)
        {
            throw new InvalidOperationException(ioe);
        }
    }
}