using Lucene.Index;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Search;
public class RescoreTopNQuery : Query
{
    private readonly int n;
    private readonly Query query;
    private readonly DoubleValuesSource valuesSource;
    /// <summary>
    /// Execute the inner Query, re-score using a customizable DoubleValueSource and trim down the
    /// result to k
    /// </summary>
    /// <param name = "query">the query to execute as initial phase</param>
    /// <param name = "valuesSource">the double value source to re-score</param>
    /// <param name = "n">the number of documents to find</param>
    /// <exception cref = "IllegalArgumentException">if <code>n</code> is less than 1</exception>
    public RescoreTopNQuery(Query query, DoubleValuesSource valuesSource, int n)
    {
        if (n < 1)
        {
            throw new ArgumentException("n must be >= 1");
        }

        this.query = query;
        this.valuesSource = valuesSource;
        this.n = n;
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        DoubleValuesSource rewrittenValueSource = valuesSource.Rewrite(indexSearcher);
        IndexReader reader = indexSearcher.GetIndexReader();
        Query rewritten = indexSearcher.Rewrite(query);
        Weight weight = indexSearcher.CreateWeight(rewritten, ScoreMode.COMPLETE_NO_SCORES, 1.0F);
        HitQueue queue = new HitQueue(n, false);
        int originalCount = 0;
        foreach (var leaf in reader.Leaves())
        {
            Scorer innerScorer = weight.Scorer(leaf);
            if (innerScorer == null)
            {
                continue;
            }

            DoubleValues rescores = rewrittenValueSource.GetValues(leaf, GetDoubleValues(innerScorer));
            DocIdSetIterator iterator = innerScorer.GetEnumerator();
            while (iterator.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
            {
                int docId = iterator.DocID();
                if (rescores.AdvanceExact(docId))
                {
                    double v = rescores.DoubleValue();
                    queue.InsertWithOverflow(new ScoreDoc(leaf.docBase + docId, (float)(v)));
                }
                else
                {
                    queue.InsertWithOverflow(new ScoreDoc(leaf.docBase + docId, 0F));
                }

                originalCount++;
            }
        }

        int i = 0;
        ScoreDoc[] scoreDocs = new ScoreDoc[queue.Size()];
        foreach (ScoreDoc topDoc in queue)
        {
            scoreDocs[i++] = topDoc;
        }

        TopDocs topDocs = new TopDocs(new TotalHits(originalCount, TotalHits.Relation.EQUAL_TO), scoreDocs);
        return DocAndScoreQuery.CreateDocAndScoreQuery(reader, topDocs, 0);
    }

    private DoubleValues GetDoubleValues(Scorer innerScorer)
    {
        // if the value source doesn't need document score to compute value, return null
        if (valuesSource.NeedsScores() == false)
        {
            return null;
        }

        return DoubleValuesSource.FromScorer(innerScorer);
    }

    public override int GetHashCode()
    {
        int result = valuesSource.GetHashCode();
        result = 31 * result + Objects.Hash(query, n);
        return result;
    }

    public override bool Equals(Query o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        RescoreTopNQuery that = (RescoreTopNQuery)(o);
        return Objects.Equals(query, that.query) && Objects.Equals(valuesSource, that.valuesSource) && n == that.n;
    }

    public override void Visit(QueryVisitor visitor)
    {
        query.Visit(visitor);
    }

    public override string ToString(string field)
    {
        return GetType().GetSimpleName() + ":" + query.ToString(field) + ":" + valuesSource.ToString() + "[" + n + "]";
    }

    /// <summary>
    /// Utility method to create a new RescoreTopNQuery which uses full-precision vectors for
    /// rescoring.
    /// </summary>
    /// <param name = "in">the inner Query to rescore</param>
    /// <param name = "targetVector">the target vector to compute score</param>
    /// <param name = "field">the vector field to compute score</param>
    /// <param name = "n">the number of results to keep</param>
    /// <returns>the RescoreTopNQuery</returns>
    public static Query CreateFullPrecisionRescorerQuery(Query @in, float[] targetVector, string field, int n)
    {
        DoubleValuesSource valuaSource = new FullPrecisionFloatVectorSimilarityValuesSource(targetVector, field);
        return new RescoreTopNQuery(@in, valuaSource, n);
    }

    /// <summary>
    /// Utility method to create a new RescoreTopNQuery which uses half-precision (FLOAT16) vectors for
    /// rescoring.
    /// </summary>
    /// <param name = "in">the inner Query to rescore</param>
    /// <param name = "targetVector">the target vector to compute score, as FLOAT16 bit patterns</param>
    /// <param name = "field">the vector field to compute score</param>
    /// <param name = "n">the number of results to keep</param>
    /// <returns>the RescoreTopNQuery</returns>
    public static Query CreateFullPrecisionRescorerQuery(Query @in, short[] targetVector, string field, int n)
    {
        DoubleValuesSource valuesSource = new FullPrecisionFloat16VectorSimilarityValuesSource(targetVector, field);
        return new RescoreTopNQuery(@in, valuesSource, n);
    }

    /// <summary>
    /// Creates a {@code RescoreTopNQuery} that computes top N results using multi-vector similarity
    /// comparisons against a late interaction field.
    /// 
    /// <p>Note: This query computes late interaction field similarity for the entire match-set of
    /// wrapped query, and returns a new query with only top-N hits in the match-set. This is typically
    /// useful in combining a query's results with other queries for hybrid search. To simply rerank
    /// the top N hits without scoring entire match-set, see {@link LateInteractionRescorer}.
    /// </summary>
    /// <param name = "in">the inner Query to rescore</param>
    /// <param name = "n">number of results to keep</param>
    /// <param name = "fieldName">the {@link Lucene.document.LateInteractionField} for recomputing
    ///     top N hits</param>
    /// <param name = "queryVector">query multi-vector to use for similarity comparisons</param>
    /// <param name = "vectorSimilarityFunction">function to use for vector similarity comparisons.</param>
    public static Query CreateLateInteractionQuery(Query @in, int n, string fieldName, float[][] queryVector, VectorSimilarityFunction vectorSimilarityFunction)
    {
        LateInteractionFloatValuesSource valuesSource = new LateInteractionFloatValuesSource(fieldName, queryVector, vectorSimilarityFunction);
        return new RescoreTopNQuery(@in, valuesSource, n);
    }
}
