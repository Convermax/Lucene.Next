using System.Text;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestRegexpRandom : LuceneTestCase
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
        FieldType customType = new FieldType(TextField.TypeStored);
        customType.OmitNorms = true;
        Field field = NewField("field", "", customType);
        doc.Add(field);
        NumberFormat df = new DecimalFormat("000", new DecimalFormatSymbols(Locale.Root));
        for (int i = 0; i < 1000; i++)
        {
            field.SetStringValue(df.Format(i));
            writer.AddDocument(doc);
        }

        reader = writer.GetReader();
        writer.Dispose();
        searcher = NewSearcher(reader);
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
        Query wq = new RegexpQuery(new Term("field", FillPattern(pattern)));
        TopDocs docs = searcher.Search(wq, 25);
        AssertEquals("Incorrect hits for pattern: " + pattern, numHits, docs.TotalHits.Value);
    }

    public override void Dispose()
    {
        reader.Dispose();
        dir.Dispose();
        base.Dispose();
    }

    public virtual void TestRegexps()
    {
        int num = AtLeast(1);
        for (int i = 0; i < num; i++)
        {
            AssertPatternHits("NNN", 1);
            AssertPatternHits(".NN", 10);
            AssertPatternHits("N.N", 10);
            AssertPatternHits("NN.", 10);
        }

        for (int i = 0; i < num; i++)
        {
            AssertPatternHits(".{1,2}N", 100);
            AssertPatternHits("N.{1,2}", 100);
            AssertPatternHits(".{1,3}", 1000);
            AssertPatternHits("NN[3-7]", 5);
            AssertPatternHits("N[2-6][3-7]", 25);
            AssertPatternHits("[1-5][2-6][3-7]", 125);
            AssertPatternHits("[0-4][3-7][4-8]", 125);
            AssertPatternHits("[2-6][0-4]N", 25);
            AssertPatternHits("[2-6]NN", 5);
            AssertPatternHits("NN.*", 10);
            AssertPatternHits("N.*", 100);
            AssertPatternHits(".*", 1000);
            AssertPatternHits(".*NN", 10);
            AssertPatternHits(".*N", 100);
            AssertPatternHits("N.*N", 10);
            // combo of ? and * operators
            AssertPatternHits(".N.*", 100);
            AssertPatternHits("N..*", 100);
            AssertPatternHits(".*N.", 100);
            AssertPatternHits(".*..", 1000);
            AssertPatternHits(".*.N", 100);
        }
    }
}
