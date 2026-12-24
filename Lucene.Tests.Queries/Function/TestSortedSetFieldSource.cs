using J2N;
using Lucene.Document;
using Lucene.Index;
using Lucene.Queries.Function.Valuesource;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Queries.Function;

public class TestSortedSetFieldSource : LuceneTestCase
{
    public virtual void TestSimple()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.INSTANCE); // prevent merges for this test
        // generate few segments
        conf.SetMaxBufferedDocs(2);
        // prevent merges for this test
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", new BytesRef("baz")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", new BytesRef("foo")));
        doc.Add(new SortedSetDocValuesField("value", new BytesRef("bar")));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Dispose();
        Lucene.Index.DirectoryReader ir = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(ir);
        LeafReader ar = GetOnlyLeafReader(ir);
        ValueSource vs = new SortedSetFieldSource("value");
        FunctionValues values = vs.GetValues(Collections.EmptyMap<object, object>(), ar.GetContext());
        AssertEquals("baz", values.StrVal(0));
        AssertEquals("bar", values.StrVal(1));
        // test SortField optimization
        bool reverse = Random().NextBoolean();
        SortField vssf = vs.GetSortField(reverse);
        SortField sf = new SortedSetSortField("value", reverse);
        AssertEquals(sf, vssf);
        vssf = vssf.Rewrite(searcher);
        sf = sf.Rewrite(searcher);
        AssertEquals(sf, vssf);
        // test scorer
        vs = new SortedSetFieldSource("value");
        values = vs.GetValues(Collections.EmptyMap<object, object>(), ar.GetContext());
        ValueSourceScorer vss = values.GetRangeScorer(ar.GetContext(), "a", "z", true, true);
        DocIdSetIterator iterator = vss.GetEnumerator();
        AssertEquals("baz", values.StrVal(iterator.NextDoc()));
        AssertEquals("bar", values.StrVal(iterator.NextDoc()));
        ir.Dispose();
        dir.Dispose();
    }
}
