using System.Text;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.Join;

public class TestBlockJoinValidation : LuceneTestCase
{
    public static readonly int AmountOfSegments = 5;
    public static readonly int AmountOfParentDocs = 10;
    public static readonly int AmountOfChildDocs = 5;
    public static readonly int AmountOfDocsInSegment = AmountOfParentDocs + AmountOfParentDocs * AmountOfChildDocs;

    private Directory directory;
    private IndexReader indexReader;
    private IndexSearcher indexSearcher;
    private IBitSetProducer parentsFilter;

    public override void SetUp()
    {
        base.SetUp();
        directory = NewDirectory();
        IndexWriterConfig config = new IndexWriterConfig(new MockAnalyzer(Random())) { MergePolicy = NewMergePolicy(Random(), false) };
        IndexWriter indexWriter = new IndexWriter(directory, config);
        for (int i = 0; i < AmountOfSegments; i++)
        {
            IList<Document> segmentDocs = CreateDocsForSegment(i);
            indexWriter.AddDocuments(segmentDocs);
            indexWriter.Commit();
        }

        indexReader = DirectoryReader.Open(indexWriter);
        indexWriter.Dispose();
        indexSearcher = new IndexSearcher(indexReader);
        parentsFilter = new QueryBitSetProducer(new WildcardQuery(new Term("parent", "*")));
    }

    public override void TearDown()
    {
        indexReader.Dispose();
        directory.Dispose();
        base.TearDown();
    }

    public virtual void TestNextDocValidationForToParentBjq()
    {
        // TODO: This test is broken when score mode is None because BlockJoinScorer#scoreChildDocs does
        // not advance the child approximation. Adjust this test once that is fixed.
        IList<ScoreMode> validScoreModes = ListUtils.Of(ScoreMode.Avg, ScoreMode.Max, ScoreMode.Total, ScoreMode.Min);
        Query parentQueryWithRandomChild = CreateChildrenQueryWithOneParent(GetRandomChildNumber(0));
        ToParentBlockJoinQuery blockJoinQuery = new ToParentBlockJoinQuery(parentQueryWithRandomChild, parentsFilter, RandomPicks.RandomFrom(LuceneTestCase.Random(), validScoreModes));
        InvalidOperationException expected = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () =>
        {
            indexSearcher.Search(blockJoinQuery, 1);
        });
        AssertTrue(expected.GetMessage() != null && expected.GetMessage().Contains("Child query must not match same docs with parent filter"));
    }

    public virtual void TestNextDocValidationForToChildBjq()
    {
        Query parentQueryWithRandomChild = CreateParentsQueryWithOneChild(GetRandomChildNumber(0));

        ToChildBlockJoinQuery blockJoinQuery = new ToChildBlockJoinQuery(parentQueryWithRandomChild, parentsFilter);

        InvalidOperationException expected = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () =>
        {
            indexSearcher.Search(blockJoinQuery, 1);
        });
        AssertTrue(expected.GetMessage() != null && expected.GetMessage().Contains(ToChildBlockJoinQuery.InvalidQueryMessage));
    }

    public virtual void TestAdvanceValidationForToChildBjq()
    {
        Query parentQuery = MatchAllDocsQuery.Instance;
        ToChildBlockJoinQuery blockJoinQuery = new ToChildBlockJoinQuery(parentQuery, parentsFilter);
        LeafReaderContext context = indexSearcher.IndexReader.Leaves[0];
        Weight weight = indexSearcher.CreateWeight(indexSearcher.Rewrite(blockJoinQuery), Lucene.Search.ScoreMode.Complete, 1);
        Scorer scorer = weight.GetScorer(context);
        IBits parentDocs = parentsFilter.GetBitSet(context);

        int target;
        do
        {
            // make the parent scorer advance to a doc ID which is not a parent
            target = TestUtil.NextInt(Random(), 0, context.Reader.MaxDoc - 2);
        }
        while (parentDocs.Get(target + 1));
        int illegalTarget = target;
        InvalidOperationException expected = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () =>
        {
            scorer.GetIterator().Advance(illegalTarget);
        });
        AssertTrue(expected.GetMessage() != null && expected.GetMessage().Contains(ToChildBlockJoinQuery.InvalidQueryMessage));
    }

    private static IList<Document> CreateDocsForSegment(int segmentNumber)
    {
        IList<IList<Document>> blocks = new List<IList<Document>>(AmountOfParentDocs);
        for (int i = 0; i < AmountOfParentDocs; i++)
        {
            blocks.Add(CreateParentDocWithChildren(segmentNumber, i));
        }

        IList<Document> result = new List<Document>(AmountOfDocsInSegment);
        foreach (IList<Document> block in blocks)
        {
            result.AddAll(block);
        }

        return result;
    }

    private static IList<Document> CreateParentDocWithChildren(int segmentNumber, int parentNumber)
    {
        IList<Document> result = new List<Document>(AmountOfChildDocs + 1);
        for (int i = 0; i < AmountOfChildDocs; i++)
        {
            result.Add(CreateChildDoc(segmentNumber, parentNumber, i));
        }

        result.Add(CreateParentDoc(segmentNumber, parentNumber));
        return result;
    }

    private static Document CreateParentDoc(int segmentNumber, int parentNumber)
    {
        Document result = new Document();
        result.Add(NewStringField("id", CreateFieldValue(segmentNumber * AmountOfParentDocs + parentNumber), Field.Store.Yes));
        result.Add(NewStringField("parent", CreateFieldValue(parentNumber), Field.Store.No));
        result.Add(NewStringField("common_field", "1", Field.Store.No));
        return result;
    }

    private static Document CreateChildDoc(int segmentNumber, int parentNumber, int childNumber)
    {
        Document result = new Document();
        result.Add(NewStringField("id", CreateFieldValue(segmentNumber * AmountOfParentDocs + parentNumber, childNumber), Field.Store.Yes));
        result.Add(NewStringField("child", CreateFieldValue(childNumber), Field.Store.No));
        result.Add(NewStringField("common_field", "1", Field.Store.No));
        return result;
    }

    private static string CreateFieldValue(params int[] documentNumbers)
    {
        StringBuilder stringBuilder = new StringBuilder();
        foreach (int documentNumber in documentNumbers)
        {
            if (stringBuilder.Length > 0)
            {
                stringBuilder.Append("_");
            }

            stringBuilder.Append(documentNumber);
        }

        return stringBuilder.ToString();
    }

    private static Query CreateChildrenQueryWithOneParent(int childNumber)
    {
        TermQuery childQuery = new TermQuery(new Term("child", CreateFieldValue(childNumber)));
        Query randomParentQuery = new TermQuery(new Term("id", CreateFieldValue(RandomParentId)));
        BooleanQuery.Builder childrenQueryWithRandomParent = new BooleanQuery.Builder();
        childrenQueryWithRandomParent.Add(new BooleanClause(childQuery, Occur.Should));
        childrenQueryWithRandomParent.Add(new BooleanClause(randomParentQuery, Occur.Should));
        return childrenQueryWithRandomParent.Build();
    }

    private static Query CreateParentsQueryWithOneChild(int randomChildNumber)
    {
        BooleanQuery.Builder childQueryWithRandomParent = new BooleanQuery.Builder();
        Query parentsQuery = new TermQuery(new Term("parent", CreateFieldValue(RandomParentNumber)));
        childQueryWithRandomParent.Add(new BooleanClause(parentsQuery, Occur.Should));
        childQueryWithRandomParent.Add(new BooleanClause(RandomChildQuery(randomChildNumber), Occur.Should));
        return childQueryWithRandomParent.Build();
    }

    private static int RandomParentId => Random().NextInt(AmountOfParentDocs * AmountOfSegments);

    private static int RandomParentNumber => Random().NextInt(AmountOfParentDocs);

    private static Query RandomChildQuery(int randomChildNumber)
    {
        return new TermQuery(new Term("id", CreateFieldValue(RandomParentId, randomChildNumber)));
    }

    private static int GetRandomChildNumber(int notLessThan)
    {
        return notLessThan + Random().NextInt(AmountOfChildDocs - notLessThan);
    }
}
