using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Search;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Tests.Util.Automaton;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Automaton;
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
public class TestDocValuesRewriteMethod : LuceneTestCase
{
    protected IndexSearcher searcher;
    private IndexReader reader;
    private Org.Apache.Lucene.Store.Directory dir;
    protected string fieldName;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        fieldName = Random().NextBoolean() ? "field" : ""; // sometimes use an empty string as field name
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.KEYWORD, false)).SetMaxBufferedDocs(TestUtil.NextInt(Random(), 50, 1000)));
        IList<string> terms = new List();
        int num = AtLeast(200);
        for (int i = 0; i < num; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("id", Convert.ToString(i), Field.Store.NO));
            int numTerms = Random().NextInt(4);
            for (int j = 0; j < numTerms; j++)
            {
                string s = TestUtil.RandomUnicodeString(Random());
                doc.Add(NewStringField(fieldName, s, Field.Store.NO));
                doc.Add(new SortedSetDocValuesField(fieldName, new BytesRef(s)));
                doc.Add(SortedSetDocValuesField.IndexedField(fieldName + "_with-skip", new BytesRef(s)));
                terms.Add(s);
            }

            writer.AddDocument(doc);
        }

        if (VERBOSE)
        {
            // utf16 order
            Collections.Sort(terms);
            System.@out.Println("UTF16 order:");
            foreach (string s in terms)
            {
                System.@out.Println("  " + UnicodeUtil.ToHexString(s) + " " + s);
            }
        }

        int numDeletions = Random().NextInt(num / 10);
        for (int i = 0; i < numDeletions; i++)
        {
            writer.DeleteDocuments(new Term("id", Convert.ToString(Random().NextInt(num))));
        }

        reader = writer.GetReader();
        searcher = NewSearcher(reader);
        writer.Dispose();
    }

    public override void TearDown()
    {
        reader.Dispose();
        dir.Dispose();
        base.TearDown();
    }

    /// <summary>
    /// test a bunch of random regular expressions
    /// </summary>
    public virtual void TestRegexps()
    {
        int num = AtLeast(1000);
        for (int i = 0; i < num; i++)
        {
            string reg = AutomatonTestUtil.RandomRegexp(Random());
            if (VERBOSE)
            {
                System.@out.Println("TEST: regexp=" + reg);
            }

            AssertSame(reg);
        }
    }

    /// <summary>
    /// check that the # of hits is the same as if the query is run against the inverted index
    /// </summary>
    protected virtual void AssertSame(string regexp)
    {
        RegexpQuery docValues = new RegexpQuery(new Term(fieldName, regexp), RegExp.NONE, 0, ((name) => null), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT, new DocValuesRewriteMethod());
        RegexpQuery docValuesWithSkip = new RegexpQuery(new Term(fieldName + "_with-skip", regexp), RegExp.NONE, 0, ((name) => null), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT, new DocValuesRewriteMethod());
        RegexpQuery inverted = new RegexpQuery(new Term(fieldName, regexp), RegExp.NONE);
        TopDocs invertedDocs = searcher.Search(inverted, 25);
        TopDocs docValuesDocs = searcher.Search(docValues, 25);
        TopDocs docValuesWithSkipDocs = searcher.Search(docValuesWithSkip, 25);
        CheckHits.CheckEqual(inverted, invertedDocs.scoreDocs, docValuesDocs.scoreDocs);
        CheckHits.CheckEqual(inverted, invertedDocs.scoreDocs, docValuesWithSkipDocs.scoreDocs);
    }

    public virtual void TestEquals()
    {
        {
            RegexpQuery a1 = new RegexpQuery(new Term(fieldName, "[aA]"), RegExp.NONE);
            RegexpQuery a2 = new RegexpQuery(new Term(fieldName, "[aA]"), RegExp.NONE);
            RegexpQuery b = new RegexpQuery(new Term(fieldName, "[bB]"), RegExp.NONE);
            AssertEquals(a1, a2);
            AssertFalse(a1.Equals(b));
        }

        {
            RegexpQuery a1 = new RegexpQuery(new Term(fieldName, "[aA]"), RegExp.NONE, 0, ((name) => null), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT, new DocValuesRewriteMethod());
            RegexpQuery a2 = new RegexpQuery(new Term(fieldName, "[aA]"), RegExp.NONE, 0, ((name) => null), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT, new DocValuesRewriteMethod());
            RegexpQuery b = new RegexpQuery(new Term(fieldName, "[bB]"), RegExp.NONE, 0, ((name) => null), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT, new DocValuesRewriteMethod());
            AssertEquals(a1, a2);
            AssertFalse(a1.Equals(b));
            QueryUtils.Check(a1);
        }
    }
}