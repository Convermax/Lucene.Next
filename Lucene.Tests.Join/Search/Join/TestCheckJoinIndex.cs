using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Search.Join;

public class TestCheckJoinIndex : LuceneTestCase
{
    public virtual void TestNoParent()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        int numDocs = TestUtil.NextInt(Random(), 1, 3);
        for (int i = 0; i < numDocs; ++i)
        {
            w.AddDocument(new Document());
        }

        IndexReader reader = w.GetReader();
        w.Dispose();
        IBitSetProducer parentsFilter = new QueryBitSetProducer(MatchNoDocsQuery.Instance);
        try
        {
            ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => CheckJoinIndex.Check(reader, parentsFilter));
        }
        finally
        {
            reader.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestOrphans()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);

        {
            // Add a first valid block
            IList<Document> block = new List<Document>();
            int numChildren = TestUtil.NextInt(Random(), 0, 3);
            for (int i = 0; i < numChildren; ++i)
            {
                block.Add(new Document());
            }

            Document parent = new Document();
            parent.Add(new StringField("parent", "true", Field.Store.No));
            block.Add(parent);
            w.AddDocuments(block);
        }

        {
            // Then a block with no parent
            IList<Document> block = new List<Document>();
            int numChildren = TestUtil.NextInt(Random(), 1, 3);
            for (int i = 0; i < numChildren; ++i)
            {
                block.Add(new Document());
            }

            w.AddDocuments(block);
        }

        IndexReader reader = w.GetReader();
        w.Dispose();
        IBitSetProducer parentsFilter = new QueryBitSetProducer(new TermQuery(new Term("parent", "true")));
        try
        {
            ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => CheckJoinIndex.Check(reader, parentsFilter));
        }
        finally
        {
            reader.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestInconsistentDeletes()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(NoMergePolicy.Instance); // so that deletions don't trigger merges
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);

        IList<Document> block = new List<Document>();
        int numChildren = TestUtil.NextInt(Random(), 1, 3);
        for (int i = 0; i < numChildren; ++i)
        {
            Document doc = new Document();
            doc.Add(new StringField("child", JavaText.Format(i), Field.Store.No));
            block.Add(doc);
        }

        Document parent = new Document();
        parent.Add(new StringField("parent", "true", Field.Store.No));
        block.Add(parent);
        w.AddDocuments(block);

        if (Random().NextBoolean())
        {
            w.DeleteDocuments(new Term("parent", "true"));
        }
        else
        {
            // delete any of the children
            w.DeleteDocuments(new Term("child", JavaText.Format(Random().NextInt(numChildren))));
        }

        IndexReader reader = w.GetReader();
        w.Dispose();

        IBitSetProducer parentsFilter = new QueryBitSetProducer(new TermQuery(new Term("parent", "true")));
        try
        {
            ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => CheckJoinIndex.Check(reader, parentsFilter));
        }
        finally
        {
            reader.Dispose();
            dir.Dispose();
        }
    }
}
