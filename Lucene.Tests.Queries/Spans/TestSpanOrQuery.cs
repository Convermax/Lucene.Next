using Lucene.Index;
using Lucene.Tests.Search;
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

namespace Lucene.Queries.Spans;
public class TestSpanOrQuery : LuceneTestCase
{
    public virtual void TestHashcodeEquals()
    {
        SpanTermQuery q1 = new SpanTermQuery(new Term("field", "foo"));
        SpanTermQuery q2 = new SpanTermQuery(new Term("field", "bar"));
        SpanTermQuery q3 = new SpanTermQuery(new Term("field", "baz"));
        SpanOrQuery or1 = new SpanOrQuery(q1, q2);
        SpanOrQuery or2 = new SpanOrQuery(q2, q3);
        QueryUtils.Check(or1);
        QueryUtils.Check(or2);
        QueryUtils.CheckUnequal(or1, or2);
    }

    public virtual void TestSpanOrEmpty()
    {
        SpanOrQuery a = new SpanOrQuery();
        SpanOrQuery b = new SpanOrQuery();
        AssertTrue("empty should equal", a.Equals(b));
    }

    public virtual void TestDifferentField()
    {
        SpanTermQuery q1 = new SpanTermQuery(new Term("field1", "foo"));
        SpanTermQuery q2 = new SpanTermQuery(new Term("field2", "bar"));
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new SpanOrQuery(q1, q2);
        }));
        AssertTrue(expected.GetMessage().Contains("must have same field"));
    }
}