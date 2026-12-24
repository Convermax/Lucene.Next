using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestPayloadsOnVectors : LuceneTestCase
{
    /// <summary>
    /// some docs have payload att, some not
    /// </summary>
    public virtual void TestMixupDocs()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        Document doc = new Document();
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetStoreTermVectors(true);
        customType.SetStoreTermVectorPositions(true);
        customType.SetStoreTermVectorPayloads(true);
        customType.SetStoreTermVectorOffsets(Random().NextBoolean());
        TokenStream ts = new MockTokenizer(MockTokenizer.WHITESPACE, true);
        ((Tokenizer)(ts)).SetReader(new StringReader("here we go"));
        Field field = new Field("field", ts, customType);
        doc.Add(field);
        writer.AddDocument(doc);
        Token withPayload = new Token("withPayload", 0, 11);
        withPayload.SetPayload(new BytesRef("test"));
        ts = new CannedTokenStream(withPayload);
        AssertTrue(ts.HasAttribute(typeof(PayloadAttribute)));
        field.SetTokenStream(ts);
        writer.AddDocument(doc);
        ts = new MockTokenizer(MockTokenizer.WHITESPACE, true);
        ((Tokenizer)(ts)).SetReader(new StringReader("another"));
        field.SetTokenStream(ts);
        writer.AddDocument(doc);
        DirectoryReader reader = writer.GetReader();
        Terms terms = reader.TermVectors().Get(1, "field");
        if (Asserts.Enabled && !(terms != null))
            throw new InvalidOperationException("terms!=null");
        TermsEnum termsEnum = terms.GetEnumerator();
        AssertTrue(termsEnum.SeekExact(new BytesRef("withPayload")));
        PostingsEnum de = termsEnum.Postings(null, PostingsEnum.ALL);
        AssertEquals(0, de.NextDoc());
        AssertEquals(0, de.NextPosition());
        AssertEquals(new BytesRef("test"), de.GetPayload());
        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// some field instances have payload att, some not
    /// </summary>
    public virtual void TestMixupMultiValued()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetStoreTermVectors(true);
        customType.SetStoreTermVectorPositions(true);
        customType.SetStoreTermVectorPayloads(true);
        customType.SetStoreTermVectorOffsets(Random().NextBoolean());
        TokenStream ts = new MockTokenizer(MockTokenizer.WHITESPACE, true);
        ((Tokenizer)(ts)).SetReader(new StringReader("here we go"));
        Field field = new Field("field", ts, customType);
        doc.Add(field);
        Token withPayload = new Token("withPayload", 0, 11);
        withPayload.SetPayload(new BytesRef("test"));
        ts = new CannedTokenStream(withPayload);
        AssertTrue(ts.HasAttribute(typeof(PayloadAttribute)));
        Field field2 = new Field("field", ts, customType);
        doc.Add(field2);
        ts = new MockTokenizer(MockTokenizer.WHITESPACE, true);
        ((Tokenizer)(ts)).SetReader(new StringReader("nopayload"));
        Field field3 = new Field("field", ts, customType);
        doc.Add(field3);
        writer.AddDocument(doc);
        DirectoryReader reader = writer.GetReader();
        Terms terms = reader.TermVectors().Get(0, "field");
        if (Asserts.Enabled && !(terms != null))
            throw new InvalidOperationException("terms!=null");
        TermsEnum termsEnum = terms.GetEnumerator();
        AssertTrue(termsEnum.SeekExact(new BytesRef("withPayload")));
        PostingsEnum de = termsEnum.Postings(null, PostingsEnum.ALL);
        AssertEquals(0, de.NextDoc());
        AssertEquals(3, de.NextPosition());
        AssertEquals(new BytesRef("test"), de.GetPayload());
        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestPayloadsWithoutPositions()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetStoreTermVectors(true);
        customType.SetStoreTermVectorPositions(false);
        customType.SetStoreTermVectorPayloads(true);
        customType.SetStoreTermVectorOffsets(Random().NextBoolean());
        doc.Add(new Field("field", "foo", customType));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            writer.AddDocument(doc);
        }));
        writer.Dispose();
        dir.Dispose();
    }
}
