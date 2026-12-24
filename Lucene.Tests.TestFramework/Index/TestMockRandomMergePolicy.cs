using Lucene.Index;
using Lucene.Tests.Util;

namespace Lucene.Tests.Index;

public class TestMockRandomMergePolicy : LuceneTestCase
{
    public virtual void TestReverseWithParents()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetParentField("_parent"));
        IList<Lucene.Documents.Document> docs = new List<Lucene.Documents.Document>();
        for (int i = 0; i < 5; ++i)
        {
            docs.Add(new Lucene.Documents.Document());
        }

        w.AddDocuments(docs.SubList(0, 2));
        w.AddDocuments(docs.SubList(0, 4));
        w.AddDocuments(docs.SubList(0, 3));
        w.ForceMerge(1);
        w.Dispose();
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        CodecReader codecReader = (CodecReader)(GetOnlyLeafReader(reader));
        Lucene.Index.Sorter.DocMap docMap = MockRandomMergePolicy.Reverse(codecReader);
        AssertEquals(7, docMap.OldToNew(0));
        AssertEquals(8, docMap.OldToNew(1));
        AssertEquals(3, docMap.OldToNew(2));
        AssertEquals(4, docMap.OldToNew(3));
        AssertEquals(5, docMap.OldToNew(4));
        AssertEquals(6, docMap.OldToNew(5));
        AssertEquals(0, docMap.OldToNew(6));
        AssertEquals(1, docMap.OldToNew(7));
        AssertEquals(2, docMap.OldToNew(8));
        AssertEquals(6, docMap.NewToOld(0));
        AssertEquals(7, docMap.NewToOld(1));
        AssertEquals(8, docMap.NewToOld(2));
        AssertEquals(2, docMap.NewToOld(3));
        AssertEquals(3, docMap.NewToOld(4));
        AssertEquals(4, docMap.NewToOld(5));
        AssertEquals(5, docMap.NewToOld(6));
        AssertEquals(0, docMap.NewToOld(7));
        AssertEquals(1, docMap.NewToOld(8));
        reader.Dispose();
        dir.Dispose();
    }
}
