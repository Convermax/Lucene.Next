using static Org.Apache.Lucene.Search.DocIdSetIterator;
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

namespace Org.Apache.Lucene.Search;
public class TestDocIdSetIterator : LuceneTestCase
{
    public virtual void TestRangeBasic()
    {
        DocIdSetIterator disi = DocIdSetIterator.Range(5, 8);
        AssertEquals(-1, disi.DocID());
        AssertEquals(5, disi.NextDoc());
        AssertEquals(6, disi.NextDoc());
        AssertEquals(7, disi.NextDoc());
        AssertEquals(NO_MORE_DOCS, disi.NextDoc());
    }

    public virtual void TestInvalidRange()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            DocIdSetIterator.Range(5, 4);
        }));
    }

    public virtual void TestInvalidMin()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            DocIdSetIterator.Range(-1, 4);
        }));
    }

    public virtual void TestEmpty()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            DocIdSetIterator.Range(7, 7);
        }));
    }

    public virtual void TestAdvance()
    {
        DocIdSetIterator disi = DocIdSetIterator.Range(5, 20);
        AssertEquals(-1, disi.DocID());
        AssertEquals(5, disi.NextDoc());
        AssertEquals(17, disi.Advance(17));
        AssertEquals(18, disi.NextDoc());
        AssertEquals(19, disi.NextDoc());
        AssertEquals(NO_MORE_DOCS, disi.NextDoc());
    }
}