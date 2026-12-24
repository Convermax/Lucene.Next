using J2N;
using Lucene.Search;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestTermStates : LuceneTestCase
{
    public virtual void TestToStringOnNullTermState()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        w.AddDocument(new Lucene.Document.Document());
        IndexReader r = w.GetReader();
        IndexSearcher s = new IndexSearcher(r);
        TermStates states = TermStates.Build(s, new Term("foo", "bar"), Random().NextBoolean());
        AssertEquals("TermStates\n  state=null\n", states.ToString());
        IOUtils.Dispose(r, w, dir);
    }
}
