using static Lucene.Index.PrefixCodedTerms;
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

namespace Lucene.Index;
public class TestPrefixCodedTerms : LuceneTestCase
{
    public virtual void TestEmpty()
    {
        PrefixCodedTerms.Builder b = new PrefixCodedTerms.Builder();
        PrefixCodedTerms pb = b.Finish();
        Lucene.Index.PrefixCodedTerms.TermIterator iter = pb.GetEnumerator();
        AssertNull(iter.Next());
    }

    public virtual void TestOne()
    {
        Term term = new Term("foo", "bogus");
        PrefixCodedTerms.Builder b = new PrefixCodedTerms.Builder();
        b.Add(term);
        PrefixCodedTerms pb = b.Finish();
        Lucene.Index.PrefixCodedTerms.TermIterator iter = pb.GetEnumerator();
        AssertNotNull(iter.Next());
        AssertEquals("foo", iter.Field());
        AssertEquals("bogus", iter.bytes.Utf8ToString());
        AssertNull(iter.Next());
    }

    public virtual void TestRandom()
    {
        HashSet<Term> terms = new TreeSet<Term>();
        int nterms = AtLeast(10000);
        for (int i = 0; i < nterms; i++)
        {
            Term term = new Term(TestUtil.RandomUnicodeString(Random(), 2), TestUtil.RandomUnicodeString(Random()));
            terms.Add(term);
        }

        PrefixCodedTerms.Builder b = new PrefixCodedTerms.Builder();
        foreach (Term @ref in terms)
        {
            b.Add(@ref);
        }

        PrefixCodedTerms pb = b.Finish();
        Lucene.Index.PrefixCodedTerms.TermIterator iter = pb.GetEnumerator();
        IEnumerator<Term> expected = terms.GetEnumerator();
        AssertEquals(terms.Count, pb.Size());
        // System.out.println("TEST: now iter");
        while (iter.Next() != null)
        {
            AssertTrue(expected.MoveNext());
            AssertEquals(expected.Current, new Term(iter.Field(), iter.bytes));
        }

        AssertFalse(expected.MoveNext());
    }
}