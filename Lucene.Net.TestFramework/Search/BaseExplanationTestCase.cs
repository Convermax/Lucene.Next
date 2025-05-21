using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Tests.Search;
public abstract class BaseExplanationTestCase : LuceneTestCase
{
    protected static IndexSearcher searcher;
    protected static IndexReader reader;
    protected static Org.Apache.Lucene.Store.Directory directory;
    protected static Analyzer analyzer;
    public static readonly string KEY = "KEY";
    // boost on this field is the same as the iterator for the doc
    public static readonly string FIELD = "field";
    // same contents, but no field boost
    public static readonly string ALTFIELD = "alt";
    public static void AfterClassTestExplanations()
    {
        searcher = null;
        reader.Dispose();
        reader = null;
        directory.Dispose();
        directory = null;
        analyzer.Dispose();
        analyzer = null;
    }

    public static void BeforeClassTestExplanations()
    {
        directory = NewDirectory();
        analyzer = new MockAnalyzer(Random());
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(analyzer).SetMergePolicy(NewLogMergePolicy())))
        {
            for (int i = 0; i < docFields.Length; i++)
            {
                writer.AddDocument(CreateDoc(i));
            }

            reader = writer.GetReader();
            searcher = NewSearcher(reader);
        }
    }

    public static Org.Apache.Lucene.Document.Document CreateDoc(int index)
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField(KEY, "" + index, Field.Store.NO));
        doc.Add(new SortedDocValuesField(KEY, new BytesRef("" + index)));
        Org.Apache.Lucene.Document.Field f = NewTextField(FIELD, docFields[index], Field.Store.NO);
        doc.Add(f);
        doc.Add(NewTextField(ALTFIELD, docFields[index], Field.Store.NO));
        return doc;
    }

    protected static readonly string[] docFields = new[]
    {
        "w1 w2 w3 w4 w5",
        "w1 w3 w2 w3 zz",
        "w1 xx w2 yy w3",
        "w1 w3 xx w2 yy w3 zz"
    };
    /// <summary>
    /// check the expDocNrs match and have scores that match the explanations. Query may be randomly
    /// wrapped in a BooleanQuery with a term that matches no documents.
    /// </summary>
    public virtual void Qtest(Query q, int[] expDocNrs)
    {
        if (Random().NextBoolean())
        {
            BooleanQuery.Builder bq = new BooleanQuery.Builder();
            bq.Add(q, BooleanClause.Occur.SHOULD);
            bq.Add(new TermQuery(new Term("NEVER", "MATCH")), BooleanClause.Occur.SHOULD);
            q = bq.Build();
        }

        CheckHits.CheckHitCollector(Random(), q, FIELD, searcher, expDocNrs);
    }

    /// <summary>
    /// Tests a query using qtest after wrapping it with both optB and reqB
    /// </summary>
    /// <remarks>
    /// @see#qtest
    /// @see#reqB
    /// @see#optB
    /// </remarks>
    public virtual void Bqtest(Query q, int[] expDocNrs)
    {
        Qtest(ReqB(q), expDocNrs);
        Qtest(OptB(q), expDocNrs);
    }

    /// <summary>
    /// Convenience subclass of TermsQuery
    /// </summary>
    protected virtual Query MatchTheseItems(int[] terms)
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        foreach (int term in terms)
        {
            query.Add(new BooleanClause(new TermQuery(new Term(KEY, "" + term)), BooleanClause.Occur.SHOULD));
        }

        return query.Build();
    }

    /// <summary>
    /// helper for generating MultiPhraseQueries
    /// </summary>
    public static Term[] Ta(string[] s)
    {
        Term[] t = new Term[s.Length];
        for (int i = 0; i < s.Length; i++)
        {
            t[i] = new Term(FIELD, s[i]);
        }

        return t;
    }

    /// <summary>
    /// MACRO: Wraps a Query in a BooleanQuery so that it is optional, along with a second prohibited
    /// clause which will never match anything
    /// </summary>
    public virtual Query OptB(Query q)
    {
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(q, BooleanClause.Occur.SHOULD);
        bq.Add(new TermQuery(new Term("NEVER", "MATCH")), BooleanClause.Occur.MUST_NOT);
        return bq.Build();
    }

    /// <summary>
    /// MACRO: Wraps a Query in a BooleanQuery so that it is required, along with a second optional
    /// clause which will match everything
    /// </summary>
    public virtual Query ReqB(Query q)
    {
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(q, BooleanClause.Occur.MUST);
        bq.Add(new TermQuery(new Term(FIELD, "w1")), BooleanClause.Occur.SHOULD);
        return bq.Build();
    }
}