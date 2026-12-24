using J2N;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;

namespace Lucene.Queries.Spans;

public class TestSpanNotQuery : LuceneTestCase
{
    public virtual void TestHashcodeEquals()
    {
        SpanTermQuery q1 = new SpanTermQuery(new Term("field", "foo"));
        SpanTermQuery q2 = new SpanTermQuery(new Term("field", "bar"));
        SpanTermQuery q3 = new SpanTermQuery(new Term("field", "baz"));
        SpanNotQuery not1 = new SpanNotQuery(q1, q2);
        SpanNotQuery not2 = new SpanNotQuery(q2, q3);
        QueryUtils.Check(not1);
        QueryUtils.Check(not2);
        QueryUtils.CheckUnequal(not1, not2);
    }

    public virtual void TestDifferentField()
    {
        SpanTermQuery q1 = new SpanTermQuery(new Term("field1", "foo"));
        SpanTermQuery q2 = new SpanTermQuery(new Term("field2", "bar"));
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new SpanNotQuery(q1, q2);
        }));
        AssertTrue(expected.GetMessage().Contains("must have same field"));
    }

    public virtual void TestNoPositions()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Field.Store.NO));
        iw.AddDocument(doc);
        IndexReader ir = iw.GetReader();
        iw.Dispose();
        IndexSearcher @is = new IndexSearcher(ir);
        SpanTermQuery query = new SpanTermQuery(new Term("foo", "bar"));
        SpanTermQuery query2 = new SpanTermQuery(new Term("foo", "baz"));
        InvalidOperationException expected = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            @is.Search(new SpanNotQuery(query, query2), 5);
        }));
        AssertTrue(expected.GetMessage().Contains("was indexed without position data"));
        ir.Dispose();
        dir.Dispose();
    }
}
