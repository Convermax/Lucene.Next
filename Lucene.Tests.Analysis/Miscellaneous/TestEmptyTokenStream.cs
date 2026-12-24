using Lucene.Analysis.TokenAttributes;
using Lucene.Documents;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

public class TestEmptyTokenStream : BaseTokenStreamTestCase
{
    public virtual void TestConsume()
    {
        TokenStream ts = new EmptyTokenStream();
        ts.Reset();
        AssertFalse(ts.IncrementToken());
        ts.End();
        ts.Dispose();
        // try again with reuse:
        ts.Reset();
        AssertFalse(ts.IncrementToken());
        ts.End();
        ts.Dispose();
    }

    public virtual void TestConsume2()
    {
        BaseTokenStreamTestCase.AssertTokenStreamContents(new EmptyTokenStream(), new string[0]);
    }

    public virtual void TestIndexWriter_LUCENE4656()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, NewIndexWriterConfig());
        TokenStream ts = new EmptyTokenStream();
        AssertFalse(ts.HasAttribute(typeof(TermToBytesRefAttribute)));
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new StringField("id", "0", Field.Store.YES));
        doc.Add(new TextField("description", ts));
        // this should not fail because we have no TermToBytesRefAttribute
        writer.AddDocument(doc);
        AssertEquals(1, writer.GetDocStats().numDocs);
        writer.Dispose();
        directory.Dispose();
    }
}
