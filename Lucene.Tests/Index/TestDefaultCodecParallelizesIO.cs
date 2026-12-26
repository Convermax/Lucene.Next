using Lucene.Documents;
using Lucene.Store;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;

using static Lucene.Support.MatcherAssert.Matchers;

namespace Lucene.Index;

public class TestDefaultCodecParallelizesIO : LuceneTestCase, IDisposable
{
    private static SerialIOCountingDirectory dir;
    private static IndexReader reader;
    public TestDefaultCodecParallelizesIO()
    {
        Directory bbDir = new ByteBuffersDirectory();
        using (LineFileDocs docs = new LineFileDocs(Random()))
        using (IndexWriter w = new IndexWriter(bbDir, new IndexWriterConfig()
        {
            UseCompoundFile = false,
            MergePolicy = NewLogMergePolicy(),
            Codec = TestUtil.GetDefaultCodec()
        }))
        {
            w.Config.Codec.CompoundFormat.ShouldUseCompoundFile = false;
            int numDocs = AtLeast(10000);
            for (int d = 0; d < numDocs; ++d)
            {
                Document doc = docs.NextDoc();
                w.AddDocument(doc);
            }

            w.ForceMerge(1);
        }

        dir = new SerialIOCountingDirectory(bbDir);
        reader = DirectoryReader.Open(dir);
    }

    public override void Dispose()
    {
        base.Dispose();
        IOUtils.Dispose(reader, dir);
    }

    /// <summary>
    /// Simulate term lookup in a BooleanQuery.
    /// </summary>
    public virtual void TestTermsSeekExact()
    {
        long prevCount = dir.Count();
        Terms terms = GetOnlyLeafReader(reader).GetTerms("body");
        string[] termValues = new string[]
        {
            "a",
            "which",
            "the",
            "for",
            "he"
        };
        IOBooleanSupplier[] suppliers = new IOBooleanSupplier[termValues.Length];
        for (int i = 0; i < termValues.Length; ++i)
        {
            TermsEnum te = terms.GetIterator();
            suppliers[i] = te.PrepareSeekExact(new BytesRef(termValues[i]));
        }

        int nonNullIOSuppliers = 0;
        foreach (IOBooleanSupplier supplier in suppliers)
        {
            if (supplier != null)
            {
                nonNullIOSuppliers++;
                supplier.Get();
            }
        }

        AssertThat(nonNullIOSuppliers, GreaterThan(0));
        long newCount = dir.Count();
        AssertThat(newCount, GreaterThan(prevCount));
        AssertThat(newCount, LessThan(prevCount + nonNullIOSuppliers));
    }

    /// <summary>
    /// Simulate stored fields retrieval.
    /// </summary>
    public virtual void TestStoredFields()
    {
        long prevCount = dir.Count();
        LeafReader leafReader = GetOnlyLeafReader(reader);
        StoredFields storedFields = leafReader.GetStoredFields();
        int[] docs = new int[20];
        for (int i = 0; i < docs.Length; ++i)
        {
            docs[i] = Random().NextInt(leafReader.MaxDoc);
            storedFields.Prefetch(docs[i]);
        }

        foreach (int doc in docs)
        {
            storedFields.GetDocument(doc);
        }

        long newCount = dir.Count();
        AssertThat(newCount, GreaterThan(prevCount));
        AssertThat(newCount, LessThan(prevCount + docs.Length));
    }
}
