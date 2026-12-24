using J2N;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;

namespace Lucene.Queries.Spans;

public class TestSpanTermQuery : LuceneTestCase
{
    public virtual void TestHashcodeEquals()
    {
        SpanTermQuery q1 = new SpanTermQuery(new Term("field", "foo"));
        SpanTermQuery q2 = new SpanTermQuery(new Term("field", "bar"));
        QueryUtils.Check(q1);
        QueryUtils.Check(q2);
        QueryUtils.CheckUnequal(q1, q2);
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
        InvalidOperationException expected = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            @is.Search(query, 5);
        }));
        AssertTrue(expected.GetMessage().Contains("was indexed without position data"));
        ir.Dispose();
        dir.Dispose();
    }
}
