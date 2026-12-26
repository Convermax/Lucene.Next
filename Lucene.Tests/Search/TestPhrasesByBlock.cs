using Lucene.Documents;
using Lucene.Index;
using Lucene.Search.Similarities;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Our own: the documents that several words have in common are found block by block, and the positions of a phrase are compared many at a time, in ways
/// that Java does not have. Whatever is asked, it has to be what a look at every document finds.
/// </summary>
public class TestPhrasesByBlock : LuceneTestCase
{
    // of how many documents one has the word
    private static readonly double[] Gaps = [1.02, 1.5, 2, 4, 9, 30, 200, 3000];

    private Directory dir;
    private DirectoryReader reader;
    private LeafReader leaf;
    // positions[word][document], null where the word is not
    private int[][][] positions;
    private int maxDoc;

    private void Index(bool withOffsetsAndPayloads)
    {
        dir = Random().NextBoolean() ? new MMapDirectory(CreateTempDir("mapped")) : NewDirectory();
        maxDoc = AtLeast(8_000);
        positions = new int[Gaps.Length][][];
        for (int w = 0; w < Gaps.Length; w++)
            positions[w] = new int[maxDoc][];
        FieldType type = new FieldType(TextField.TypeNotStored);
        if (withOffsetsAndPayloads)
            type.IndexOptions = IndexOptions.DocsAndFreqsAndPositionsAndOffsets;
        using (IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())) { Codec = TestUtil.GetDefaultCodec(), MergePolicy = new LogDocMergePolicy() }))
        {
            for (int doc = 0; doc < maxDoc; doc++)
            {
                List<Token> tokens = [];
                var found = new List<int>[Gaps.Length];
                int position = -1, times = Random().NextInt(300) == 0 ? 1 + Random().NextInt(400) : 1 + Random().NextInt(Random().NextInt(20) == 0 ? 12 : 2);
                for (int time = 0; time < times; time++)
                {
                    for (int w = 0; w < Gaps.Length; w++)
                    {
                        // the order of the words is that of their numbers, more often than not
                        int word = Random().NextInt(4) == 0 ? Random().NextInt(Gaps.Length) : w;
                        if (Random().NextDouble() * Gaps[word] >= 1)
                            continue;
                        // sometimes at the same position, or further away
                        int increment = tokens.Count > 0 && Random().NextInt(10) == 0 ? 0 : Random().NextInt(20) == 0 ? 1 + Random().NextInt(300) : 1;
                        // The same word twice at one position counts twice, but Java takes the word that is there least often for the most there can be
                        if (increment == 0 && found[word]?[^1] == position)
                            continue;
                        position += increment;
                        Token token = new Token("w" + word, increment, tokens.Count * 4, tokens.Count * 4 + 2);
                        if (withOffsetsAndPayloads && Random().NextInt(3) != 0)
                            token.Payload = new BytesRef(new byte[Random().NextInt(5)]);
                        tokens.Add(token);
                        (found[word] ??= []).Add(position);
                    }
                }

                for (int w = 0; w < Gaps.Length; w++)
                    positions[w][doc] = found[w]?.ToArray();
                Document document = new Document();
                document.Add(new Field("text", new CannedTokenStream(tokens.ToArray()), type));
                writer.AddDocument(document);
            }

            writer.ForceMerge(1);
        }

        reader = DirectoryReader.Open(dir);
        leaf = GetOnlyLeafReader(reader);
    }

    public override void TearDown()
    {
        reader?.Dispose();
        dir?.Dispose();
        base.TearDown();
    }

    private int[] SomeWords()
    {
        var words = new int[2 + Random().NextInt(Random().NextInt(3) == 0 ? 4 : 2)];
        for (int i = 0; i < words.Length; i++)
        {
            do
                words[i] = Random().NextInt(Gaps.Length);
            while (leaf.GetDocFreq(new Term("text", "w" + words[i])) == 0);
        }

        return words;
    }

    public virtual void TestCommonDocuments()
    {
        Index(Random().NextBoolean());
        for (int round = 0; round < 60; round++)
        {
            int[] words = SomeWords().Distinct().ToArray();
            if (words.Length < 2)
                continue;
            int flags = Random().NextInt(3) switch { 0 => PostingsEnum.None, 1 => PostingsEnum.Freqs, _ => PostingsEnum.Positions };
            bool withImpacts = Random().NextBoolean();
            PostingsEnum[] postings = Array.ConvertAll(words, word =>
            {
                TermsEnum terms = leaf.GetTerms("text").GetIterator();
                AssertTrue(terms.SeekExact(new BytesRef("w" + word)));
                return withImpacts ? terms.GetImpacts(flags) : terms.GetPostings(null, flags);
            });
            DocIdSetIterator common = ConjunctionUtils.IntersectIterators(postings.ToList<DocIdSetIterator>());
            int jump = 1 << TestUtil.NextInt(Random(), 0, 11), read = Random().NextInt(4);
            for (int doc = -1; doc != DocIdSetIterator.NoMoreDocs;)
            {
                int target = Random().NextInt(3) != 0 ? doc + 1 : doc + 1 + Random().NextInt(jump);
                if (withImpacts && Random().NextInt(5) == 0)
                {
                    foreach (PostingsEnum each in postings)
                    {
                        if (Random().NextInt(4) != 0)
                            ((ImpactsEnum)each).AdvanceShallow(target);
                    }
                }

                int expected = target;
                while (expected < maxDoc && !words.All(word => positions[word][expected] != null))
                    expected++;
                if (expected >= maxDoc)
                    expected = DocIdSetIterator.NoMoreDocs;
                AssertEquals(expected, doc = target == doc + 1 && Random().NextBoolean() ? common.NextDoc() : common.Advance(target));
                AssertEquals(expected, common.DocID);
                for (int i = 0; i < words.Length && doc != DocIdSetIterator.NoMoreDocs; i++)
                {
                    AssertEquals(doc, postings[i].DocID);
                    int[] all = positions[words[i]][doc];
                    if (Random().NextInt(4) < read && flags != PostingsEnum.None)
                    {
                        AssertEquals("document " + doc, all.Length, postings[i].Freq);
                    }

                    if (Random().NextInt(4) < read && flags == PostingsEnum.Positions)
                    {
                        // some of them, or all
                        int count = Random().NextBoolean() ? all.Length : Random().NextInt(all.Length + 1);
                        for (int k = 0; k < count; k++)
                            AssertEquals("document " + doc, all[k], postings[i].NextPosition());
                    }
                }
            }
        }
    }

    public virtual void TestAllPositions()
    {
        Index(Random().NextBoolean());
        int[] found = [];
        for (int round = 0; round < 40; round++)
        {
            int word = SomeWords()[0], jump = 1 << TestUtil.NextInt(Random(), 0, 11);
            TermsEnum terms = leaf.GetTerms("text").GetIterator();
            AssertTrue(terms.SeekExact(new BytesRef("w" + word)));
            var postings = (Codecs.Lucene104.Lucene104PostingsReader.BlockPostingsEnum)(Random().NextBoolean() ? terms.GetImpacts(PostingsEnum.Positions) : terms.GetPostings(null, PostingsEnum.Positions));
            AssertTrue(postings.HasPositionsOnly);
            for (int doc = postings.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = Random().NextInt(3) != 0 ? postings.NextDoc() : postings.Advance(doc + 1 + Random().NextInt(jump)))
            {
                int[] expected = positions[word][doc];
                switch (Random().NextInt(4))
                {
                    case 0:
                        // none is read
                        break;
                    case 1:
                        for (int i = Random().NextInt(expected.Length + 1), k = 0; k < i; k++)
                            AssertEquals("document " + doc, expected[k], postings.NextPosition());
                        break;
                    default:
                        int count = postings.AllPositions(ref found);
                        AssertEquals("document " + doc, expected.Length, count);
                        AssertTrue("document " + doc, expected.AsSpan().SequenceEqual(found.AsSpan(0, count)));
                        for (int i = 0; i < 4; i++)
                            AssertEquals(int.MaxValue, found[count + i]);
                        break;
                }
            }
        }
    }

    /// <summary>The score is how often the phrase is there.</summary>
    private sealed class Frequency : Similarity
    {
        public override long ComputeNorm(FieldInvertState state) => 1;

        public override SimScorer GetScorer(float boost, FieldStats fieldStats, params TermStats[] termStats) => new Scorer();

        private sealed class Scorer : SimScorer
        {
            public override float Score(float freq, long norm) => freq;
        }
    }

    public virtual void TestPhrases()
    {
        Index(Random().NextBoolean());
        // no cache, no other wrapper
        IndexSearcher searcher = new IndexSearcher(reader) { Similarity = new Frequency(), QueryCache = null };
        for (int round = 0; round < 60; round++)
        {
            int[] words = SomeWords(), offsets = new int[words.Length];
            PhraseQuery.Builder builder = new PhraseQuery.Builder();
            for (int i = 0; i < words.Length; i++)
            {
                offsets[i] = i == 0 ? Random().NextInt(3) : offsets[i - 1] + (Random().NextInt(4) == 0 ? Random().NextInt(4) : 1);
                builder.Add(new Term("text", "w" + words[i]), offsets[i]);
            }

            Query query = builder.Build();
            var expected = new Dictionary<int, int>();
            for (int doc = 0; doc < maxDoc; doc++)
            {
                if (!words.All(word => positions[word][doc] != null))
                    continue;
                int count = positions[words[0]][doc].Count(first => Enumerable.Range(1, words.Length - 1).All(i => Array.IndexOf(positions[words[i]][doc], first + offsets[i] - offsets[0]) >= 0));
                if (count > 0)
                    expected[doc] = count;
            }

            AssertEquals(query.ToString(), expected.Count, searcher.Count(query));
            int most = Random().NextBoolean() ? maxDoc : 1 + Random().NextInt(20);
            ScoreDoc[] hits = searcher.Search(query, most).ScoreDocs;
            var best = expected.OrderByDescending(hit => hit.Value).ThenBy(hit => hit.Key).Take(most).ToArray();
            AssertEquals(query.ToString(), best.Length, hits.Length);
            for (int i = 0; i < hits.Length; i++)
            {
                AssertEquals(query.ToString(), best[i].Key, hits[i].Doc);
                AssertEquals(query.ToString(), (float)best[i].Value, hits[i].Score, 0F);
            }

            // as a part of another query, and its places in the text
            int other = SomeWords()[0];
            Query both = new BooleanQuery.Builder().Add(query, Occur.Must).Add(new TermQuery(new Term("text", "w" + other)), Occur.Filter).Build();
            AssertEquals(both.ToString(), expected.Count(hit => positions[other][hit.Key] != null), searcher.Count(both));
            Weight weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.CompleteNoScores, 1);
            foreach (int doc in expected.Keys.Take(20))
            {
                IMatchesIterator matches = weight.GetMatches(reader.Leaves[0], doc).GetMatches("text");
                int count = 0;
                while (matches.Next())
                    count++;
                AssertEquals(query + " in " + doc, expected[doc], count);
            }
        }
    }
}
