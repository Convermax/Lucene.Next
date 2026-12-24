using System.Text;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Analysis.Miscellaneous;

public class TestLimitTokenCountAnalyzer : BaseTokenStreamTestCase
{
    public virtual void DoTestLimitTokenCountAnalyzer()
    {
        foreach (bool consumeAll in new bool[]
        {
            true,
            false
        }

        )
        {
            MockAnalyzer mock = new MockAnalyzer(Random());
            // if we are consuming all tokens, we can use the checks,
            // otherwise we can't
            mock.SetEnableChecks(consumeAll);
            Analyzer a = new LimitTokenCountAnalyzer(mock, 2, consumeAll);
            // dont use assertAnalyzesTo here, as the end offset is not the end of the string (unless
            // consumeAll is true, in which case it's correct)!
            AssertTokenStreamContents(a.TokenStream("dummy", "1  2     3  4  5"), new string[] { "1", "2" }, new int[] { 0, 3 }, new int[] { 1, 4 }, consumeAll ? 16 : null);
            AssertTokenStreamContents(a.TokenStream("dummy", "1 2 3 4 5"), new string[] { "1", "2" }, new int[] { 0, 2 }, new int[] { 1, 3 }, consumeAll ? 9 : null);
            // less than the limit, ensure we behave correctly
            AssertTokenStreamContents(a.TokenStream("dummy", "1  "), new string[] { "1" }, new int[] { 0 }, new int[] { 1 }, consumeAll ? 3 : null);
            // equal to limit
            AssertTokenStreamContents(a.TokenStream("dummy", "1  2  "), new string[] { "1", "2" }, new int[] { 0, 3 }, new int[] { 1, 4 }, consumeAll ? 6 : null);
            a.Dispose();
        }
    }

    public virtual void TestLimitTokenCountIndexWriter()
    {
        foreach (bool consumeAll in new bool[]
        {
            true,
            false
        }

        )
        {
            Lucene.Store.Directory dir = NewDirectory();
            int limit = TestUtil.NextInt(Random(), 50, 101000);
            MockAnalyzer mock = new MockAnalyzer(Random());
            // if we are consuming all tokens, we can use the checks,
            // otherwise we can't
            mock.SetEnableChecks(consumeAll);
            Analyzer a = new LimitTokenCountAnalyzer(mock, limit, consumeAll);
            Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(a));
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            StringBuilder b = new StringBuilder();
            for (int i = 1; i < limit; i++)
                b.Append(" a");
            b.Append(" x");
            b.Append(" z");
            doc.Add(NewTextField("field", b.ToString(), Field.Store.NO));
            writer.AddDocument(doc);
            writer.Dispose();
            IndexReader reader = DirectoryReader.Open(dir);
            Term t = new Term("field", "x");
            AssertEquals(1, reader.DocFreq(t));
            t = new Term("field", "z");
            AssertEquals(0, reader.DocFreq(t));
            reader.Dispose();
            dir.Dispose();
            a.Dispose();
        }
    }
}
