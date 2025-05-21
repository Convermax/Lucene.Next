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
        AssertEquals(0, IndexOutput.AlignOffset(0, sizeof(long) ));
        AssertEquals(0, IndexOutput.AlignOffset(0, sizeof(int)));
        AssertEquals(0, IndexOutput.AlignOffset(0, sizeof(short)));
        AssertEquals(0, IndexOutput.AlignOffset(0, sizeof(byte)));
        AssertEquals(8, IndexOutput.AlignOffset(1, sizeof(long) ));
        AssertEquals(4, IndexOutput.AlignOffset(1, sizeof(int)));
        AssertEquals(2, IndexOutput.AlignOffset(1, sizeof(short)));
        AssertEquals(1, IndexOutput.AlignOffset(1, sizeof(byte)));
        AssertEquals(32, IndexOutput.AlignOffset(25, sizeof(long) ));
        AssertEquals(28, IndexOutput.AlignOffset(25, sizeof(int)));
        AssertEquals(26, IndexOutput.AlignOffset(25, sizeof(short)));
        AssertEquals(25, IndexOutput.AlignOffset(25, sizeof(byte)));
        long val = 1 << 48;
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
        AssertThrows(typeof(ArgumentException), (() => IndexOutput.AlignOffset(-1, 1)));
        AssertThrows(typeof(ArithmeticException), (() => IndexOutput.AlignOffset(long.MaxValue, 2)));
    }

    private static void AssertInvalidAligment(int size)
    {
        AssertThrows(typeof(ArgumentException), (() => IndexOutput.AlignOffset(1, size)));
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