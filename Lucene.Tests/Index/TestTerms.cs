using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestTerms : LuceneTestCase
{
    public virtual void TestTermMinMaxBasic()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(NewTextField("field", "a b c cc ddd", Field.Store.NO));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        Terms terms = MultiTerms.GetTerms(r, "field");
        AssertEquals(new BytesRef("a"), terms.GetMin());
        AssertEquals(new BytesRef("ddd"), terms.GetMax());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestTermMinMaxRandom()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int numDocs = AtLeast(100);
        BytesRef minTerm = null;
        BytesRef maxTerm = null;
        for (int i = 0; i < numDocs; i++)
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            // System.out.println("  doc " + i);
            CannedBinaryTokenStream.BinaryToken[] tokens = new CannedBinaryTokenStream.BinaryToken[AtLeast(10)];
            for (int j = 0; j < tokens.Length; j++)
            {
                byte[] bytes = new byte[TestUtil.NextInt(Random(), 1, 20)];
                Random().NextBytes(bytes);
                BytesRef tokenBytes = new BytesRef(bytes);
                // System.out.println("    token " + tokenBytes);
                if (minTerm == null || tokenBytes.CompareTo(minTerm) < 0)
                {
                    // System.out.println("      ** new min");
                    minTerm = tokenBytes;
                }

                if (maxTerm == null || tokenBytes.CompareTo(maxTerm) > 0)
                {
                    // System.out.println("      ** new max");
                    maxTerm = tokenBytes;
                }

                tokens[j] = new CannedBinaryTokenStream.BinaryToken(tokenBytes);
            }

            Lucene.Documents.Field field = new Lucene.Documents.Field("field", new CannedBinaryTokenStream(tokens), TextField.TYPE_NOT_STORED);
            doc.Add(field);
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        Terms terms = MultiTerms.GetTerms(r, "field");
        AssertEquals(minTerm, terms.GetMin());
        AssertEquals(maxTerm, terms.GetMax());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }
}
