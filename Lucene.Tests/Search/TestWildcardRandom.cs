using System.Text;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestWildcardRandom : LuceneTestCase
{
    private IndexSearcher searcher;
    private IndexReader reader;
    private Directory dir;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = TestUtil.NextInt(Random(), 50, 1000);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        Document doc = new Document();
        Field field = NewStringField("field", "", Field.Store.No);
        doc.Add(field);
        NumberFormat df = new DecimalFormat("000", new DecimalFormatSymbols(Locale.Root));
        for (int i = 0; i < 1000; i++)
        {
            field.SetStringValue(df.Format(i));
            writer.AddDocument(doc);
        }

        reader = writer.GetReader();
        searcher = NewSearcher(reader);
        writer.Dispose();
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: setUp searcher=" + searcher);
        }
    }

    private char N()
    {
        return (char)(0x30 + Random().NextInt(10));
    }

    private string FillPattern(string wildcardPattern)
    {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < wildcardPattern.Length; i++)
        {
            switch (wildcardPattern.CharAt(i))
            {
                case 'N':
                    sb.Append(N());
                    break;
                default:
                    sb.Append(wildcardPattern.CharAt(i));
                    break;
            }
        }

        return sb.ToString();
    }

    private void AssertPatternHits(string pattern, int numHits)
    {
        // TODO: run with different rewrites
        string filledPattern = FillPattern(pattern);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: run wildcard pattern=" + pattern + " filled=" + filledPattern);
        }

        Query wq = new WildcardQuery(new Term("field", filledPattern));
        TopDocs docs = searcher.Search(wq, 25);
        AssertEquals("Incorrect hits for pattern: " + pattern, numHits, docs.TotalHits.Value);
    }

    public override void Dispose()
    {
        reader.Dispose();
        dir.Dispose();
        base.Dispose();
    }

    public virtual void TestWildcards()
    {
        int num = AtLeast(1);
        for (int i = 0; i < num; i++)
        {
            AssertPatternHits("NNN", 1);
            AssertPatternHits("?NN", 10);
            AssertPatternHits("N?N", 10);
            AssertPatternHits("NN?", 10);
        }

        for (int i = 0; i < num; i++)
        {
            AssertPatternHits("??N", 100);
            AssertPatternHits("N??", 100);
            AssertPatternHits("???", 1000);
            AssertPatternHits("NN*", 10);
            AssertPatternHits("N*", 100);
            AssertPatternHits("*", 1000);
            AssertPatternHits("*NN", 10);
            AssertPatternHits("*N", 100);
            AssertPatternHits("N*N", 10);
            // combo of ? and * operators
            AssertPatternHits("?N*", 100);
            AssertPatternHits("N?*", 100);
            AssertPatternHits("*N?", 100);
            AssertPatternHits("*??", 1000);
            AssertPatternHits("*?N", 100);
        }
    }
}
