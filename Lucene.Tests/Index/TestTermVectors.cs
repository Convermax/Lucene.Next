using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestTermVectors : LuceneTestCase
{
    private IndexWriter CreateWriter(Directory dir)
    {
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 2;
        return new IndexWriter(dir, iwc);
    }

    private void CreateDir(Directory dir)
    {
        IndexWriter writer = CreateWriter(dir);
        writer.AddDocument(CreateDoc());
        writer.Dispose();
    }

    private Document CreateDoc()
    {
        Document doc = new Document();
        FieldType ft = new FieldType(TextField.TypeStored);
        ft.StoreTermVectors = true;
        ft.StoreTermVectorOffsets = true;
        ft.StoreTermVectorPositions = true;
        doc.Add(NewField("c", "aaa", ft));
        return doc;
    }

    private void VerifyIndex(Directory dir)
    {
        IndexReader r = DirectoryReader.Open(dir);
        TermVectors termVectors = r.GetTermVectors();
        int numDocs = r.NumDocs;
        for (int i = 0; i < numDocs; i++)
        {
            AssertNotNull("term vectors should not have been null for document " + i, termVectors[i].GetTerms("c"));
        }

        r.Dispose();
    }

    public virtual void TestFullMergeAddDocs()
    {
        Directory target = NewDirectory();
        IndexWriter writer = CreateWriter(target);
        // with maxBufferedDocs=2, this results in two segments, so that forceMerge
        // actually does something.
        for (int i = 0; i < 4; i++)
        {
            writer.AddDocument(CreateDoc());
        }

        writer.ForceMerge(1);
        writer.Dispose();
        VerifyIndex(target);
        target.Dispose();
    }

    public virtual void TestFullMergeAddIndexesDir()
    {
        Directory[] input = new Directory[]
        {
            NewDirectory(),
            NewDirectory()
        };
        Directory target = NewDirectory();
        foreach (Directory dir in input)
        {
            CreateDir(dir);
        }

        IndexWriter writer = CreateWriter(target);
        writer.AddIndexes(input);
        writer.ForceMerge(1);
        writer.Dispose();
        VerifyIndex(target);
        IOUtils.Dispose(target, input[0], input[1]);
    }

    public virtual void TestFullMergeAddIndexesReader()
    {
        Directory[] input = new Directory[]
        {
            NewDirectory(),
            NewDirectory()
        };
        Directory target = NewDirectory();
        foreach (Directory dir in input)
        {
            CreateDir(dir);
        }

        IndexWriter writer = CreateWriter(target);
        foreach (Directory dir in input)
        {
            DirectoryReader r = DirectoryReader.Open(dir);
            TestUtil.AddIndexesSlowly(writer, r);
            r.Dispose();
        }

        writer.ForceMerge(1);
        writer.Dispose();
        VerifyIndex(target);
        IOUtils.Dispose(target, input[0], input[1]);
    }

    /// <summary>
    /// Assert that a merged segment has payloads set up in fieldInfo, if at least 1 segment has
    /// payloads for this field.
    /// </summary>
    public virtual void TestMergeWithPayloads()
    {
        FieldType ft1 = new FieldType(TextField.TypeNotStored);
        ft1.StoreTermVectors = true;
        ft1.StoreTermVectorOffsets = true;
        ft1.StoreTermVectorPositions = true;
        ft1.StoreTermVectorPayloads = true;
        ft1.Freeze();
        int numDocsInSegment = 10;
        foreach (bool hasPayloads in new bool[]
        {
            false,
            true
        }

        )
        {
            Directory dir = NewDirectory();
            IndexWriterConfig indexWriterConfig = new IndexWriterConfig(new MockAnalyzer(Random())) { MaxBufferedDocs = numDocsInSegment };
            IndexWriter writer = new IndexWriter(dir, indexWriterConfig);
            TokenStreamGenerator tkg1 = new TokenStreamGenerator(hasPayloads);
            TokenStreamGenerator tkg2 = new TokenStreamGenerator(!hasPayloads);
            // create one segment with payloads, and another without payloads
            for (int i = 0; i < numDocsInSegment; i++)
            {
                Document doc = new Document();
                doc.Add(new Field("c", tkg1.NewTokenStream(), ft1));
                writer.AddDocument(doc);
            }

            for (int i = 0; i < numDocsInSegment; i++)
            {
                Document doc = new Document();
                doc.Add(new Field("c", tkg2.NewTokenStream(), ft1));
                writer.AddDocument(doc);
            }

            IndexReader reader1 = DirectoryReader.Open(writer);
            AssertEquals(2, reader1.Leaves.Count);
            AssertEquals(hasPayloads, reader1.Leaves[0].Reader.FieldInfos.GetFieldInfo("c").HasPayloads);
            AssertNotEquals(hasPayloads, reader1.Leaves[1].Reader.FieldInfos.GetFieldInfo("c").HasPayloads);
            writer.ForceMerge(1);
            IndexReader reader2 = DirectoryReader.Open(writer);
            AssertEquals(1, reader2.Leaves.Count);
            // assert that in the merged segments payloads set up for the field
            AssertTrue(reader2.Leaves[0].Reader.FieldInfos.GetFieldInfo("c").HasPayloads);
            IOUtils.Dispose(writer, reader1, reader2, dir);
        }
    }

    /// <summary>
    /// A generator for token streams with optional null payloads
    /// </summary>
    private class TokenStreamGenerator
    {
        private readonly string[] terms;
        private readonly BytesRef[] termBytes;
        private readonly bool hasPayloads;
        public TokenStreamGenerator(bool hasPayloads)
        {
            this.hasPayloads = hasPayloads;
            int termsCount = 10;
            terms = new string[termsCount];
            termBytes = new BytesRef[termsCount];
            for (int i = 0; i < termsCount; ++i)
            {
                terms[i] = TestUtil.RandomRealisticUnicodeString(Random());
                termBytes[i] = new BytesRef(terms[i]);
            }
        }

        public virtual TokenStream NewTokenStream()
        {
            return new OptionalNullPayloadTokenStream(this, TestUtil.NextInt(Random(), 1, 5), terms, termBytes);
        }

        private class OptionalNullPayloadTokenStream(TokenStreamGenerator pclass, int len, string[] sampleTerms, BytesRef[] sampleTermBytes) : BaseTermVectorsFormatTestCase.RandomTokenStream(len, sampleTerms, sampleTermBytes)
        {
            protected override BytesRef RandomPayload()
            {
                if (pclass.hasPayloads == false)
                {
                    return null;
                }

                int len = RandomIntBetween(1, 5);
                BytesRef payload = new BytesRef(len);
                Random().NextBytes(payload.Bytes);
                payload.Length = len;
                return payload;
            }
        }
    }
}
