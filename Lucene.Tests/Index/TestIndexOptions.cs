using Lucene.Documents;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestIndexOptions : LuceneTestCase
{
    public virtual void TestChangeIndexOptionsViaAddDocument()
    {
        foreach (IndexOptions from in Enum.GetValues<IndexOptions>())
        {
            foreach (IndexOptions to in Enum.GetValues<IndexOptions>())
            {
                DoTestChangeIndexOptionsViaAddDocument(from, to, false);
            }
        }
    }

    private void DoTestChangeIndexOptionsViaAddDocument(IndexOptions from, IndexOptions to, bool freeze)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType ft1 = new FieldType(TextField.TYPE_STORED);
        ft1.SetIndexOptions(from);
        if (freeze)
            ft1.Freeze();
        w.AddDocument(Collections.Singleton(new Lucene.Documents.Field("foo", "bar", ft1)));
        FieldType ft2 = new FieldType(TextField.TYPE_STORED);
        ft2.SetIndexOptions(to);
        if (freeze)
            ft2.Freeze();
        if (from == to)
        {
            // no exception
            w.AddDocument(Collections.Singleton(new Lucene.Documents.Field("foo", "bar", ft2)));
        }
        else
        {
            ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddDocument(Collections.Singleton(new Lucene.Documents.Field("foo", "bar", ft2)))));
            AssertEquals("Inconsistency of field data structures across documents for field [foo] of doc [1]." + " index options: expected '" + from + "', but it has '" + to + "'.", e.GetMessage());
        }

        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestChangeIndexOptionsViaAddIndexesCodecReader()
    {
        foreach (IndexOptions from in Enum.GetValues<IndexOptions>())
        {
            foreach (IndexOptions to in Enum.GetValues<IndexOptions>())
            {
                DoTestChangeIndexOptionsAddIndexesCodecReader(from, to);
            }
        }
    }

    private void DoTestChangeIndexOptionsAddIndexesCodecReader(IndexOptions from, IndexOptions to)
    {
        Lucene.Store.Directory dir1 = NewDirectory();
        Lucene.Index.IndexWriter w1 = new Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig());
        FieldType ft1 = new FieldType(TextField.TYPE_STORED);
        ft1.SetIndexOptions(from);
        w1.AddDocument(Collections.Singleton(new Lucene.Documents.Field("foo", "bar", ft1)));
        Lucene.Store.Directory dir2 = NewDirectory();
        Lucene.Index.IndexWriter w2 = new Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig());
        FieldType ft2 = new FieldType(TextField.TYPE_STORED);
        ft2.SetIndexOptions(to);
        w2.AddDocument(Collections.Singleton(new Lucene.Documents.Field("foo", "bar", ft2)));
        using (CodecReader cr = (CodecReader)(GetOnlyLeafReader(DirectoryReader.Open(w2))))
        {
            if (from == to)
            {
                // no exception
                w1.AddIndexes(cr);
                w1.ForceMerge(1);
                using (LeafReader r = GetOnlyLeafReader(DirectoryReader.Open(w1)))
                {
                    IndexOptions expected = from == IndexOptions.NONE ? to : from;
                    AssertEquals(expected, r.GetFieldInfos().FieldInfo("foo").GetIndexOptions());
                }
            }
            else
            {
                ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w1.AddIndexes(cr)));
                AssertEquals("cannot change field \"foo\" from index options=" + from + " to inconsistent index options=" + to, e.GetMessage());
            }
        }

        IOUtils.Dispose(w1, w2, dir1, dir2);
    }

    public virtual void TestChangeIndexOptionsViaAddIndexesDirectory()
    {
        foreach (IndexOptions from in Enum.GetValues<IndexOptions>())
        {
            foreach (IndexOptions to in Enum.GetValues<IndexOptions>())
            {
                DoTestChangeIndexOptionsAddIndexesDirectory(from, to);
            }
        }
    }

    private void DoTestChangeIndexOptionsAddIndexesDirectory(IndexOptions from, IndexOptions to)
    {
        Lucene.Store.Directory dir1 = NewDirectory();
        Lucene.Index.IndexWriter w1 = new Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig());
        FieldType ft1 = new FieldType(TextField.TYPE_STORED);
        ft1.SetIndexOptions(from);
        w1.AddDocument(Collections.Singleton(new Lucene.Documents.Field("foo", "bar", ft1)));
        Lucene.Store.Directory dir2 = NewDirectory();
        Lucene.Index.IndexWriter w2 = new Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig());
        FieldType ft2 = new FieldType(TextField.TYPE_STORED);
        ft2.SetIndexOptions(to);
        w2.AddDocument(Collections.Singleton(new Lucene.Documents.Field("foo", "bar", ft2)));
        w2.Dispose();
        if (from == to)
        {
            // no exception
            w1.AddIndexes(dir2);
            w1.ForceMerge(1);
            using (LeafReader r = GetOnlyLeafReader(DirectoryReader.Open(w1)))
            {
                IndexOptions expected = from == IndexOptions.NONE ? to : from;
                AssertEquals(expected, r.GetFieldInfos().FieldInfo("foo").GetIndexOptions());
            }
        }
        else
        {
            ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w1.AddIndexes(dir2)));
            AssertEquals("cannot change field \"foo\" from index options=" + from + " to inconsistent index options=" + to, e.GetMessage());
        }

        IOUtils.Dispose(w1, dir1, dir2);
    }

    public virtual void TestChangeIndexOptionsViaAddDocumentFrozenFieldType()
    {
        foreach (IndexOptions from in Enum.GetValues<IndexOptions>())
        {
            foreach (IndexOptions to in Enum.GetValues<IndexOptions>())
            {
                DoTestChangeIndexOptionsViaAddDocument(from, to, true);
            }
        }
    }

    public virtual void TestSameFrozenFieldTypeAcrossManyDocuments()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType ft = new FieldType(TextField.TYPE_STORED);
        ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        ft.Freeze();
        int numDocs = AtLeast(100);
        for (int i = 0; i < numDocs; i++)
        {
            w.AddDocument(Collections.Singleton(new Lucene.Documents.Field("foo", "bar" + i, ft)));
        }

        w.ForceMerge(1);
        using (LeafReader r = GetOnlyLeafReader(DirectoryReader.Open(w)))
        {
            AssertEquals(numDocs, r.MaxDoc());
            AssertEquals(IndexOptions.DOCS_AND_FREQS, r.GetFieldInfos().FieldInfo("foo").GetIndexOptions());
        }

        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestMultiValuedFieldSameFrozenFieldType()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType ft = new FieldType(TextField.TYPE_STORED);
        ft.Freeze();
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new Lucene.Documents.Field("foo", "bar1", ft));
        doc.Add(new Lucene.Documents.Field("foo", "bar2", ft));
        doc.Add(new Lucene.Documents.Field("foo", "bar3", ft));
        w.AddDocument(doc);
        using (LeafReader r = GetOnlyLeafReader(DirectoryReader.Open(w)))
        {
            AssertEquals(1, r.MaxDoc());
            AssertEquals(3, r.StoredFields().Document(0).GetValues("foo").Length);
        }

        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestMultiValuedFieldMixedFrozenAndUnfrozenCompatibleTypes()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType frozenFt = new FieldType(TextField.TYPE_STORED);
        frozenFt.Freeze();
        // Unfrozen copy with same settings
        FieldType unfrozenFt = new FieldType(TextField.TYPE_STORED);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new Lucene.Documents.Field("foo", "bar1", frozenFt));
        doc.Add(new Lucene.Documents.Field("foo", "bar2", unfrozenFt));
        w.AddDocument(doc);
        using (LeafReader r = GetOnlyLeafReader(DirectoryReader.Open(w)))
        {
            AssertEquals(1, r.MaxDoc());
            AssertEquals(2, r.StoredFields().Document(0).GetValues("foo").Length);
        }

        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestMultiValuedFieldMixedFrozenIncompatibleTypes()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType frozenFt = new FieldType(TextField.TYPE_STORED);
        frozenFt.SetIndexOptions(IndexOptions.DOCS);
        frozenFt.Freeze();
        FieldType differentFt = new FieldType(TextField.TYPE_STORED);
        differentFt.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        differentFt.Freeze();
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new Lucene.Documents.Field("foo", "bar1", frozenFt));
        doc.Add(new Lucene.Documents.Field("foo", "bar2", differentFt));
        // throw exception because of intra-document inconsistency
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddDocument(doc)));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("index options"));
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestFrozenFieldTypeTransitionAcrossDocuments()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // First doc uses one frozen type
        FieldType ft1 = new FieldType(TextField.TYPE_STORED);
        ft1.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        ft1.Freeze();
        w.AddDocument(Collections.Singleton(new Lucene.Documents.Field("foo", "bar", ft1)));
        // Second doc uses a different frozen type with different options — must fail
        FieldType ft2 = new FieldType(TextField.TYPE_STORED);
        ft2.SetIndexOptions(IndexOptions.DOCS);
        ft2.Freeze();
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddDocument(Collections.Singleton(new Lucene.Documents.Field("foo", "bar", ft2)))));
        AssertEquals("Inconsistency of field data structures across documents for field [foo] of doc [1]." + " index options: expected '" + IndexOptions.DOCS_AND_FREQS + "', but it has '" + IndexOptions.DOCS + "'.", e.GetMessage());
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestFrozenFieldTypeCacheRestabilizes()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // Two distinct frozen FieldType instances with identical settings
        FieldType ftA = new FieldType(TextField.TYPE_STORED);
        ftA.Freeze();
        FieldType ftB = new FieldType(TextField.TYPE_STORED);
        ftB.Freeze();
        // different instances
        if (Asserts.Enabled && !(ftA != ftB))
            throw new InvalidOperationException("ftA!=ftB");
        // First batch with ftA
        for (int i = 0; i < 10; i++)
        {
            w.AddDocument(Collections.Singleton(new Lucene.Documents.Field("foo", "val" + i, ftA)));
        }

        // Switch to ftB (same schema, different instance) — triggers cache invalidation + restabilize
        for (int i = 10; i < 20; i++)
        {
            w.AddDocument(Collections.Singleton(new Lucene.Documents.Field("foo", "val" + i, ftB)));
        }

        // Switch back to ftA
        for (int i = 20; i < 30; i++)
        {
            w.AddDocument(Collections.Singleton(new Lucene.Documents.Field("foo", "val" + i, ftA)));
        }

        // just in case we had a random flush
        w.ForceMerge(1);
        using (LeafReader r = GetOnlyLeafReader(DirectoryReader.Open(w)))
        {
            AssertEquals(30, r.MaxDoc());
        }

        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestFrozenFieldTypeAcrossSegments()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType ft = new FieldType(TextField.TYPE_STORED);
        ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        ft.Freeze();
        // Index several docs in the first segment using the frozen fast-path
        for (int i = 0; i < 10; i++)
        {
            w.AddDocument(Collections.Singleton(new Lucene.Documents.Field("foo", "val" + i, ft)));
        }

        w.Commit();
        // Same frozen type in a new segment — should succeed
        for (int i = 10; i < 20; i++)
        {
            w.AddDocument(Collections.Singleton(new Lucene.Documents.Field("foo", "val" + i, ft)));
        }

        w.Commit();
        using (Lucene.Index.DirectoryReader r = DirectoryReader.Open(w))
        {
            AssertEquals(20, r.NumDocs());
        }

        // Different frozen type in a third segment — must fail against global field infos
        FieldType ft2 = new FieldType(TextField.TYPE_STORED);
        ft2.SetIndexOptions(IndexOptions.DOCS);
        ft2.Freeze();
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddDocument(Collections.Singleton(new Lucene.Documents.Field("foo", "bar", ft2)))));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("index options"));
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestMultiValueForcesDeoptimization()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType ftA = new FieldType(TextField.TYPE_STORED);
        ftA.Freeze();
        // same schema, different instance
        FieldType ftB = new FieldType(TextField.TYPE_STORED);
        ftB.Freeze();
        // Doc 0
        w.AddDocument(Collections.Singleton(new Lucene.Documents.Field("foo", "val0", ftA)));
        // Doc 1
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new Lucene.Documents.Field("foo", "val1a", ftA));
        doc.Add(new Lucene.Documents.Field("foo", "val1b", ftB));
        w.AddDocument(doc);
        // Doc 2
        w.AddDocument(Collections.Singleton(new Lucene.Documents.Field("foo", "val2", ftB)));
        // Doc 3
        w.AddDocument(Collections.Singleton(new Lucene.Documents.Field("foo", "val3", ftB)));
        w.ForceMerge(1);
        using (LeafReader r = GetOnlyLeafReader(DirectoryReader.Open(w)))
        {
            AssertEquals(4, r.MaxDoc());
        }

        // Doc 4: multi-valued with incompatible frozen type — must fail
        FieldType ftC = new FieldType(TextField.TYPE_STORED);
        ftC.SetStoreTermVectors(true);
        ftC.Freeze();
        Lucene.Documents.Document doc4 = new Lucene.Documents.Document();
        doc4.Add(new Lucene.Documents.Field("foo", "val4a", ftB));
        doc4.Add(new Lucene.Documents.Field("foo", "val4b", ftC));
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddDocument(doc4)));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("store term vector"));
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestFrozenFieldTypeInDocumentBlock()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetParentField("__parent");
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        FieldType ft = new FieldType(TextField.TYPE_STORED);
        ft.Freeze();
        IList<Lucene.Documents.Document> block = new List<Lucene.Documents.Document>();
        for (int i = 0; i < 5; i++)
        {
            Lucene.Documents.Document child = new Lucene.Documents.Document();
            child.Add(new Lucene.Documents.Field("foo", "child" + i, ft));
            block.Add(child);
        }

        Lucene.Documents.Document parent = new Lucene.Documents.Document();
        parent.Add(new Lucene.Documents.Field("foo", "parent", ft));
        block.Add(parent);
        w.AddDocuments(block);
        using (LeafReader r = GetOnlyLeafReader(DirectoryReader.Open(w)))
        {
            AssertEquals(6, r.MaxDoc());
        }

        w.Dispose();
        dir.Dispose();
    }
}
