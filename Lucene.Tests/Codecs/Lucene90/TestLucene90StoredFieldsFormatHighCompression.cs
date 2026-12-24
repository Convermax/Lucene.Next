using J2N;
using Lucene.Codecs.Lucene104;
using Lucene.Document;
using Lucene.Index;
using Lucene.Tests.Index;

namespace Lucene.Codecs.Lucene90;

public class TestLucene90StoredFieldsFormatHighCompression : BaseStoredFieldsFormatTestCase
{
    protected override Codec GetCodec()
    {
        return new Lucene104Codec(Lucene104Codec.Mode.BEST_COMPRESSION);
    }

    /// <summary>
    /// Change compression params (leaving it the same for old segments) and tests that nothing breaks.
    /// </summary>
    public virtual void TestMixedCompressions()
    {
        Lucene.Store.Directory dir = NewDirectory();
        for (int i = 0; i < 10; i++)
        {
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.SetCodec(new Lucene104Codec(RandomPicks.RandomFrom(Random(), Enum.GetValues<Lucene104Codec.Mode>())));
            Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
            Lucene.Document.Document doc = new Lucene.Document.Document();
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

        Lucene.Index.DirectoryReader ir = DirectoryReader.Open(dir);
        AssertEquals(10, ir.NumDocs());
        StoredFields storedFields = ir.StoredFields();
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc = storedFields.Document(i);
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
