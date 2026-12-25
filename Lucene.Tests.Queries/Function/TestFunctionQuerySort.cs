using Lucene.Documents;
using Lucene.Index;
using Lucene.Queries.Function.ValueSources;
using Lucene.Search;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Queries.Function;

public class TestFunctionQuerySort : LuceneTestCase
{
    public virtual void TestOptimizedFieldSourceFunctionSorting()
    {
        // index contents don't matter for this test.
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        IndexReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        bool reverse = Random().NextBoolean();
        ValueSource vs;
        SortField sf, vssf;
        vs = new IntFieldSource("int_field");
        sf = new SortField("int_field", SortFieldType.Int, reverse);
        vssf = vs.GetSortField(reverse);
        AssertEquals(sf, vssf);
        sf = sf.Rewrite(searcher);
        vssf = vssf.Rewrite(searcher);
        AssertEquals(sf, vssf);
        vs = new FloatFieldSource("float_field");
        sf = new SortField("float_field", SortFieldType.Float, reverse);
        vssf = vs.GetSortField(reverse);
        AssertEquals(sf, vssf);
        sf = sf.Rewrite(searcher);
        vssf = vssf.Rewrite(searcher);
        AssertEquals(sf, vssf);
        vs = new DoubleFieldSource("double_field");
        sf = new SortField("double_field", SortFieldType.Double, reverse);
        vssf = vs.GetSortField(reverse);
        AssertEquals(sf, vssf);
        sf = sf.Rewrite(searcher);
        vssf = vssf.Rewrite(searcher);
        AssertEquals(sf, vssf);
        vs = new LongFieldSource("long_field");
        sf = new SortField("long_field", SortFieldType.Long, reverse);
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
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        // depends on docid order
        iwc.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        Document doc = new Document();
        Field field = new StoredField("value", 0);
        Field dvField = new NumericDocValuesField("value", 0);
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
        Query q = MatchAllDocsQuery.Instance;
        TopDocs hits = searcher.Search(q, reader.MaxDoc, orderBy);
        AssertEquals(NUM_VALS, hits.ScoreDocs.Length);
        // Verify that sorting works in general
        int i = 0;
        foreach (ScoreDoc hit in hits.ScoreDocs)
        {
            int valueFromDoc = int.Parse(reader.GetStoredFields().GetDocument(hit.Doc)["value"]);
            AssertEquals(++i, valueFromDoc);
        }

        // Now get hits after hit #2 using IS.searchAfter()
        int afterIdx = 1;
        FieldDoc afterHit = (FieldDoc)hits.ScoreDocs[afterIdx];
        hits = searcher.SearchAfter(afterHit, q, reader.MaxDoc, orderBy);
        // Expected # of hits: NUM_VALS - 2
        AssertEquals(NUM_VALS - (afterIdx + 1), hits.ScoreDocs.Length);
        // Verify that hits are actually "after"
        int afterValue = (int)(double)afterHit.Fields.GetValue(0);
        foreach (ScoreDoc hit in hits.ScoreDocs)
        {
            int val = int.Parse(reader.GetStoredFields().GetDocument(hit.Doc)["value"]);
            AssertTrue(afterValue <= val);
            AssertFalse(hit.Doc == afterHit.Doc);
        }

        reader.Dispose();
        dir.Dispose();
    }
}
