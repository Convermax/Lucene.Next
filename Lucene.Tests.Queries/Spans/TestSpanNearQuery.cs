using J2N;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;

namespace Lucene.Queries.Spans;

public class TestSpanNearQuery : LuceneTestCase
{
    public virtual void TestHashcodeEquals()
    {
        SpanTermQuery q1 = new SpanTermQuery(new Term("field", "foo"));
        SpanTermQuery q2 = new SpanTermQuery(new Term("field", "bar"));
        SpanTermQuery q3 = new SpanTermQuery(new Term("field", "baz"));
        SpanNearQuery near1 = new SpanNearQuery(new SpanQuery[] { q1, q2 }, 10, true);
        SpanNearQuery near2 = new SpanNearQuery(new SpanQuery[] { q2, q3 }, 10, true);
        QueryUtils.Check(near1);
        QueryUtils.Check(near2);
        QueryUtils.CheckUnequal(near1, near2);
    }

    public virtual void TestDifferentField()
    {
        SpanTermQuery q1 = new SpanTermQuery(new Term("field1", "foo"));
        SpanTermQuery q2 = new SpanTermQuery(new Term("field2", "bar"));
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new SpanNearQuery(new SpanQuery[] { q1, q2 }, 10, true);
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
            @is.Search(new SpanNearQuery(new SpanQuery[] { query, query2 }, 10, true), 5);
        }));
        AssertTrue(expected.GetMessage().Contains("was indexed without position data"));
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestBuilder()
    {
        // Can't add subclauses from different fields
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            SpanNearQuery.NewOrderedNearQuery("field1").AddClause(new SpanTermQuery(new Term("field2", "term")));
        }));
        // Can't add gaps to unordered queries
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            SpanNearQuery.NewUnorderedNearQuery("field1").AddGap(1);
        }));
    }
}
