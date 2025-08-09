using Lucene.Document;
using Lucene.Index;
using Lucene.Queries.Function.Valuesource;
using Lucene.Search;
using static Lucene.Search.SortField;
using Lucene.Store;
using Lucene.Tests.Index;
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

namespace Lucene.Queries.Function;
public class TestFunctionQuerySort : LuceneTestCase
{
    public virtual void TestOptimizedFieldSourceFunctionSorting()
    {
        // index contents don't matter for this test.
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(null);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        IndexReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        bool reverse = Random().NextBoolean();
        ValueSource vs;
        SortField sf, vssf;
        vs = new IntFieldSource("int_field");
        sf = new SortField("int_field", Lucene.Search.SortField.Type.INT, reverse);
        vssf = vs.GetSortField(reverse);
        AssertEquals(sf, vssf);
        sf = sf.Rewrite(searcher);
        vssf = vssf.Rewrite(searcher);
        AssertEquals(sf, vssf);
        vs = new FloatFieldSource("float_field");
        sf = new SortField("float_field", Lucene.Search.SortField.Type.FLOAT, reverse);
        vssf = vs.GetSortField(reverse);
        AssertEquals(sf, vssf);
        sf = sf.Rewrite(searcher);
        vssf = vssf.Rewrite(searcher);
        AssertEquals(sf, vssf);
        vs = new DoubleFieldSource("double_field");
        sf = new SortField("double_field", Lucene.Search.SortField.Type.DOUBLE, reverse);
        vssf = vs.GetSortField(reverse);
        AssertEquals(sf, vssf);
        sf = sf.Rewrite(searcher);
        vssf = vssf.Rewrite(searcher);
        AssertEquals(sf, vssf);
        vs = new LongFieldSource("long_field");
        sf = new SortField("long_field", Lucene.Search.SortField.Type.LONG, reverse);
        vssf = vs.GetSortField(reverse);
        AssertEquals(sf, vssf);
        sf = sf.Rewrite(searcher);
        vssf = vssf.Rewrite(searcher);
        AssertEquals(sf, vssf);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestSearchAfterWhenSortingByFunctionValues()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(null);
        // depends on docid order
        iwc.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field field = new StoredField("value", 0);
        Lucene.Document.Field dvField = new NumericDocValuesField("value", 0);
        doc.Add(field);
        doc.Add(dvField);
        // Save docs unsorted (decreasing value n, n-1, ...)
        int NUM_VALS = 5;
        for (int val = NUM_VALS; val > 0; val--)
        {
            field.SetIntValue(val);
            dvField.SetLongValue(val);
            writer.AddDocument(doc);
        }

        // Open index
        IndexReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        // Trivial ValueSource function that bypasses single field ValueSource sort optimization
        ValueSource src = new SumFloatFunction(new ValueSource[] { new IntFieldSource("value"), new DoubleConstValueSource(1.0D) });
        // ...and make it a sort criterion
        SortField sf = src.GetSortField(false).Rewrite(searcher);
        Sort orderBy = new Sort(sf);
        // Get hits sorted by our FunctionValues (ascending values)
        Query q = MatchAllDocsQuery.INSTANCE;
        TopDocs hits = searcher.Search(q, reader.MaxDoc(), orderBy);
        AssertEquals(NUM_VALS, hits.scoreDocs.Length);
        // Verify that sorting works in general
        int i = 0;
        foreach (ScoreDoc hit in hits.scoreDocs)
        {
            int valueFromDoc = int.Parse(reader.StoredFields().Document(hit.doc)["value"]);
            AssertEquals(++i, valueFromDoc);
        }

        // Now get hits after hit #2 using IS.searchAfter()
        int afterIdx = 1;
        FieldDoc afterHit = (FieldDoc)(hits.scoreDocs[afterIdx]);
        hits = searcher.SearchAfter(afterHit, q, reader.MaxDoc(), orderBy);
        // Expected # of hits: NUM_VALS - 2
        AssertEquals(NUM_VALS - (afterIdx + 1), hits.scoreDocs.Length);
        // Verify that hits are actually "after"
        int afterValue = (int)((double)(afterHit.fields.GetValue(0)));
        foreach (ScoreDoc hit in hits.scoreDocs)
        {
            int val = int.Parse(reader.StoredFields().Document(hit.doc)["value"]);
            AssertTrue(afterValue <= val);
            AssertFalse(hit.doc == afterHit.doc);
        }

        reader.Dispose();
        dir.Dispose();
    }
}