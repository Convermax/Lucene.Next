using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using static Lucene.Index.IndexWriterConfig;

namespace Lucene.Index;

public class TestParallelReaderEmptyIndex : LuceneTestCase
{
    /// <summary>
    /// Creates two empty indexes and wraps a ParallelReader around. Adding this reader to a new index
    /// should not throw any exception.
    /// </summary>
    public virtual void TestEmptyIndex()
    {
        Directory rd1 = NewDirectory();
        IndexWriter iw = new IndexWriter(rd1, NewIndexWriterConfig(new MockAnalyzer(Random())));
        iw.Dispose();
        // create a copy:
        Directory rd2 = NewDirectory(rd1);
        Directory rdOut = NewDirectory();
        IndexWriter iwOut = new IndexWriter(rdOut, NewIndexWriterConfig(new MockAnalyzer(Random())));
        // add a readerless parallel reader
        iwOut.AddIndexes(SlowCodecReaderWrapper.Wrap(new ParallelLeafReader()));
        iwOut.ForceMerge(1);
        ParallelCompositeReader cpr = new ParallelCompositeReader(DirectoryReader.Open(rd1), DirectoryReader.Open(rd2));
        // When unpatched, Lucene crashes here with a NoSuchElementException (caused by
        // ParallelTermEnum)
        IList<CodecReader> leaves = new List<CodecReader>();
        foreach (LeafReaderContext leaf in cpr.Leaves())
        {
            leaves.Add(SlowCodecReaderWrapper.Wrap(leaf.Reader()));
        }

        iwOut.AddIndexes(leaves.ToArray());
        iwOut.ForceMerge(1);
        iwOut.Dispose();
        rdOut.Dispose();
        rd1.Dispose();
        rd2.Dispose();
    }

    /// <summary>
    /// This method creates an empty index (numFields=0, numDocs=0) but is marked to have TermVectors.
    /// Adding this index to another index should not throw any exception.
    /// </summary>
    public virtual void TestEmptyIndexWithVectors()
    {
        Directory rd1 = NewDirectory();
        {
            if (VERBOSE)
            {
                JavaSystem.@out.Println("\nTEST: make 1st writer");
            }

            IndexWriter iw = new IndexWriter(rd1, NewIndexWriterConfig(new MockAnalyzer(Random())));
            Document doc = new Document();
            Field idField = NewTextField("id", "", Field.Store.NO);
            doc.Add(idField);
            FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
            customType.SetStoreTermVectors(true);
            doc.Add(NewField("test", "", customType));
            idField.SetStringValue("1");
            iw.AddDocument(doc);
            doc.Add(NewField("test", "", customType));
            idField.SetStringValue("2");
            iw.AddDocument(doc);
            iw.Dispose();
            IndexWriterConfig dontMergeConfig = new IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
            if (VERBOSE)
            {
                JavaSystem.@out.Println("\nTEST: make 2nd writer");
            }

            IndexWriter writer = new IndexWriter(rd1, dontMergeConfig);
            writer.DeleteDocuments(new Term("id", "1"));
            writer.Dispose();
            IndexReader ir = DirectoryReader.Open(rd1);
            AssertEquals(2, ir.MaxDoc());
            AssertEquals(1, ir.NumDocs());
            ir.Dispose();
            iw = new IndexWriter(rd1, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
            iw.ForceMerge(1);
            iw.Dispose();
        }

        Directory rd2 = NewDirectory();
        {
            IndexWriter iw = new IndexWriter(rd2, NewIndexWriterConfig(new MockAnalyzer(Random())));
            Document doc = new Document();
            iw.AddDocument(doc);
            iw.Dispose();
        }

        Directory rdOut = NewDirectory();
        IndexWriter iwOut = new IndexWriter(rdOut, NewIndexWriterConfig(new MockAnalyzer(Random())));
        DirectoryReader reader1 = DirectoryReader.Open(rd1);
        DirectoryReader reader2 = DirectoryReader.Open(rd2);
        ParallelLeafReader pr = new ParallelLeafReader(false, GetOnlyLeafReader(reader1), GetOnlyLeafReader(reader2));
        // When unpatched, Lucene crashes here with an ArrayIndexOutOfBoundsException (caused by
        // TermVectorsWriter)
        iwOut.AddIndexes(SlowCodecReaderWrapper.Wrap(pr));
        pr.Dispose();
        reader1.Dispose();
        reader2.Dispose();
        // assert subreaders were closed
        AssertEquals(0, reader1.GetRefCount());
        AssertEquals(0, reader2.GetRefCount());
        rd1.Dispose();
        rd2.Dispose();
        iwOut.ForceMerge(1);
        iwOut.Dispose();
        rdOut.Dispose();
    }
}
