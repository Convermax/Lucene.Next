using Lucene.Search;
using Lucene.Tests.Util;
using Lucene.Util;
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
public class TestBufferedUpdates : LuceneTestCase
{
    public virtual void TestRamBytesUsed()
    {
        BufferedUpdates bu = new BufferedUpdates("seg1");
        AssertEquals(bu.RamBytesUsed(), 0L);
        AssertFalse(bu.Any());
        int queries = AtLeast(1);
        for (int i = 0; i < queries; i++)
        {
            int docIDUpto = Random().NextBoolean() ? int.MaxValue : Random().NextInt(100000);
            Term term = new Term("id", Convert.ToString(Random().NextInt(100)));
            bu.AddQuery(new TermQuery(term), docIDUpto);
        }

        int terms = AtLeast(1);
        for (int i = 0; i < terms; i++)
        {
            int docIDUpto = Random().NextBoolean() ? int.MaxValue : Random().NextInt(100000);
            Term term = new Term("id", Convert.ToString(Random().NextInt(100)));
            bu.AddTerm(term, docIDUpto);
        }

        AssertTrue("we have added tons of docIds, terms and queries", bu.Any());
        long totalUsed = bu.RamBytesUsed();
        AssertTrue(totalUsed > 0);
        bu.ClearDeleteTerms();
        AssertTrue("only terms and docIds are cleaned, the queries are still in memory", bu.Any());
        AssertTrue("terms are cleaned, ram in used should decrease", totalUsed > bu.RamBytesUsed());
        bu.Clear();
        AssertFalse(bu.Any());
        AssertEquals(bu.RamBytesUsed(), 0L);
    }

    public virtual void TestDeletedTerms()
    {
        int iters = AtLeast(10);
        string[] fields = new string[]
        {
            "a",
            "b",
            "c"
        };
        BufferedUpdates.DeletedTerms actual = new BufferedUpdates.DeletedTerms();
        for (int iter = 0; iter < iters; iter++)
        {
            Dictionary<Term, int> expected = new Dictionary<Term, int>();
            AssertTrue(actual.IsEmpty());
            int termCount = AtLeast(5000);
            int maxBytesNum = Random().NextInt(3) + 1;
            for (int i = 0; i < termCount; i++)
            {
                int byteNum = Random().NextInt(maxBytesNum) + 1;
                byte[] bytes = new byte[byteNum];
                Random().NextBytes(bytes);
                Term term = new Term(fields[Random().NextInt(fields.Length)], new BytesRef(bytes));
                int value = Random().NextInt(10000000);
                expected.Put(term, value);
                actual.Put(term, value);
            }

            AssertEquals(expected.Count, actual.Size());
            foreach (KeyValuePair<Term, int> entry in expected.EntrySet())
            {
                AssertEquals(entry.GetValue(), actual[entry.GetKey()]);
            }

            IList<KeyValuePair<Term, int>> expectedSorted = expected.EntrySet().Stream().Sorted(Map.Entry.ComparingByKey<Term,int>()).ToList();
            IList<KeyValuePair<Term, int>> actualSorted = new List<KeyValuePair<Term, int>>();
            actual.ForEachOrdered<Exception>((((term, docId) =>
            {
                Term copy = new Term(term.field, BytesRef.DeepCopyOf(term.bytes));
                actualSorted.Add(new KeyValuePair<Term, int>(copy, docId));
            })));
            AssertEquals(expectedSorted, actualSorted);
            actual.Clear();
            AssertEquals(0, actual.Size());
            AssertEquals(0, actual.RamBytesUsed());
            AssertNull(actual.GetPool().buffer);
        }
    }
}