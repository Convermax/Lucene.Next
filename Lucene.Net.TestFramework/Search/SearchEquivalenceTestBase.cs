using Lucene.Analysis;
using Lucene.Document;
using Lucene.Index;
using static Lucene.Search.BooleanClause;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
using Lucene.Util.Automaton;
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

namespace Lucene.Tests.Search;
[SuppressCodecs("SimpleText")]
public abstract class SearchEquivalenceTestBase : LuceneTestCase
{
    protected static IndexSearcher s1, s2;
    protected static Lucene.Store.Directory directory;
    protected static IndexReader reader;
    protected static Analyzer analyzer;
    // we always pick a character as a stopword
    protected static string stopword;
    [BeforeClass]
    public static void BeforeClass()
    {
        Random random = Random();
        directory = NewDirectory();
        stopword = "" + RandomChar();
        CharacterRunAutomaton stopset = new CharacterRunAutomaton(Automata.MakeString(stopword));
        analyzer = new MockAnalyzer(random, MockTokenizer.WHITESPACE, false, stopset);
        RandomIndexWriter iw = new RandomIndexWriter(random, directory, analyzer);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field id = new StringField("id", "", Field.Store.NO);
        Lucene.Document.Field field = new TextField("field", "", Field.Store.NO);
        doc.Add(id);
        doc.Add(field);
        // index some docs
        int numDocs = TEST_NIGHTLY ? AtLeast(1000) : AtLeast(100);
        for (int i = 0; i < numDocs; i++)
        {
            id.SetStringValue(Convert.ToString(i));
            field.SetStringValue(RandomFieldContents());
            iw.AddDocument(doc);
        }

        // delete some docs
        int numDeletes = numDocs / 20;
        for (int i = 0; i < numDeletes; i++)
        {
            Term toDelete = new Term("id", Convert.ToString(random.NextInt(numDocs)));
            if (random.NextBoolean())
            {
                iw.DeleteDocuments(toDelete);
            }
            else
            {
                iw.DeleteDocuments(new TermQuery(toDelete));
            }
        }

        reader = iw.GetReader();
        s1 = NewSearcher(reader);
        // Disable the query cache, which converts two-phase iterators to normal iterators, while we
        // want to make sure two-phase iterators are exercised.
        s1.SetQueryCache(null);
        s2 = NewSearcher(reader);
        s2.SetQueryCache(null);
        iw.Dispose();
    }

    [AfterClass]
    public static void AfterClass()
    {
        reader.Dispose();
        directory.Dispose();
        analyzer.Dispose();
        reader = null;
        directory = null;
        analyzer = null;
        s1 = s2 = null;
    }

    /// <summary>
    /// populate a field with random contents. terms should be single characters in lowercase (a-z)
    /// tokenization can be assumed to be on whitespace.
    /// </summary>
    internal static string RandomFieldContents()
    {
        StringBuilder sb = new StringBuilder();
        int numTerms = Random().NextInt(15);
        for (int i = 0; i < numTerms; i++)
        {
            if (sb.Length() > 0)
            {
                // whitespace
                sb.Append(' ');
            }

            sb.Append(RandomChar());
        }

        return sb.ToString();
    }

    /// <summary>
    /// returns random character (a-z)
    /// </summary>
    internal static char RandomChar()
    {
        char c = (char)(TestUtil.NextInt(Random(), 'a', 'z'));
        if (Random().NextBoolean())
        {
            // bias towards earlier chars, so that chars have a ~ zipfian distribution with earlier chars
            // having a higher frequency
            c = (char)(TestUtil.NextInt(Random(), 'a', c));
        }

        return c;
    }

    /// <summary>
    /// returns a term suitable for searching. terms are single characters in lowercase (a-z)
    /// </summary>
    protected virtual Term RandomTerm()
    {
        return new Term("field", "" + RandomChar());
    }

    /// <summary>
    /// Returns a random filter over the document set
    /// </summary>
    protected virtual Query RandomFilter()
    {
        Query query;
        if (Random().NextBoolean())
        {
            query = TermRangeQuery.NewStringRange("field", "a", "" + RandomChar(), true, true);
        }
        else
        {
            // use a query with a two-phase approximation
            PhraseQuery phrase = new PhraseQuery(100, "field", "" + RandomChar(), "" + RandomChar());
            query = phrase;
        }

        return query;
    }

    /// <summary>
    /// Asserts that the documents returned by <code>q1</code> are the same as of those returned by
    /// <code>q2</code>
    /// </summary>
    public virtual void AssertSameSet(Query q1, Query q2)
    {
        AssertSubsetOf(q1, q2);
        AssertSubsetOf(q2, q1);
    }

    /// <summary>
    /// Asserts that the documents returned by <code>q1</code> are a subset of those returned by <code>
    /// q2</code>
    /// </summary>
    public virtual void AssertSubsetOf(Query q1, Query q2)
    {
        // test without a filter
        AssertSubsetOf(q1, q2, null);
        // test with some filters (this will sometimes cause advance'ing enough to test it)
        int numFilters = TEST_NIGHTLY ? AtLeast(10) : AtLeast(3);
        for (int i = 0; i < numFilters; i++)
        {
            Query filter = RandomFilter();
            // incorporate the filter in different ways.
            AssertSubsetOf(q1, q2, filter);
            AssertSubsetOf(FilteredQuery(q1, filter), FilteredQuery(q2, filter), null);
        }
    }

    /// <summary>
    /// Asserts that the documents returned by <code>q1</code> are a subset of those returned by <code>
    /// q2</code>.
    /// 
    /// <p>Both queries will be filtered by <code>filter</code>
    /// </summary>
    protected virtual void AssertSubsetOf(Query q1, Query q2, Query filter)
    {
        QueryUtils.Check(q1);
        QueryUtils.Check(q2);
        if (filter != null)
        {
            q1 = new BooleanQuery.Builder().Add(q1, Occur.MUST).Add(filter, Occur.FILTER).Build();
            q2 = new BooleanQuery.Builder().Add(q2, Occur.MUST).Add(filter, Occur.FILTER).Build();
        }

        // we test both INDEXORDER and RELEVANCE because we want to test needsScores=true/false
        foreach (Sort sort in new Sort[]
        {
            Sort.INDEXORDER,
            Sort.RELEVANCE
        }

        )
        {
            // not efficient, but simple!
            TopDocs td1 = s1.Search(q1, reader.MaxDoc(), sort);
            TopDocs td2 = s2.Search(q2, reader.MaxDoc(), sort);
            AssertTrue("too many hits: " + td1.totalHits.Value() + " > " + td2.totalHits.Value(), td1.totalHits.Value() <= td2.totalHits.Value());
            // fill the superset into a bitset
            Lucene.Util.BitSet bitset = new Lucene.Util.BitSet();
            for (int i = 0; i < td2.scoreDocs.Length; i++)
            {
                bitset.Set(td2.scoreDocs[i].doc);
            }

            // check in the subset, that every bit was set by the super
            for (int i = 0; i < td1.scoreDocs.Length; i++)
            {
                AssertTrue(bitset[td1.scoreDocs[i].doc]);
            }
        }
    }

    /// <summary>
    /// Assert that two queries return the same documents and with the same scores.
    /// </summary>
    protected virtual void AssertSameScores(Query q1, Query q2)
    {
        AssertSameSet(q1, q2);
        AssertSameScores(q1, q2, null);
        // also test with some filters to test advancing
        int numFilters = TEST_NIGHTLY ? AtLeast(10) : AtLeast(3);
        for (int i = 0; i < numFilters; i++)
        {
            Query filter = RandomFilter();
            // incorporate the filter in different ways.
            AssertSameScores(q1, q2, filter);
            AssertSameScores(FilteredQuery(q1, filter), FilteredQuery(q2, filter), null);
        }
    }

    protected virtual void AssertSameScores(Query q1, Query q2, Query filter)
    {
        // not efficient, but simple!
        if (filter != null)
        {
            q1 = new BooleanQuery.Builder().Add(q1, Occur.MUST).Add(filter, Occur.FILTER).Build();
            q2 = new BooleanQuery.Builder().Add(q2, Occur.MUST).Add(filter, Occur.FILTER).Build();
        }

        TopDocs td1 = s1.Search(q1, reader.MaxDoc());
        TopDocs td2 = s2.Search(q2, reader.MaxDoc());
        AssertEquals(td1.totalHits.Value(), td2.totalHits.Value());
        for (int i = 0; i < td1.scoreDocs.Length; ++i)
        {
            AssertEquals(td1.scoreDocs[i].doc, td2.scoreDocs[i].doc);
            AssertEquals(td1.scoreDocs[i].score, td2.scoreDocs[i].score, 10E-5);
        }
    }

    protected virtual Query FilteredQuery(Query query, Query filter)
    {
        return new BooleanQuery.Builder().Add(query, Occur.MUST).Add(filter, Occur.FILTER).Build();
    }
}