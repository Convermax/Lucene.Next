using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using static Lucene.Search.DocIdSetIterator;

namespace Lucene.Search.Join;

public class TestBlockJoinBulkScorer : LuceneTestCase
{
    private static readonly string TypeFieldName = "type";
    private static readonly string ValueFieldName = "value";
    private static readonly string ParentFilterValue = "parent";
    private static readonly string ChildFilterValue = "child";

    private sealed class MatchValue
    {
        public static readonly MatchValue MatchA = new("A", 1);
        public static readonly MatchValue MatchB = new("B", 2);
        public static readonly MatchValue MatchC = new("C", 3);
        public static readonly MatchValue MatchD = new("D", 4);

        internal static readonly IList<MatchValue> Values = ListUtils.Of(MatchA, MatchB, MatchC, MatchD);

        private readonly string text;
        private readonly int score;

        private MatchValue(string text, int score)
        {
            this.text = text;
            this.score = score;
        }

        public string GetText()
        {
            return text;
        }

        public int GetScore()
        {
            return score;
        }

        public override string ToString()
        {
            return text;
        }

        public static MatchValue Random()
        {
            return RandomPicks.RandomFrom(LuceneTestCase.Random(), Values);
        }
    }

    private record ChildDocMatch(int DocId, IList<MatchValue> Matches)
    {
        public IList<MatchValue> Matches { get; init; } = Collections.UnmodifiableList(Matches);
    }

    private static Dictionary<int, IList<ChildDocMatch>> PopulateRandomIndex(RandomIndexWriter writer, int maxParentDocCount, int maxChildDocCount, int maxChildDocMatches)
    {
        Dictionary<int, IList<ChildDocMatch>> expectedMatches = new Dictionary<int, IList<ChildDocMatch>>();
        int parentDocCount = Random().NextInt(1, maxParentDocCount + 1);
        int currentDocId = 0;
        for (int i = 0; i < parentDocCount; i++)
        {
            int childDocCount = Random().NextInt(maxChildDocCount + 1);
            IList<Document> docs = new List<Document>(childDocCount);
            IList<ChildDocMatch> childDocMatches = new List<ChildDocMatch>(childDocCount);

            for (int j = 0; j < childDocCount; j++)
            {
                // Build a child doc
                Document childDoc = new Document();
                childDoc.Add(NewStringField(TypeFieldName, ChildFilterValue, Field.Store.No));
                int matchCount = Random().NextInt(maxChildDocMatches + 1);
                IList<MatchValue> matchValues = new List<MatchValue>(matchCount);
                for (int k = 0; k < matchCount; k++)
                {
                    // Add a match to the child doc
                    MatchValue matchValue = MatchValue.Random();
                    matchValues.Add(matchValue);
                    childDoc.Add(NewStringField(ValueFieldName, matchValue.GetText(), Field.Store.No));
                }

                docs.Add(childDoc);
                childDocMatches.Add(new ChildDocMatch(currentDocId++, matchValues));
            }

            // Build a parent doc
            Document parentDoc = new Document();
            parentDoc.Add(NewStringField(TypeFieldName, ParentFilterValue, Field.Store.No));
            docs.Add(parentDoc);

            // Don't add parent docs with no children to expectedMatches
            if (childDocCount > 0)
            {
                expectedMatches.Put(currentDocId, childDocMatches);
            }

            currentDocId++;

            writer.AddDocuments(docs);
        }

        return expectedMatches;
    }

    private static void PopulateStaticIndex(RandomIndexWriter writer)
    {
        // Use these vars to improve readability when defining the docs
        string A = MatchValue.MatchA.GetText();
        string B = MatchValue.MatchB.GetText();
        string C = MatchValue.MatchC.GetText();
        string D = MatchValue.MatchD.GetText();

        foreach (string[][] values in Arrays.AsList(new string[][] { new string[] { A, B }, new string[] { A, B, C } }, new string[][] { new string[] { A }, new string[] { B } }, new string[][] { new string[] { } }, new string[][] { new string[] { A, B, C }, new string[] { A, B, C, D } }, new string[][] { new string[] { B } }, new string[][] { new string[] { B, C }, new string[] { A, B }, new string[] { A, C } }))
        {
            IList<Document> docs = new List<Document>();
            foreach (string[] value in values)
            {
                Document childDoc = new Document();
                childDoc.Add(NewStringField(TypeFieldName, ChildFilterValue, Field.Store.No));
                foreach (string v in value)
                {
                    childDoc.Add(NewStringField(ValueFieldName, v, Field.Store.No));
                }

                docs.Add(childDoc);
            }

            Document parentDoc = new Document();
            parentDoc.Add(NewStringField(TypeFieldName, ParentFilterValue, Field.Store.No));
            docs.Add(parentDoc);

            writer.AddDocuments(docs);
        }
    }

    private static Dictionary<int, float> ComputeExpectedScores(Dictionary<int, IList<ChildDocMatch>> expectedMatches, ScoreMode joinScoreMode, Lucene.Search.ScoreMode searchScoreMode)
    {
        Dictionary<int, float> expectedScores = new Dictionary<int, float>();
        foreach (var entry in expectedMatches.GetEntrySet())
        {
            // Filter out child docs with no matches since those will never contribute to the score
            IList<ChildDocMatch> childDocMatches = entry.GetValue().Stream().Filter(m => !m.Matches.IsEmpty()).ToList();
            if (childDocMatches.IsEmpty())
            {
                continue;
            }

            double expectedScore = 0;
            if (searchScoreMode.NeedsScores)
            {
                bool firstScore = true;
                foreach (ChildDocMatch childDocMatch in childDocMatches)
                {
                    float expectedChildDocScore = ComputeExpectedScore(childDocMatch);
                    switch (joinScoreMode)
                    {
                        case ScoreMode.Total:
                        case ScoreMode.Avg:
                            expectedScore += expectedChildDocScore;
                            break;
                        case ScoreMode.Min:
                            expectedScore = firstScore ? expectedChildDocScore : Math.Min(expectedScore, expectedChildDocScore);
                            break;
                        case ScoreMode.Max:
                            expectedScore = Math.Max(expectedScore, expectedChildDocScore);
                            break;
                        case ScoreMode.None:
                            break;
                        default:
                            throw new InvalidOperationException();
                    }

                    firstScore = false;
                }

                if (joinScoreMode == ScoreMode.Avg)
                {
                    expectedScore /= childDocMatches.Count;
                }
            }

            expectedScores.Put(entry.GetKey(), (float)expectedScore);
        }

        return expectedScores;
    }

    private static float ComputeExpectedScore(ChildDocMatch childDocMatch)
    {
        float expectedScore = 0.0F;
        HashSet<MatchValue> matchValueSet = new HashSet<MatchValue>(childDocMatch.Matches);
        foreach (MatchValue matchValue in matchValueSet)
        {
            expectedScore += matchValue.GetScore();
        }

        return expectedScore;
    }

    private static ToParentBlockJoinQuery BuildQuery(ScoreMode scoreMode)
    {
        BooleanQuery.Builder childQueryBuilder = new BooleanQuery.Builder();
        foreach (MatchValue matchValue in MatchValue.Values)
        {
            childQueryBuilder.Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term(ValueFieldName, matchValue.GetText()))), matchValue.GetScore()), Occur.Should);
        }

        IBitSetProducer parentsFilter = new QueryBitSetProducer(new TermQuery(new Term(TypeFieldName, ParentFilterValue)));
        return new ToParentBlockJoinQuery(childQueryBuilder.Build(), parentsFilter, scoreMode);
    }

    private static void AssertScores(BulkScorer bulkScorer, Lucene.Search.ScoreMode scoreMode, float? minScore, Dictionary<int, float> expectedScores)
    {
        AssertScores(bulkScorer, scoreMode, minScore, ListUtils.Of(expectedScores));
    }

    private static void AssertScores(BulkScorer bulkScorer, Lucene.Search.ScoreMode scoreMode, float? minScore, IList<Dictionary<int, float>> expectedScoresList)
    {
        Dictionary<int, float> actualScores = new Dictionary<int, float>();
        bulkScorer.Score(new AnonymousLeafCollector(minScore, actualScores, scoreMode), null, 0, NoMoreDocs);

        if (expectedScoresList.Count == 1)
        {
            AssertEquals(expectedScoresList.GetFirst(), actualScores);
        }
        else
        {
            AssertEqualsToOneOf(expectedScoresList, actualScores);
        }
    }

    private sealed class AnonymousLeafCollector(float? minScore, Dictionary<int, float> actualScores, Lucene.Search.ScoreMode scoreMode) : ILeafCollector
    {
        private Scorable scorer;

        public void SetScorer(Scorable scorer)
        {
            AssertNotNull(scorer);
            this.scorer = scorer;
            if (minScore != null)
            {
                this.scorer.SetMinCompetitiveScore(minScore.Value);
            }
        }

        public void Collect(int doc)
        {
            AssertNotNull(scorer);
            actualScores.Put(doc, scoreMode.NeedsScores ? scorer.Score() : 0);
        }
    }

    private static void AssertEqualsToOneOf<T>(IList<T> expectedList, T actual)
    {
        bool foundMatch = false;
        foreach (object expected in expectedList)
        {
            if (Objects.Equals(expected, actual))
            {
                foundMatch = true;
                break;
            }
        }

        if (!foundMatch)
        {
            throw new InvalidOperationException("expected one of: " + expectedList + " but was: " + actual);
        }
    }

    // TODO: incredibly slow
    [Nightly]
    public virtual void TestScoreRandomIndices()
    {
        for (int i = 0; i < 200 * RandomMultiplier; i++)
        {
            using (Directory dir = NewDirectory())
            {
                Dictionary<int, IList<ChildDocMatch>> expectedMatches;
                IndexWriterConfig iwc = NewIndexWriterConfig();
                iwc.MergePolicy = /* retain doc id order */ NewLogMergePolicy();
                using (RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc))
                {
                    w.w.Config.Codec.CompoundFormat.ShouldUseCompoundFile = Random().NextBoolean();

                    expectedMatches = PopulateRandomIndex(w, TestUtil.NextInt(Random(), 10 * RandomMultiplier, 30 * RandomMultiplier), 20, 3);
                    w.ForceMerge(1);
                }

                using (IndexReader reader = DirectoryReader.Open(dir))
                {
                    IndexSearcher searcher = NewSearcher(reader);
                    ScoreMode joinScoreMode = RandomPicks.RandomFrom(LuceneTestCase.Random(), Enum.GetValues<ScoreMode>());
                    Lucene.Search.ScoreMode searchScoreMode = RandomPicks.RandomFrom(LuceneTestCase.Random(), Enum.GetValues<Lucene.Search.ScoreMode>());
                    Dictionary<int, float> expectedScores = ComputeExpectedScores(expectedMatches, joinScoreMode, searchScoreMode);

                    ToParentBlockJoinQuery query = BuildQuery(joinScoreMode);
                    Weight weight = searcher.CreateWeight(searcher.Rewrite(query), searchScoreMode, 1);
                    ScorerSupplier ss = weight.GetScorerSupplier(searcher.IndexReader.Leaves[0]);
                    if (ss == null)
                    {
                        // Score supplier will be null when there are no matches
                        AssertTrue(expectedScores.IsEmpty());
                        continue;
                    }

                    AssertScores(ss.GetBulkScorer(), searchScoreMode, null, expectedScores);
                }
            }
        }
    }

    public virtual void TestSetMinCompetitiveScoreWithScoreModeMax()
    {
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.MergePolicy = /* retain doc id order */ NewLogMergePolicy();
            using (RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc))
            {
                w.w.Config.Codec.CompoundFormat.ShouldUseCompoundFile = Random().NextBoolean();
                PopulateStaticIndex(w);
                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                ToParentBlockJoinQuery query = BuildQuery(ScoreMode.Max);
                Lucene.Search.ScoreMode scoreMode = Lucene.Search.ScoreMode.TopScores;
                Weight weight = searcher.CreateWeight(searcher.Rewrite(query), scoreMode, 1);

                {
                    Dictionary<int, float> expectedScores = new Dictionary<int, float> { [2] = 6.0F, [5] = 2.0F, [10] = 10.0F, [12] = 2.0F, [16] = 5.0F };

                    ScorerSupplier ss = weight.GetScorerSupplier(searcher.IndexReader.Leaves[0]);
                    ss.SetTopLevelScoringClause();
                    AssertScores(ss.GetBulkScorer(), scoreMode, null, expectedScores);
                }

                {
                    // This test case has two potential results.
                    // If all docs are scored in the same batch, then doc 16 is collected because
                    // MaxScoreBulkScorer scores assuming A will match in doc 13, leading to a potential max
                    // score of 6.
                    // If the scoring is split across two or more batches, then doc 16 is not collected
                    // because MaxScoreBulkScorer does not assume A will match in doc 13, leading to a
                    // potential max score of 5.
                    Dictionary<int, float> expectedScores1 = new Dictionary<int, float> { [2] = 6.0F, [10] = 10.0F };
                    Dictionary<int, float> expectedScores2 = new Dictionary<int, float> { [2] = 6.0F, [10] = 10.0F, [16] = 5.0F };

                    ScorerSupplier ss = weight.GetScorerSupplier(searcher.IndexReader.Leaves[0]);
                    ss.SetTopLevelScoringClause();
                    AssertScores(ss.GetBulkScorer(), scoreMode, 6.0F, ListUtils.Of(expectedScores1, expectedScores2));
                }

                {
                    Dictionary<int, float> expectedScores = new Dictionary<int, float>();

                    ScorerSupplier ss = weight.GetScorerSupplier(searcher.IndexReader.Leaves[0]);
                    ss.SetTopLevelScoringClause();
                    AssertScores(ss.GetBulkScorer(), scoreMode, 11.0F, expectedScores);
                }
            }
        }
    }

    public virtual void TestSetMinCompetitiveScoreWithScoreModeNone()
    {
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.MergePolicy = /* retain doc id order */ NewLogMergePolicy();
            using (RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc))
            {
                w.w.Config.Codec.CompoundFormat.ShouldUseCompoundFile = Random().NextBoolean();
                PopulateStaticIndex(w);
                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                ToParentBlockJoinQuery query = BuildQuery(ScoreMode.None);
                Lucene.Search.ScoreMode scoreMode = Lucene.Search.ScoreMode.TopScores;
                Weight weight = searcher.CreateWeight(searcher.Rewrite(query), scoreMode, 1);

                {
                    Dictionary<int, float> expectedScores = new Dictionary<int, float> { [2] = 0.0F, [5] = 0.0F, [10] = 0.0F, [12] = 0.0F, [16] = 0.0F };

                    ScorerSupplier ss = weight.GetScorerSupplier(searcher.IndexReader.Leaves[0]);
                    ss.SetTopLevelScoringClause();
                    AssertScores(ss.GetBulkScorer(), scoreMode, null, expectedScores);
                }

                {
                    Dictionary<int, float> expectedScores = new Dictionary<int, float> { [2] = 0.0F, [5] = 0.0F, [10] = 0.0F, [12] = 0.0F, [16] = 0.0F };

                    ScorerSupplier ss = weight.GetScorerSupplier(searcher.IndexReader.Leaves[0]);
                    ss.SetTopLevelScoringClause();
                    AssertScores(ss.GetBulkScorer(), scoreMode, 0.0F, expectedScores);
                }

                {
                    Dictionary<int, float> expectedScores = new Dictionary<int, float>();

                    ScorerSupplier ss = weight.GetScorerSupplier(searcher.IndexReader.Leaves[0]);
                    ss.SetTopLevelScoringClause();
                    AssertScores(ss.GetBulkScorer(), scoreMode, MathUtils.NextUp(0F), expectedScores);
                }
            }
        }
    }
}
