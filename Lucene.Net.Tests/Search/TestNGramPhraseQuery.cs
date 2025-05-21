using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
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
public class TestNGramPhraseQuery : LuceneTestCase
{
    private static IndexReader reader;
    private static Org.Apache.Lucene.Store.Directory directory;
    private static IndexSearcher searcher;
    public static void BeforeClass()
    {
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        writer.Dispose();
        reader = DirectoryReader.Open(directory);
        searcher = new IndexSearcher(reader);
    }

    public static void AfterClass()
    {
        reader.Dispose();
        reader = null;
        directory.Dispose();
        directory = null;
    }

    public virtual void TestRewrite()
    {
        // bi-gram test ABC => AB/BC => AB/BC
        NGramPhraseQuery pq1 = new NGramPhraseQuery(2, new PhraseQuery("f", "AB", "BC"));
        Query q = pq1.Rewrite(searcher);
        AssertSame(q.Rewrite(searcher), q);
        PhraseQuery rewritten1 = (PhraseQuery)(q);
        AssertArrayEquals(new Term[] { new Term("f", "AB"), new Term("f", "BC") }, rewritten1.GetTerms());
        AssertArrayEquals(new int[] { 0, 1 }, rewritten1.GetPositions());
        // bi-gram test ABCD => AB/BC/CD => AB//CD
        NGramPhraseQuery pq2 = new NGramPhraseQuery(2, new PhraseQuery("f", "AB", "BC", "CD"));
        q = pq2.Rewrite(searcher);
        AssertTrue(q is PhraseQuery);
        AssertNotSame(pq2, q);
        PhraseQuery rewritten2 = (PhraseQuery)(q);
        AssertArrayEquals(new Term[] { new Term("f", "AB"), new Term("f", "CD") }, rewritten2.GetTerms());
        AssertArrayEquals(new int[] { 0, 2 }, rewritten2.GetPositions());
        // tri-gram test ABCDEFGH => ABC/BCD/CDE/DEF/EFG/FGH => ABC///DEF//FGH
        NGramPhraseQuery pq3 = new NGramPhraseQuery(3, new PhraseQuery("f", "ABC", "BCD", "CDE", "DEF", "EFG", "FGH"));
        q = pq3.Rewrite(searcher);
        AssertTrue(q is PhraseQuery);
        AssertNotSame(pq3, q);
        PhraseQuery rewritten3 = (PhraseQuery)(q);
        AssertArrayEquals(new Term[] { new Term("f", "ABC"), new Term("f", "DEF"), new Term("f", "FGH") }, rewritten3.GetTerms());
        AssertArrayEquals(new int[] { 0, 3, 5 }, rewritten3.GetPositions());
    }
}