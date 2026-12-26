using Lucene.Documents;
using Lucene.Index;
using Lucene.Search.Similarities;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Search;

/// <summary>
/// Our own: <see cref="TermScorer"/> goes a short way to the usual postings, norms and factors of a score. Whichever way it goes, a score is to the
/// bit what the similarity makes of the frequency and the norm.
/// </summary>
public class TestTermScorerDirectWay : LuceneTestCase
{
    private static readonly string[] Words = ["often", "half", "rare"];

    public virtual void TestSameScores()
    {
        int count = TestUtil.NextInt(Random(), 3000, 9000), few = TestUtil.NextInt(Random(), 1000, 3000);
        using Directory dir = NewDirectory();
        FieldType noNorms = new(TextField.TypeNotStored) { OmitNorms = true }, noFreqs = new(TextField.TypeNotStored) { IndexOptions = IndexOptions.Docs };
        FieldType neither = new(noFreqs) { OmitNorms = true };
        IndexWriterConfig config = NewIndexWriterConfig(new MockAnalyzer(Random()));
        config.Similarity = new ClassicSimilarity();
        if (Random().NextInt(4) != 0)
        {
            config.Codec = TestUtil.GetDefaultCodec();
        }

        using (var writer = new IndexWriter(dir, config))
        {
            for (int i = 0; i < count; i++)
            {
                var doc = new Document();
                doc.Add(new Field("every", Text(), TextField.TypeNotStored));
                doc.Add(new Field("noNorms", Text(), noNorms));
                doc.Add(new Field("noFreqs", Text(), noFreqs));
                doc.Add(new Field("neither", Text(), neither));
                if (Random().NextInt(3) != 0)
                {
                    doc.Add(new Field("some", Text(), TextField.TypeNotStored));
                }

                if (i < few)
                {
                    doc.Add(new Field("few", Text(), TextField.TypeNotStored));
                }

                writer.AddDocument(doc);
            }

            writer.ForceMerge(1);
        }

        using DirectoryReader reader = DirectoryReader.Open(dir);
        LeafReaderContext context = reader.Leaves[0];
        foreach (Similarity similarity in new Similarity[] { new ClassicSimilarity(), new OtherTf(), new BM25Similarity(), new BooleanSimilarity(), new LMDirichletSimilarity() })
        {
            var searcher = new IndexSearcher(reader) { Similarity = similarity };
            foreach (string field in new[] { "every", "some", "few", "noNorms", "noFreqs", "neither" })
            {
                foreach (string word in Words)
                {
                    Check(searcher, context, similarity, new Term(field, word));
                }
            }
        }
    }

    private static string Text()
    {
        var text = new List<string>();
        for (int k = 0; k < Words.Length; k++)
        {
            // mostly once or twice, but each frequency up to 32 is there
            int freq = Random().NextInt(4 << 2 * k) == 0 ? 1 + Random().NextInt(1 << Random().NextInt(6)) : 0;
            text.AddRange(Enumerable.Repeat(Words[k], freq));
        }

        text.AddRange(Enumerable.Repeat("other", Random().NextInt(30)));
        return string.Join(' ', text);
    }

    private static void Check(IndexSearcher searcher, LeafReaderContext context, Similarity similarity, Term term)
    {
        LeafReader reader = context.Reader;
        Similarity.SimScorer similar = similarity.GetScorer(1F, searcher.GetFieldStats(term.Field), searcher.GetTermStats(term, reader.GetDocFreq(term), reader.GetTotalTermFreq(term)));
        foreach (ScoreMode mode in new[] { ScoreMode.Complete, ScoreMode.TopScores })
        {
            PostingsEnum postings = reader.GetPostings(term, PostingsEnum.Freqs);
            NumericDocValues norms = reader.GetNormValues(term.Field);
            float Expected(int doc)
            {
                AssertEquals(doc, postings.DocID < doc ? postings.Advance(doc) : postings.DocID);
                return similar.Score(postings.Freq, norms != null && norms.AdvanceExact(doc) ? norms.LongValue : 1);
            }

            Scorer scorer = searcher.CreateWeight(new TermQuery(term), mode, 1F).GetScorer(context);
            DocIdSetIterator docs = scorer.GetIterator();
            var buffer = new DocAndFloatFeatureBuffer();
            int step = 0, found = 0;
            for (int doc = docs.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = step == 0 ? docs.NextDoc() : docs.Advance(doc + 1 + Random().NextInt(step)))
            {
                found++;
                for (int times = Random().NextInt(8) == 0 ? 2 : 1; times > 0; times--)
                {
                    Same(term, mode, doc, Expected(doc), scorer.Score());
                }

                if (Random().NextInt(100) == 0)
                {
                    step = new[] { 0, 3, 30, 300 }[Random().NextInt(4)];
                }

                if (Random().NextInt(200) == 0)
                {
                    scorer.NextDocsAndScores(doc + 1 + Random().NextInt(1000), null, buffer);
                    for (int i = 0; i < buffer.Size; i++)
                    {
                        Same(term, mode, buffer.Docs[i], Expected(buffer.Docs[i]), buffer.Features[i]);
                    }

                    doc = scorer.DocID;
                    if (doc == DocIdSetIterator.NoMoreDocs)
                    {
                        break;
                    }

                    Same(term, mode, doc, Expected(doc), scorer.Score());
                }
            }

            AssertTrue(found > 0);
        }
    }

    private static void Same(Term term, ScoreMode mode, int doc, float expected, float actual)
    {
        AssertEquals(term + " in " + doc + ", " + mode, BitConverter.SingleToInt32Bits(expected), BitConverter.SingleToInt32Bits(actual));
    }

    private sealed class OtherTf : ClassicSimilarity
    {
        public override float Tf(float freq)
        {
            return freq < 3 ? 0.7F * freq : 2F + freq / 7F;
        }
    }
}
