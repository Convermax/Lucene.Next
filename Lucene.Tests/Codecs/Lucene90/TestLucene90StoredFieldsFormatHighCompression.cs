using Lucene.Codecs.Lucene104;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;

namespace Lucene.Codecs.Lucene90;

public class TestLucene90StoredFieldsFormatHighCompression : BaseStoredFieldsFormatTestCase
{
    protected override Codec GetCodec()
    {
        return new Lucene104Codec(Lucene104Codec.Mode.BestCompression);
    }

    /// <summary>
    /// Change compression params (leaving it the same for old segments) and tests that nothing breaks.
    /// </summary>
    public virtual void TestMixedCompressions()
    {
        Directory dir = NewDirectory();
        for (int i = 0; i < 10; i++)
        {
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.SetCodec(new Lucene104Codec(RandomPicks.RandomFrom(Random(), Enum.GetValues<Lucene104Codec.Mode>())));
            IndexWriter iw = new IndexWriter(dir, NewIndexWriterConfig());
            Document doc = new Document();
            doc.Add(new StoredField("field1", "value1"));
            doc.Add(new StoredField("field2", "value2"));
            iw.AddDocument(doc);
            if (Random().NextInt(4) == 0)
            {
                iw.ForceMerge(1);
            }

            iw.Commit();
            iw.Dispose();
        }

        DirectoryReader ir = DirectoryReader.Open(dir);
        AssertEquals(10, ir.NumDocs);
        StoredFields storedFields = ir.GetStoredFields();
        for (int i = 0; i < 10; i++)
        {
            Document doc = storedFields.GetDocument(i);
            AssertEquals("value1", doc["field1"]);
            AssertEquals("value2", doc["field2"]);
        }

        ir.Dispose();
        // checkindex
        dir.Dispose();
    }

    //public virtual void TestInvalidOptions()
    //{
    //    ExpectThrows<NullReferenceException>(typeof(NullReferenceException), (() =>
    //    {
    //        new Lucene104Codec(null);
    //    }));
    //    ExpectThrows<NullReferenceException>(typeof(NullReferenceException), (() =>
    //    {
    //        new Lucene90StoredFieldsFormat(null);
    //    }));
    //}
}
