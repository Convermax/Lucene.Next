using System.Text;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestMultiThreadTermVectors : LuceneTestCase
{
    private Directory directory;
    private int numDocs;
    private int numThreads;
    private int numIterations;
    public override void SetUp()
    {
        base.SetUp();
        numDocs = TestNightly ? 1000 : 50;
        numThreads = TestNightly ? 3 : 2;
        numIterations = TestNightly ? 100 : 50;
        directory = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = NewLogMergePolicy();
        IndexWriter writer = new IndexWriter(directory, iwc);
        FieldType customType = new FieldType(TextField.TypeStored);
        customType.IsTokenized = false;
        customType.StoreTermVectors = true;
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            Field fld = NewField("field", English.IntToEnglish(i), customType);
            doc.Add(fld);
            writer.AddDocument(doc);
        }

        writer.Dispose();
    }

    public override void Dispose()
    {
        directory.Dispose();
        base.Dispose();
    }

    public virtual void Test()
    {
        using (IndexReader reader = DirectoryReader.Open(directory))
        {
            TestTermPositionVectors(reader, numThreads);
        }
    }

    public virtual void TestTermPositionVectors(IndexReader reader, int threadCount)
    {
        MultiThreadTermVectorsReader[] mtr = new MultiThreadTermVectorsReader[threadCount];
        for (int i = 0; i < threadCount; i++)
        {
            mtr[i] = new MultiThreadTermVectorsReader(this);
            mtr[i].Init(reader);
        }

        foreach (MultiThreadTermVectorsReader vectorReader in mtr)
        {
            vectorReader.Start();
        }

        foreach (MultiThreadTermVectorsReader vectorReader in mtr)
        {
            vectorReader.Join();
        }
    }

    internal static void VerifyVectors(Fields vectors, int num)
    {
        foreach (string field in vectors)
        {
            Terms terms = vectors.GetTerms(field);
            if (Asserts.Enabled && !(terms != null))
                throw new InvalidOperationException("terms!=null");
            VerifyVector(terms.GetIterator(), num);
        }
    }

    internal static void VerifyVector(TermsEnum vector, int num)
    {
        StringBuilder temp = new StringBuilder();
        while (vector.Next() != null)
        {
            temp.Append(vector.Term.Utf8ToString());
        }

        AssertEquals(English.IntToEnglish(num).Trim(), temp.ToString().Trim());
    }

    internal class MultiThreadTermVectorsReader : ThreadWrapper
    {
        private IndexReader reader = null;

        public MultiThreadTermVectorsReader(TestMultiThreadTermVectors pclass)
        {
            this.pclass = pclass;
        }

        public virtual void Init(IndexReader reader)
        {
            this.reader = reader;
        }

        public override void Run()
        {
            try
            {
                for (int i = 0; i < this.pclass.numIterations; i++)
                {
                    TestTermVectors();
                }
            }
            catch (Exception e)
            {
                throw new Exception(nameof(Exception), e);
            }
        }

        private void TestTermVectors()
        {
            // check:
            int numDocs = reader.NumDocs;
            TermVectors termVectors = reader.GetTermVectors();
            for (int docId = 0; docId < numDocs; docId++)
            {
                Fields vectors = termVectors[docId];
                // verify vectors result
                VerifyVectors(vectors, docId);
                Terms vector = termVectors[docId].GetTerms("field");
                VerifyVector(vector.GetIterator(), docId);
            }
        }

        private readonly TestMultiThreadTermVectors pclass;
    }
}
