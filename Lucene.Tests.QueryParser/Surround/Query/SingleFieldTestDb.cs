using Lucene.Index;
using Lucene.Documents;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;

namespace Lucene.QueryParsers.Surround.Query;

public class SingleFieldTestDb
{
    private Directory db;
    private string[] docs;
    private string fieldName;
    public SingleFieldTestDb(Random random, string[] documents, string fName)
    {
        try
        {
            db = new MockDirectoryWrapper(random, new ByteBuffersDirectory());
            docs = documents;
            fieldName = fName;
            IndexWriter writer = new IndexWriter(db, new IndexWriterConfig(new MockAnalyzer(random)));
            for (int j = 0; j < docs.Length; j++)
            {
                Document d = new Document();
                d.Add(new TextField(fieldName, docs[j], Field.Store.No));
                writer.AddDocument(d);
            }

            writer.Dispose();
        }
        catch (IOException ioe)
        {
            throw new Exception(nameof(IOException), ioe);
        }
    }

    internal virtual Directory GetDb()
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
