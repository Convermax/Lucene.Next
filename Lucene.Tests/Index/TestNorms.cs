using Lucene.Documents;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestNorms : LuceneTestCase
{
    internal static readonly string ByteTestField = "normsTestByte";
    public virtual void TestMaxByteNorms()
    {
        Directory dir = NewFSDirectory(CreateTempDir("TestNorms.testMaxByteNorms"));
        BuildIndex(dir);
        DirectoryReader open = DirectoryReader.Open(dir);
        NumericDocValues normValues = MultiDocValues.GetNormValues(open, ByteTestField);
        AssertNotNull(normValues);
        StoredFields storedFields = open.GetStoredFields();
        for (int i = 0; i < open.MaxDoc; i++)
        {
            Document document = storedFields.GetDocument(i);
            int expected = int.Parse(document[ByteTestField].Split(" ")[0]);
            AssertEquals(i, normValues.NextDoc());
            AssertEquals(expected, normValues.LongValue);
        }

        open.Dispose();
        dir.Dispose();
    }

    public virtual void BuildIndex(Directory dir)
    {
        Random random = Random();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        // we need at least 3 for maxTokenLength otherwise norms are messed up
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 3, IndexWriter.MaxTermLength));
        IndexWriterConfig config = NewIndexWriterConfig(analyzer);
        Similarity provider = new MySimProvider();
        config.Similarity = provider;
        RandomIndexWriter writer = new RandomIndexWriter(random, dir, config);
        int num = AtLeast(100);
        for (int i = 0; i < num; i++)
        {
            Document doc = new Document();
            int boost = TestUtil.NextInt(random, 1, 255);
            string value = IntStream.Range(0, boost).MapToObj((_) => Convert.ToString(boost)).Collect(Collectors.Joining(" "));
            Field f = new TextField(ByteTestField, value, Field.Store.Yes);
            doc.Add(f);
            writer.AddDocument(doc);
            doc.RemoveField(ByteTestField);
        }

        writer.Commit();
        writer.Dispose();
    }

    public class MySimProvider : PerFieldSimilarityWrapper
    {
        internal Similarity @delegate = new ClassicSimilarity();
        public override Similarity Get(string field)
        {
            if (ByteTestField.Equals(field))
            {
                return new ByteEncodingBoostSimilarity();
            }
            else
            {
                return @delegate;
            }
        }
    }

    public class ByteEncodingBoostSimilarity : Similarity
    {
        public override long ComputeNorm(FieldInvertState state)
        {
            return state.Length;
        }

        public override Similarity.SimScorer GetScorer(float boost, FieldStats fieldStats, params TermStats[] termStats)
        {
            throw new NotSupportedException();
        }
    }

    public virtual void TestEmptyValueVsNoValue()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig cfg = NewIndexWriterConfig();
        cfg.MergePolicy = NewLogMergePolicy();
        IndexWriter w = new IndexWriter(dir, cfg);
        Document doc = new Document();
        w.AddDocument(doc);
        doc.Add(NewTextField("foo", "", Field.Store.No));
        w.AddDocument(doc);
        w.ForceMerge(1);
        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        LeafReader leafReader = GetOnlyLeafReader(reader);
        NumericDocValues normValues = leafReader.GetNormValues("foo");
        AssertNotNull(normValues);
        // doc 0 does not have norms
        AssertEquals(1, normValues.NextDoc());
        AssertEquals(0, normValues.LongValue);
        reader.Dispose();
        dir.Dispose();
    }
}
