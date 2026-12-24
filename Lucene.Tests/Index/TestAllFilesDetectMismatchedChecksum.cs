using Lucene.Codecs;
using Lucene.Documents;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

[SuppressFileSystems("ExtrasFS")]
public class TestAllFilesDetectMismatchedChecksum : LuceneTestCase
{
    public virtual void Test()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.SetCodec(TestUtil.GetDefaultCodec());
        // Disable CFS, which makes it harder to test due to its double checksumming
        conf.SetUseCompoundFile(false);
        conf.GetCodec().CompoundFormat().SetShouldUseCompoundFile(false);
        RandomIndexWriter riw = new RandomIndexWriter(Random(), dir, conf);
        Document doc = new Document();
        FieldType textWithTermVectorsType = new FieldType(TextField.TYPE_STORED);
        textWithTermVectorsType.SetStoreTermVectors(true);
        Field text = new Field("text", "", textWithTermVectorsType);
        doc.Add(text);
        Field termString = new StringField("string", "", Field.Store.YES);
        doc.Add(termString);
        Field dvString = new SortedDocValuesField("string", new BytesRef());
        doc.Add(dvString);
        Field pointNumber = new LongPoint("long", 0L);
        doc.Add(pointNumber);
        Field dvNumber = new NumericDocValuesField("long", 0L);
        doc.Add(dvNumber);
        KnnFloatVectorField vector = new KnnFloatVectorField("vector", new float[16]);
        doc.Add(vector);
        for (int i = 0; i < 100; i++)
        {
            text.SetStringValue(TestUtil.RandomAnalysisString(Random(), 20, true));
            string randomString = TestUtil.RandomSimpleString(Random(), 5);
            termString.SetStringValue(randomString);
            dvString.SetBytesValue(new BytesRef(randomString));
            long number = Random().NextInt(10);
            pointNumber.SetLongValue(number);
            dvNumber.SetLongValue(number);
            Arrays.Fill(vector.VectorValue(), i % 4);
            riw.AddDocument(doc);
        }

        riw.DeleteDocuments(LongPoint.NewRangeQuery("long", 0, 2));
        riw.Dispose();
        CheckMismatchedChecksum(dir);
        dir.Dispose();
    }

    private void CheckMismatchedChecksum(Directory dir)
    {
        foreach (string name in dir.ListAll())
        {
            if (name.Equals(IndexWriter.WRITE_LOCK_NAME) == false)
            {
                CorruptFile(dir, name);
            }
        }
    }

    private void CorruptFile(Directory dir, string victim)
    {
        using (BaseDirectoryWrapper dirCopy = NewDirectory())
        {
            dirCopy.SetCheckIndexOnClose(false);
            long victimLength = dir.FileLength(victim);
            long flipOffset = TestUtil.NextLong(Random(), Math.Max(0, victimLength - CodecUtil.FooterLength()), victimLength - 1);
            if (VERBOSE)
            {
                JavaSystem.@out.Println("TEST: now corrupt file " + victim + " by changing byte at offset " + flipOffset + " (length= " + victimLength + ")");
            }

            foreach (string name in dir.ListAll())
            {
                if (name.Equals(victim) == false)
                {
                    dirCopy.CopyFrom(dir, name, name, IOContext.DEFAULT);
                }
                else
                {
                    using (IndexOutput @out = dirCopy.CreateOutput(name, IOContext.DEFAULT))
                    using (IndexInput @in = dir.OpenInput(name, IOContext.READONCE))
                    {
                        @out.CopyBytes(@in, flipOffset);
                        @out.WriteByte((byte)((@in.ReadByte() + TestUtil.NextInt(Random(), 0x01, 0xFF))));
                        @out.CopyBytes(@in, victimLength - flipOffset - 1);
                    }
                }

                dirCopy.Sync(Collections.Singleton(name));
            }

            // corruption must be detected
            ExpectThrows<CorruptIndexException>(typeof(CorruptIndexException), (() =>
            {
                using (IndexReader reader = DirectoryReader.Open(dirCopy))
                {
                    foreach (LeafReaderContext context in reader.Leaves())
                    {
                        context.Reader().CheckIntegrity();
                    }
                }
            }));
        }
    }
}
