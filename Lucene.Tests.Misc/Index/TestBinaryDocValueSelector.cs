using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Misc.Index;

public class TestBinaryDocValueSelector : LuceneTestCase
{
    public virtual void TestRearrangeUsingBinaryDocValueSelector()
    {
        Directory srcDir = NewDirectory();
        CreateIndex(100, 10, srcDir);
        AssertSequentialIndex(srcDir, 100, 10);
        Directory inputDir = NewDirectory();
        CreateIndex(100, 4, inputDir);
        AssertSequentialIndex(inputDir, 100, 4);
        Directory outputDir = NewDirectory();
        IndexRearranger rearranger = new IndexRearranger(inputDir, outputDir, GetIndexWriterConfig(), BinaryDocValueSelector.CreateLiveSelectorsFromIndex("textOrd", srcDir), BinaryDocValueSelector.CreateDeleteSelectorFromIndex("textOrd", srcDir));
        rearranger.Execute();
        AssertSequentialIndex(outputDir, 100, 10);
        outputDir.Dispose();
        inputDir.Dispose();
        srcDir.Dispose();
    }

    public virtual void TestDocumentWithoutKey()
    {
        using (Directory dir = NewDirectory())
        {
            using (IndexWriter w = new IndexWriter(dir, new IndexWriterConfig(null) { MergePolicy = NoMergePolicy.Instance }))
            {
                Document withKey = new Document();
                withKey.Add(new BinaryDocValuesField("textOrd", new BytesRef("1")));
                w.AddDocument(withKey);
                Document withoutKey = new Document();
                withoutKey.Add(new StringField("delete", "yes", Field.Store.No));
                w.AddDocument(withoutKey);
                w.DeleteDocuments(new Term("delete", "yes"));
            }

            InvalidOperationException liveException = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => BinaryDocValueSelector.CreateLiveSelectorsFromIndex("textOrd", dir));
            AssertTrue(liveException.GetMessage().Contains("doesn't have key textOrd"));

            InvalidOperationException deleteException = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => BinaryDocValueSelector.CreateDeleteSelectorFromIndex("textOrd", dir));
            AssertTrue(deleteException.GetMessage().Contains("doesn't have key textOrd"));
        }
    }

    private static void AssertSequentialIndex(Directory dir, int docNum, int segNum)
    {
        IndexReader reader = DirectoryReader.Open(dir);
        long lastOrd = -1;
        for (int i = 0; i < segNum; i++)
        {
            LeafReader leafReader = reader.Leaves[i].Reader;
            NumericDocValues numericDocValues = leafReader.GetNumericDocValues("ord");
            IBits liveDocs = leafReader.LiveDocs;
            AssertNotNull(liveDocs);
            for (int doc = 0; doc < leafReader.MaxDoc; doc++)
            {
                AssertTrue(numericDocValues.AdvanceExact(doc));
                AssertEquals(numericDocValues.LongValue, lastOrd + 1);
                lastOrd = numericDocValues.LongValue;
                AssertEquals(liveDocs[doc], lastOrd % 2 != 0);
            }
        }

        AssertEquals(docNum, lastOrd + 1);
        reader.Dispose();
    }

    private static IndexWriterConfig GetIndexWriterConfig()
    {
        return new IndexWriterConfig(null)
        {
            OpenMode = OpenMode.Create,
            MergePolicy = NoMergePolicy.Instance,
            IndexSort = new Sort(new SortField("ord", SortFieldType.Int))
        };
    }

    private static void CreateIndex(int docNum, int segNum, Directory dir)
    {
        IndexWriter w = new IndexWriter(dir, GetIndexWriterConfig());
        int docPerSeg = (int)Math.Ceiling((double)docNum / segNum);
        for (int i = 0; i < docNum; i++)
        {
            Document doc = new Document();
            doc.Add(new NumericDocValuesField("ord", i));
            doc.Add(new BinaryDocValuesField("textOrd", new BytesRef(Convert.ToString(i))));
            if (i % 2 == 0)
            {
                doc.Add(new StringField("delete", "yes", Field.Store.Yes));
            }

            w.AddDocument(doc);
            if (i % docPerSeg == docPerSeg - 1)
            {
                w.DeleteDocuments(new Term("delete", "yes"));
                w.Commit();
            }
        }

        IndexReader reader = DirectoryReader.Open(w);
        AssertEquals(segNum, reader.Leaves.Count);
        reader.Dispose();
        w.Dispose();
    }
}
