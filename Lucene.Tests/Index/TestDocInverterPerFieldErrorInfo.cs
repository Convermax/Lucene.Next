using System.Text;
using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestDocInverterPerFieldErrorInfo : LuceneTestCase
{
    private static readonly FieldType storedTextType = new FieldType(TextField.TYPE_NOT_STORED);
    private class BadNews : Exception
    {
        public BadNews(string message) : base(message)
        {
        }
    }

    private class ThrowingAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer();
            if (fieldName.Equals("distinctiveFieldName"))
            {
                TokenFilter tosser = new AnonymousTokenFilter(tokenizer);
                return new TokenStreamComponents(tokenizer, tosser);
            }
            else
            {
                return new TokenStreamComponents(tokenizer);
            }
        }

        private sealed class AnonymousTokenFilter : TokenFilter
        {
            public AnonymousTokenFilter(TokenStream input) : base(input)
            {
            }

            public override bool IncrementToken()
            {
                throw new BadNews("Something is icky.");
            }
        }
    }

    public virtual void TestInfoStreamGetsFieldName()
    {
        Directory dir = NewDirectory();
        IndexWriter writer;
        IndexWriterConfig c = new IndexWriterConfig(new ThrowingAnalyzer());
        MemoryStream infoBytes = new MemoryStream();
        StreamWriter infoPrintStream = new StreamWriter(infoBytes, Encoding.UTF8);
        infoPrintStream.AutoFlush = true;
        PrintStreamInfoStream printStreamInfoStream = new PrintStreamInfoStream(infoPrintStream);
        c.SetInfoStream(printStreamInfoStream);
        writer = new IndexWriter(dir, c);
        Document doc = new Document();
        doc.Add(NewField("distinctiveFieldName", "aaa ", storedTextType));
        ExpectThrows<BadNews>(typeof(BadNews), (() => writer.AddDocument(doc)));
        infoPrintStream.Flush();
        string infoStream = infoBytes.ToString(Encoding.UTF8);
        AssertTrue(infoStream.Contains("distinctiveFieldName"));
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestNoExtraNoise()
    {
        Directory dir = NewDirectory();
        IndexWriter writer;
        IndexWriterConfig c = new IndexWriterConfig(new ThrowingAnalyzer());
        MemoryStream infoBytes = new MemoryStream();
        StreamWriter infoPrintStream = new StreamWriter(infoBytes, Encoding.UTF8);
        infoPrintStream.AutoFlush = true;
        PrintStreamInfoStream printStreamInfoStream = new PrintStreamInfoStream(infoPrintStream);
        c.SetInfoStream(printStreamInfoStream);
        writer = new IndexWriter(dir, c);
        Document doc = new Document();
        doc.Add(NewField("boringFieldName", "aaa ", storedTextType));
        // should not throw BadNews
        writer.AddDocument(doc);
        infoPrintStream.Flush();
        string infoStream = infoBytes.ToString(Encoding.UTF8);
        AssertFalse(infoStream.Contains("boringFieldName"));
        writer.Dispose();
        dir.Dispose();
    }
}
