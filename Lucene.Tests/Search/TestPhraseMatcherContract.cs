using Lucene.Documents;
using Lucene.Index;
using Lucene.Search.Similarities;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestPhraseMatcherContract : LuceneTestCase
{
    public virtual void TestExactPhraseMatcherContract()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (RandomIndexWriter fw = new RandomIndexWriter(Random(), dir))
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(new TextField("body", "the quick brown fox", Field.Store.NO));
                fw.AddDocument(doc);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                LeafReaderContext context = reader.Leaves()[0];
                PhraseQuery.PostingsAndFreq[] postings = new PhraseQuery.PostingsAndFreq[2];
                Term t1 = new Term("body", "quick");
                Term t2 = new Term("body", "brown");
                Lucene.Index.Terms bodyTerms = context.Reader().Terms("body");
                Lucene.Index.TermsEnum te1 = bodyTerms.GetEnumerator();
                te1.SeekExact(t1.Bytes());
                PostingsEnum pe1 = te1.Impacts(PostingsEnum.ALL);
                Lucene.Index.TermsEnum te2 = bodyTerms.GetEnumerator();
                te2.SeekExact(t2.Bytes());
                PostingsEnum pe2 = te2.Impacts(PostingsEnum.ALL);
                postings[0] = new PhraseQuery.PostingsAndFreq(pe1, (Lucene.Index.ImpactsEnum)(pe1), 0, t1);
                postings[1] = new PhraseQuery.PostingsAndFreq(pe2, (Lucene.Index.ImpactsEnum)(pe2), 1, t2);
                IndexSearcher searcher = new IndexSearcher(reader);
                FieldStats fieldStats = searcher.FieldStats("body");
                AssertNotNull(fieldStats);
                // Same stats path as PhraseWeight#getStats (PhraseQuery#createWeight)
                TermStates ts1 = TermStates.Build(searcher, t1, true);
                TermStates ts2 = TermStates.Build(searcher, t2, true);
                AssertTrue(ts1.DocFreq() > 0);
                AssertTrue(ts2.DocFreq() > 0);
                Lucene.Search.Similarities.Similarity.SimScorer scorer = new BM25Similarity().Scorer(1F, fieldStats, searcher.TermStats(t1, ts1.DocFreq(), ts1.TotalTermFreq()), searcher.TermStats(t2, ts2.DocFreq(), ts2.TotalTermFreq()));
                ExactPhraseMatcher matcher = new ExactPhraseMatcher(postings, ScoreMode.TOP_SCORES, scorer, 1F);
                DocIdSetIterator approximation = matcher.Approximation();
                int docId = approximation.NextDoc();
                AssertNotEquals(DocIdSetIterator.NO_MORE_DOCS, docId);
                // CALL maxFreq BEFORE resetPositions
                float maxFreq = matcher.MaxFreq();
                AssertTrue(maxFreq >= 1.0F);
                // Then resetPositions
                matcher.ResetPositions();
                AssertTrue("Should have a match in doc " + docId, matcher.NextMatch());
                AssertFalse(matcher.NextMatch());
            }
        }
    }

    public virtual void TestSloppyPhraseMatcherContract()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (RandomIndexWriter fw = new RandomIndexWriter(Random(), dir))
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(new TextField("body", "the quick silver fox", Field.Store.NO));
                fw.AddDocument(doc);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                LeafReaderContext context = reader.Leaves()[0];
                Term t1 = new Term("body", "quick");
                Term t2 = new Term("body", "fox");
                PhraseQuery.PostingsAndFreq[] postings = new PhraseQuery.PostingsAndFreq[2];
                Lucene.Index.Terms bodyTerms = context.Reader().Terms("body");
                Lucene.Index.TermsEnum te1 = bodyTerms.GetEnumerator();
                te1.SeekExact(t1.Bytes());
                PostingsEnum pe1 = te1.Impacts(PostingsEnum.ALL);
                Lucene.Index.TermsEnum te2 = bodyTerms.GetEnumerator();
                te2.SeekExact(t2.Bytes());
                PostingsEnum pe2 = te2.Impacts(PostingsEnum.ALL);
                postings[0] = new PhraseQuery.PostingsAndFreq(pe1, (Lucene.Index.ImpactsEnum)(pe1), 0, t1);
                postings[1] = new PhraseQuery.PostingsAndFreq(pe2, (Lucene.Index.ImpactsEnum)(pe2), 1, t2);
                IndexSearcher searcher = new IndexSearcher(reader);
                FieldStats fieldStats = searcher.FieldStats("body");
                AssertNotNull(fieldStats);
                TermStates ts1 = TermStates.Build(searcher, t1, true);
                TermStates ts2 = TermStates.Build(searcher, t2, true);
                AssertTrue(ts1.DocFreq() > 0);
                AssertTrue(ts2.DocFreq() > 0);
                Lucene.Search.Similarities.Similarity.SimScorer scorer = new BM25Similarity().Scorer(1F, fieldStats, searcher.TermStats(t1, ts1.DocFreq(), ts1.TotalTermFreq()), searcher.TermStats(t2, ts2.DocFreq(), ts2.TotalTermFreq()));
                // Slop 2 allows "quick silver fox"
                SloppyPhraseMatcher matcher = new SloppyPhraseMatcher(postings, 2, ScoreMode.TOP_SCORES, scorer, 1F, false);
                DocIdSetIterator approximation = matcher.Approximation();
                int docId = approximation.NextDoc();
                AssertNotEquals(DocIdSetIterator.NO_MORE_DOCS, docId);
                // CALL maxFreq BEFORE resetPositions
                float maxFreq = matcher.MaxFreq();
                AssertTrue(maxFreq >= 1.0F);
                // Then resetPositions
                matcher.ResetPositions();
                AssertTrue("Should have a match in doc " + docId, matcher.NextMatch());
                AssertFalse(matcher.NextMatch());
            }
        }
    }
}
