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

namespace Org.Apache.Lucene.Util;
public class TestCharsRefBuilder : LuceneTestCase
{
    public virtual void TestAppend()
    {
        string s = TestUtil.RandomUnicodeString(Random(), 100);
        CharsRefBuilder builder = new CharsRefBuilder();
        while (builder.Length() < s.Length())
        {
            if (Random().NextBoolean())
            {
                builder.Append(s.CharAt(builder.Length()));
            }
            else
            {
                int start = builder.Length();
                int end = TestUtil.NextInt(Random(), start, s.Length());
                if (Random().NextBoolean())
                {
                    builder.Append(s.Substring(start, end));
                }
                else
                {
                    builder.Append(s, start, end);
                }
            }
        }

        AssertEquals(s, builder.ToString());
    }

    public virtual void TestAppendNull()
    {
        CharsRefBuilder builder = new CharsRefBuilder();
        builder.Append(null);
        builder.Append((CharSequence)(null), 1, 3);
        AssertEquals("nullnull", builder.ToString());
    }
}