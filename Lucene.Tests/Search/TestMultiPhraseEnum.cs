using J2N;
using Lucene.Document;
using Lucene.Index;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestMultiPhraseEnum : LuceneTestCase
{
    /// <summary>
    /// Tests union on one document
    /// </summary>
    public virtual void TestOneDocument()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetMergePolicy(NewLogMergePolicy());
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new TextField("field", "foo bar", Field.Store.NO));
        writer.AddDocument(doc);
        Lucene.Index.DirectoryReader ir = DirectoryReader.Open(writer);
        writer.Dispose();
        PostingsEnum p1 = GetOnlyLeafReader(ir).Postings(new Term("field", "foo"), PostingsEnum.POSITIONS);
        PostingsEnum p2 = GetOnlyLeafReader(ir).Postings(new Term("field", "bar"), PostingsEnum.POSITIONS);
        PostingsEnum union = new MultiPhraseQuery.UnionPostingsEnum(DummyArrays.AsList(p1, p2));
        AssertEquals(-1, union.DocID());
        AssertEquals(0, union.NextDoc());
        AssertEquals(2, union.Freq());
        AssertEquals(0, union.NextPosition());
        AssertEquals(1, union.NextPosition());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, union.NextDoc());
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests union on a few documents
    /// </summary>
    public virtual void TestSomeDocuments()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetMergePolicy(NewLogMergePolicy());
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new TextField("field", "foo", Field.Store.NO));
        writer.AddDocument(doc);
        writer.AddDocument(new Lucene.Document.Document());
        doc = new Lucene.Document.Document();
        doc.Add(new TextField("field", "foo bar", Field.Store.NO));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new TextField("field", "bar", Field.Store.NO));
        writer.AddDocument(doc);
        writer.ForceMerge(1);
        Lucene.Index.DirectoryReader ir = DirectoryReader.Open(writer);
        writer.Dispose();
        PostingsEnum p1 = GetOnlyLeafReader(ir).Postings(new Term("field", "foo"), PostingsEnum.POSITIONS);
        PostingsEnum p2 = GetOnlyLeafReader(ir).Postings(new Term("field", "bar"), PostingsEnum.POSITIONS);
        PostingsEnum union = new MultiPhraseQuery.UnionPostingsEnum(DummyArrays.AsList(p1, p2));
        AssertEquals(-1, union.DocID());
        AssertEquals(0, union.NextDoc());
        AssertEquals(1, union.Freq());
        AssertEquals(0, union.NextPosition());
        AssertEquals(2, union.NextDoc());
        AssertEquals(2, union.Freq());
        AssertEquals(0, union.NextPosition());
        AssertEquals(1, union.NextPosition());
        AssertEquals(3, union.NextDoc());
        AssertEquals(1, union.Freq());
        AssertEquals(0, union.NextPosition());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, union.NextDoc());
        ir.Dispose();
        dir.Dispose();
    }
}
