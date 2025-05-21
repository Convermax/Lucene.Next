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

namespace Org.Apache.Lucene.Analysis;
public class TestCharFilter : LuceneTestCase
{
    public virtual void TestCharFilter1()
    {
        CharFilter cs = new CharFilter1(new System.IO.StringReader(""));
        AssertEquals("corrected offset is invalid", 1, cs.CorrectOffset(0));
    }

    public virtual void TestCharFilter2()
    {
        CharFilter cs = new CharFilter2(new System.IO.StringReader(""));
        AssertEquals("corrected offset is invalid", 2, cs.CorrectOffset(0));
    }

    public virtual void TestCharFilter12()
    {
        CharFilter cs = new CharFilter2(new CharFilter1(new System.IO.StringReader("")));
        AssertEquals("corrected offset is invalid", 3, cs.CorrectOffset(0));
    }

    public virtual void TestCharFilter11()
    {
        CharFilter cs = new CharFilter1(new CharFilter1(new System.IO.StringReader("")));
        AssertEquals("corrected offset is invalid", 2, cs.CorrectOffset(0));
    }

    internal class CharFilter1 : CharFilter
    {
        protected CharFilter1(System.IO.TextReader @in) : base(@in)
        {
        }

        public override int Read(char[] cbuf, int off, int len)
        {
            return input.Read(cbuf, off, len);
        }

        protected override int Correct(int currentOff)
        {
            return currentOff + 1;
        }
    }

    internal class CharFilter2 : CharFilter
    {
        protected CharFilter2(System.IO.TextReader @in) : base(@in)
        {
        }

        public override int Read(char[] cbuf, int off, int len)
        {
            return input.Read(cbuf, off, len);
        }

        protected override int Correct(int currentOff)
        {
            return currentOff + 2;
        }
    }
}