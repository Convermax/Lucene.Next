using J2N;
using J2N.Collections;
using J2N.IO;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading;
using J2N.Threading.Atomic;
using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Hnsw;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Xunit;
using Xunit.Abstractions;
using static Lucene.Search.SkipBlockRangeIterator;

namespace Lucene.Search;
public interface VectorScorer
{
    internal static int DEFAULT_BULK_BATCH_SIZE = 64;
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
    /// Additionally, if the iterators are unpositioned (docID() == -1), the first call to {@link
    /// Bulk#nextDocsAndScores} should position them to the first document.
    /// </summary>
    /// <param name = "matchingDocs">Optional filter to iterate over the documents to score</param>
    /// <returns>a {@link Bulk} scorer</returns>
    /// <exception cref = "IOException">if an exception occurs during bulk scorer creation</exception>
    /// <remarks>@lucene.experimental</remarks>
    BulkClass Bulk(DocIdSetIterator matchingDocs)
    {
        DocIdSetIterator iterator = matchingDocs == null ? GetEnumerator() : ConjunctionUtils.CreateConjunction(new List<DocIdSetIterator> { matchingDocs, GetEnumerator() }, new List<TwoPhaseIterator> { });

        return BulkClass.Create((upTo, liveDocs, buffer) =>
        {
            if (Asserts.Enabled && !(upTo > 0))
                throw new InvalidOperationException("upTo>0");
            if (iterator.DocID() == -1)
            {
                iterator.NextDoc();
            }

            buffer.GrowNoCopy(DEFAULT_BULK_BATCH_SIZE);
            int size = 0;
            float maxScore = float.NegativeInfinity;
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
    public interface BulkClass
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
        static BulkClass FromRandomScorerDense(RandomVectorScorer scorer, KnnVectorValues.DocIndexIterator iterator, DocIdSetIterator matchingDocs)
        {
            DocIdSetIterator matches = matchingDocs == null ? iterator : ConjunctionUtils.CreateConjunction(new List<DocIdSetIterator> { matchingDocs, iterator }, new List<TwoPhaseIterator> { });
            return BulkClass.Create((upTo, liveDocs, buffer) =>
            {
                if (Asserts.Enabled && !(upTo > 0))
                    throw new InvalidOperationException("upTo>0");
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

        static BulkClass FromRandomScorerSparse(RandomVectorScorer scorer, KnnVectorValues.DocIndexIterator iterator, DocIdSetIterator matchingDocs)
        {
            return new AnonymousBulk(scorer, iterator, matchingDocs);
        }

        class AnonymousBulk(RandomVectorScorer scorer, KnnVectorValues.DocIndexIterator iterator, DocIdSetIterator matchingDocs) : BulkClass
        {
            DocIdSetIterator matches =
            matchingDocs == null
                ? iterator
                : ConjunctionUtils.CreateConjunction(new List<DocIdSetIterator> { matchingDocs, iterator }, new List<TwoPhaseIterator>());
            int[] docIds = new int[0];

            public float NextDocsAndScores(int upTo, Bits liveDocs, DocAndFloatFeatureBuffer buffer)
            {
                if (Asserts.Enabled && !(upTo > 0))
                    throw new InvalidOperationException("upTo > 0");
                if (matches.DocID() == -1) {
                    matches.NextDoc();
                }
                buffer.GrowNoCopy(DEFAULT_BULK_BATCH_SIZE);
                docIds = ArrayUtil.GrowNoCopy(docIds, DEFAULT_BULK_BATCH_SIZE);
                int size = 0;
                for (int doc = matches.DocID();
                    doc < upTo && size < DEFAULT_BULK_BATCH_SIZE;
                    doc = matches.NextDoc())
                {
                    if (liveDocs == null || liveDocs.Get(doc))
                    {
                        buffer.docs[size] = iterator.Index();
                        docIds[size] = doc;
                        ++size;
                    }
                }
                buffer.size = size;
                float maxScore = scorer.BulkScore(buffer.docs, buffer.features, size);
                // copy back the real doc IDs
                Array.Copy(docIds, 0, buffer.docs, 0, size);
                return maxScore;
            }
        }

        public static BulkClass Create(Func<int , Bits , DocAndFloatFeatureBuffer, float> deleg)
        {
            return new AnonymousBulkClass(deleg);
        }

        class AnonymousBulkClass : BulkClass
        {
            private Func<int, Bits, DocAndFloatFeatureBuffer, float> deleg;

            public AnonymousBulkClass(Func<int, Bits, DocAndFloatFeatureBuffer, float> deleg)
            {
                this.deleg = deleg;
            }

            public float NextDocsAndScores(int upTo, Bits liveDocs, DocAndFloatFeatureBuffer buffer)
            {
                return deleg(upTo, liveDocs, buffer);
            }
        }
    }
}