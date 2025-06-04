using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Hnsw;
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
public interface VectorScorer
{
    internal int DEFAULT_BULK_BATCH_SIZE = 64;
    /// <summary>
    /// Compute the score for the current document ID.
    /// </summary>
    /// <returns>the score for the current document ID</returns>
    /// <exception cref = "IOException">if an exception occurs during score computation</exception>
    float Score();
    /// <summary>
    /// </summary>
    /// <returns>a {@link DocIdSetIterator} over the documents.</returns>
    DocIdSetIterator GetEnumerator();
    /// <summary>
    /// An optional bulk scorer implementation that allows bulk scoring over the provided matching
    /// docs. The iterator of this instance of VectorScorer should be used and iterated in conjunction
    /// with the provided matchingDocs iterator to score only the documents that are present in both
    /// iterators. If the provided matchingDocs iterator is null, then all documents should be scored.
    /// Additionally, if the iterators are unpositioned (docID() == -1), this method should position
    /// them to the first document.
    /// </summary>
    /// <param name = "matchingDocs">Optional filter to iterate over the documents to score</param>
    /// <returns>a {@link Bulk} scorer</returns>
    /// <exception cref = "IOException">if an exception occurs during bulk scorer creation</exception>
    /// <remarks>@lucene.experimental</remarks>
    Bulk Bulk(DocIdSetIterator matchingDocs)
    {
        DocIdSetIterator iterator = matchingDocs == null ? GetEnumerator() : ConjunctionUtils.CreateConjunction(List.Of(matchingDocs, GetEnumerator()), List.Of());
        if (iterator.DocID() == -1)
        {
            iterator.NextDoc();
        }

        return ((upTo, liveDocs, buffer) =>
        {
            if (!(upTo > 0))
                Debug.Fail("upTo>0");
            buffer.GrowNoCopy(DEFAULT_BULK_BATCH_SIZE);
            int size = 0;
            float maxScore = Float.NEGATIVE_INFINITY;
            for (int doc = iterator.DocID(); doc < upTo && size < DEFAULT_BULK_BATCH_SIZE; doc = iterator.NextDoc())
            {
                if (liveDocs == null || liveDocs[doc])
                {
                    buffer.docs[size] = doc;
                    buffer.features[size] = Score();
                    maxScore = Math.Max(maxScore, buffer.features[size]);
                    ++size;
                }
            }

            buffer.size = size;
            return maxScore;
        });
    }

    /// <summary>
    /// Bulk scorer interface to score multiple vectors at once
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public interface Bulk
    {
        /// <summary>
        /// Score docs ids iterating to upTo documents, store the results in the provided buffer. Behaves
        /// similarly to {@link Scorer#nextDocsAndScores(int, Bits, DocAndFloatFeatureBuffer)}
        /// </summary>
        /// <param name = "upTo">the maximum doc ID to score</param>
        /// <param name = "liveDocs">the live docs, or null if all docs are live</param>
        /// <param name = "buffer">the buffer to store the results</param>
        /// <returns>the max score of the scored documents</returns>
        /// <exception cref = "IOException">if an exception occurs during scoring</exception>
        float NextDocsAndScores(int upTo, Bits liveDocs, DocAndFloatFeatureBuffer buffer);
        static Bulk FromRandomScorerDense(RandomVectorScorer scorer, KnnVectorValues.DocIndexIterator iterator, DocIdSetIterator matchingDocs)
        {
            DocIdSetIterator matches = matchingDocs == null ? iterator : ConjunctionUtils.CreateConjunction(List.Of(matchingDocs, iterator), List.Of());
            return ((upTo, liveDocs, buffer) =>
            {
                if (!(upTo > 0))
                    Debug.Fail("upTo>0");
                if (matches.DocID() == -1)
                {
                    matches.NextDoc();
                }

                buffer.GrowNoCopy(DEFAULT_BULK_BATCH_SIZE);
                int size = 0;
                for (int doc = matches.DocID(); doc < upTo && size < DEFAULT_BULK_BATCH_SIZE; doc = matches.NextDoc())
                {
                    if (liveDocs == null || liveDocs[doc])
                    {
                        buffer.docs[size++] = doc;
                    }
                }

                buffer.size = size;
                return scorer.BulkScore(buffer.docs, buffer.features, size);
            });
        }

        static Bulk FromRandomScorerSparse(RandomVectorScorer scorer, KnnVectorValues.DocIndexIterator iterator, DocIdSetIterator matchingDocs)
        {
            return new AnonymousBulk();
        }
    }
}