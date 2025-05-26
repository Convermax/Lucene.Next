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
public class TestCloseableThreadLocal : LuceneTestCase
{
    public static readonly string TEST_VALUE = "initvaluetest";
    public virtual void TestInitValue()
    {
        InitValueThreadLocal tl = new InitValueThreadLocal();
        string str = (string)(tl.Get());
        AssertEquals(TEST_VALUE, str);
    }

    public virtual void TestNullValue()
    {
        // Tests that null can be set as a valid value (LUCENE-1805). This
        // previously failed in get().
        CloseableThreadLocal<object> ctl = new CloseableThreadLocal();
        ctl.Set(null);
        AssertNull(ctl.Get());
    }

    public virtual void TestDefaultValueWithoutSetting()
    {
        // LUCENE-1805: make sure default get returns null,
        // twice in a row
        CloseableThreadLocal<object> ctl = new CloseableThreadLocal();
        AssertNull(ctl.Get());
    }

    public class InitValueThreadLocal : CloseableThreadLocal<object>
    {
        protected override object InitialValue()
        {
            return TEST_VALUE;
        }
    }
}