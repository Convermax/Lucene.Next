using Lucene.Documents;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;

namespace Lucene.QueryParsers.Surround.Query;

public class SingleFieldTestDb
{
    private Lucene.Store.Directory db;
    private string[] docs;
    private string fieldName;
    public SingleFieldTestDb(Random random, string[] documents, string fName)
    {
        try
        {
            db = new MockDirectoryWrapper(random, new ByteBuffersDirectory());
            docs = documents;
            fieldName = fName;
            Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(db, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(random)));
            for (int j = 0; j < docs.Length; j++)
            {
                Lucene.Documents.Document d = new Lucene.Documents.Document();
                d.Add(new TextField(fieldName, docs[j], Field.Store.NO));
                writer.AddDocument(d);
            }

            writer.Dispose();
        }
        catch (IOException ioe)
        {
            throw new Exception(nameof(IOException), ioe);
        }
    }

    internal virtual Lucene.Store.Directory GetDb()
    {
        return db;
    }

    internal virtual string[] GetDocs()
    {
        return docs;
    }

    internal virtual string GetFieldname()
    {
        return fieldName;
    }
}
