using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Search;
public class TestSimpleExplanationsWithFillerDocs : TestSimpleExplanations
{
    /// <summary>
    /// num of empty docs injected between every doc in the index
    /// </summary>
    private static readonly int NUM_FILLER_DOCS = TEST_NIGHTLY ? BooleanScorer.SIZE : 4;
    /// <summary>
    /// num of empty docs injected prior to the first doc in the (main) index
    /// </summary>
    private static int PRE_FILLER_DOCS;
    /// <summary>
    /// If non-null then the filler docs are not empty, and need to be filtered out from queries using
    /// this as both field name &amp; field value
    /// </summary>
    public static string EXTRA = null;
    private static readonly Org.Apache.Lucene.Document.Document EMPTY_DOC = new Org.Apache.Lucene.Document.Document();
    /// <summary>
    /// Replaces the index created by our superclass with a new one that includes a lot of docs filler
    /// docs. {@link #qtest} will account for these extra filler docs.
    /// </summary>
    /// <remarks>@see#qtest</remarks>
    public static void ReplaceIndex()
    {
        EXTRA = Random().NextBoolean() ? null : "extra";
        PRE_FILLER_DOCS = TestUtil.NextInt(Random(), 0, (NUM_FILLER_DOCS / 2));
        // free up what our super class created that we won't be using
        reader.Dispose();
        directory.Dispose();
        directory = NewDirectory();
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(analyzer).SetMergePolicy(NewLogMergePolicy())))
        {
            for (int filler = 0; filler < PRE_FILLER_DOCS; filler++)
            {
                writer.AddDocument(MakeFillerDoc());
            }

            for (int i = 0; i < docFields.Length; i++)
            {
                writer.AddDocument(CreateDoc(i));
                for (int filler = 0; filler < NUM_FILLER_DOCS; filler++)
                {
                    writer.AddDocument(MakeFillerDoc());
                }
            }

            reader = writer.GetReader();
            searcher = NewSearcher(reader);
        }
    }

    private static Org.Apache.Lucene.Document.Document MakeFillerDoc()
    {
        if (null == EXTRA)
        {
            return EMPTY_DOC;
        }

        Org.Apache.Lucene.Document.Document doc = CreateDoc(TestUtil.NextInt(Random(), 0, docFields.Length - 1));
        doc.Add(NewStringField(EXTRA, EXTRA, Field.Store.NO));
        return doc;
    }

    /// <summary>
    /// Adjusts <code>expDocNrs</code> based on the filler docs injected in the index, and if
    /// neccessary wraps the <code>q</code> in a BooleanQuery that will filter out all filler docs
    /// using the {@link #EXTRA} field.
    /// </summary>
    /// <remarks>@see#replaceIndex</remarks>
    public override void Qtest(Query q, int[] expDocNrs)
    {
        expDocNrs = ArrayUtil.CopyArray(expDocNrs);
        for (int i = 0; i < expDocNrs.Length; i++)
        {
            expDocNrs[i] = PRE_FILLER_DOCS + ((NUM_FILLER_DOCS + 1) * expDocNrs[i]);
        }

        if (null != EXTRA)
        {
            BooleanQuery.Builder builder = new BooleanQuery.Builder();
            builder.Add(new BooleanClause(q, BooleanClause.Occur.MUST));
            builder.Add(new BooleanClause(new TermQuery(new Term(EXTRA, EXTRA)), BooleanClause.Occur.MUST_NOT));
            q = builder.Build();
        }

        base.Qtest(q, expDocNrs);
    }

    public override void TestMA1()
    {
        Assume.AssumeNotNull("test is not viable with empty filler docs", EXTRA);
        base.TestMA1();
    }

    public override void TestMA2()
    {
        Assume.AssumeNotNull("test is not viable with empty filler docs", EXTRA);
        base.TestMA2();
    }
}