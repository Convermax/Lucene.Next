using Lucene.Documents;
using Lucene.Tests.Index;
using Lucene.Tests.Store;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestCodecHoldsOpenFiles : LuceneTestCase
{
    public virtual void Test()
    {
        BaseDirectoryWrapper d = NewDirectory();
        d.SetCheckIndexOnClose(false);
        // we nuke files, but verify the reader still works
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        int numDocs = AtLeast(100);
        for (int i = 0; i < numDocs; i++)
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(NewField("foo", "bar", TextField.TYPE_NOT_STORED));
            doc.Add(new IntPoint("doc", i));
            doc.Add(new IntPoint("doc2d", i, i));
            doc.Add(new NumericDocValuesField("dv", i));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        w.Commit();
        w.Dispose();
        foreach (string name in d.ListAll())
        {
            d.DeleteFile(name);
        }

        foreach (LeafReaderContext cxt in r.Leaves())
        {
            TestUtil.CheckReader(cxt.Reader());
        }

        r.Dispose();
        d.Dispose();
    }
}
