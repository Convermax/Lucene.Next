using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Util;

namespace Lucene.Index;

public class TestFieldReuse : BaseTokenStreamTestCase
{
    public virtual void TestStringField()
    {
        Field stringField = new Field("foo", "bar", StringField.TypeNotStored);
        // passing null
        TokenStream ts = stringField.GetTokenStream(null, null);
        AssertTokenStreamContents(ts, new string[] { "bar" }, new int[] { 0 }, new int[] { 3 });
        // now reuse previous stream
        stringField = new Field("foo", "baz", StringField.TypeNotStored);
        TokenStream ts2 = stringField.GetTokenStream(null, ts);
        AssertSame(ts, ts2);
        AssertTokenStreamContents(ts, new string[] { "baz" }, new int[] { 0 }, new int[] { 3 });
        // pass a bogus stream and ensure it's still ok
        stringField = new Field("foo", "beer", StringField.TypeNotStored);
        TokenStream bogus = new CannedTokenStream();
        ts = stringField.GetTokenStream(null, bogus);
        AssertNotSame(ts, bogus);
        AssertTokenStreamContents(ts, new string[] { "beer" }, new int[] { 0 }, new int[] { 4 });
    }

    internal class MyField : IIndexableField
    {
        internal TokenStream lastSeen;
        internal TokenStream lastReturned;
        public virtual string Name => "foo";

        public virtual IIndexableFieldType FieldType => StringField.TypeNotStored;

        public virtual TokenStream GetTokenStream(Analyzer analyzer, TokenStream reuse)
        {
            lastSeen = reuse;
            return lastReturned = new CannedTokenStream(new Token("unimportant", 0, 10));
        }

        public virtual BytesRef BinaryValue => null;

        public virtual string StringValue => null;

        public virtual TextReader ReaderValue => null;

        public virtual Number NumericValue => null;

        public virtual StoredValue StoredValue => null;

        public virtual InvertableType? InvertableType => Documents.InvertableType.TokenStream;
    }

    public virtual void TestIndexWriterActuallyReuses()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = new IndexWriterConfig(null);
        IndexWriter iw = new IndexWriter(dir, iwc);
        MyField field1 = new MyField();
        iw.AddDocument(Collections.SingletonList(field1));
        TokenStream previous = field1.lastReturned;
        AssertNotNull(previous);
        MyField field2 = new MyField();
        iw.AddDocument(Collections.SingletonList(field2));
        AssertSame(previous, field2.lastSeen);
        iw.Dispose();
        dir.Dispose();
    }
}
