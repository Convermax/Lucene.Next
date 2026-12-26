using System.Collections.Concurrent;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Util;

namespace Lucene.Search.Join;

/// <summary>
/// Utility for query time joining.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class JoinUtil
{
    // No instances allowed
    private JoinUtil()
    {
    }

    /// <summary>
    /// <para>
    /// Method for query time joining.
    /// </para>
    /// <para>
    /// Execute the returned query with a <see cref="IndexSearcher"/> to retrieve all documents that have
    /// the same terms in the to field that match with documents matching the specified fromQuery and
    /// have the same terms in the from field.
    /// </para>
    /// <para>
    /// In the case a single document relates to more than one document the <c>multipleValuesPerDocument</c> option should be set to true. When the <c>multipleValuesPerDocument</c> is set to <c>true</c> only the score from the first
    /// encountered join value originating from the 'from' side is mapped into the 'to' side. Even in
    /// the case when a second join value related to a specific document yields a higher score.
    /// Obviously this doesn't apply in the case that <see cref="ScoreMode.None"/> is used, since no scores
    /// are computed at all.
    /// </para>
    /// <para>
    /// Memory considerations: During joining all unique join values are kept in memory. On top of
    /// that when the scoreMode isn't set to <see cref="ScoreMode.None"/> a float value per unique join value
    /// is kept in memory for computing scores. When scoreMode is set to <see cref="ScoreMode.Avg"/> also an
    /// additional integer value is kept in memory per unique join value.
    /// </para>
    /// </summary>
    /// <param name="fromField">The from field to join from</param>
    /// <param name="multipleValuesPerDocument">Whether the from field has multiple terms per document</param>
    /// <param name="toField">The to field to join to</param>
    /// <param name="fromQuery">The query to match documents on the from side</param>
    /// <param name="fromSearcher">The searcher that executed the specified fromQuery</param>
    /// <param name="scoreMode">Instructs how scores from the fromQuery are mapped to the returned query</param>
    /// <returns>a <see cref="Query"/> instance that can be used to join documents based on the terms in the
    ///     from and to field</returns>
    /// <exception cref="IOException">If I/O related errors occur</exception>
    public static Query CreateJoinQuery(string fromField, bool multipleValuesPerDocument, string toField, Query fromQuery, IndexSearcher fromSearcher, ScoreMode scoreMode)
    {
        IGenericTermsCollector.Manager collectorManager = new IGenericTermsCollector.Manager(fromField, multipleValuesPerDocument, scoreMode);

        return CreateJoinQuery(multipleValuesPerDocument, toField, fromQuery, fromField, fromSearcher, scoreMode, collectorManager);
    }

    /// <summary>
    /// Method for query time joining for numeric fields. It supports multi- and single- values longs,
    /// ints, floats and longs. All considerations from <see cref="JoinUtil.CreateJoinQuery(string, bool, string, Query, IndexSearcher, ScoreMode)"/> are applicable here too, though memory
    /// consumption might be higher.
    /// </summary>
    /// <param name="fromField">The from field to join from</param>
    /// <param name="multipleValuesPerDocument">Whether the from field has multiple terms per document when
    ///     true fromField might be <see cref="DocValuesType.SortedNumeric"/>, otherwise fromField should be
    ///     <see cref="DocValuesType.Numeric"/></param>
    /// <param name="toField">The to field to join to, should be <see cref="IntPoint"/>, <see cref="LongPoint"/>, <see cref="FloatPoint"/> or <see cref="DoublePoint"/>.</param>
    /// <param name="numericType">either <see cref="int"/>, <see cref="long"/>, <see cref="float"/> or <see cref="double"/> it should correspond to toField types</param>
    /// <param name="fromQuery">The query to match documents on the from side</param>
    /// <param name="fromSearcher">The searcher that executed the specified fromQuery</param>
    /// <param name="scoreMode">Instructs how scores from the fromQuery are mapped to the returned query</param>
    /// <returns>a <see cref="Query"/> instance that can be used to join documents based on the terms in the
    ///     from and to field</returns>
    /// <exception cref="IOException">If I/O related errors occur</exception>
    public static Query CreateJoinQuery(string fromField, bool multipleValuesPerDocument, string toField, Type numericType, Query fromQuery, IndexSearcher fromSearcher, ScoreMode scoreMode)
    {
        // Maps a join value to its aggregated score cell; see ScoreCell for why double precision.
        ConcurrentDictionary<long, ScoreCell> aggregatedScores = new ConcurrentDictionary<long, ScoreCell>();
        ConcurrentDictionary<long, int> occurrences = new ConcurrentDictionary<long, int>();
        bool needsScore = scoreMode != ScoreMode.None;
        LongFloatProcedure scoreAggregator = scoreMode switch
        {
            ScoreMode.Max => (key, score) => aggregatedScores.Compute(key, (_, cell) =>
            {
                if (cell == null)
                {
                    return new ScoreCell(score);
                }
                else
                {
                    cell.value = Math.Max(cell.value, score);
                    return cell;
                }
            }),
            ScoreMode.Min => (key, score) => aggregatedScores.Compute(key, (_, cell) =>
            {
                if (cell == null)
                {
                    return new ScoreCell(score);
                }
                else
                {
                    cell.value = Math.Min(cell.value, score);
                    return cell;
                }
            }),
            ScoreMode.Total => (key, score) => aggregatedScores.Compute(key, (_, cell) =>
            {
                if (cell == null)
                {
                    return new ScoreCell(score);
                }
                else
                {
                    cell.value += score;
                    return cell;
                }
            }),
            ScoreMode.Avg => (key, score) => aggregatedScores.Compute(key, (k, cell) =>
            {
                if (cell == null)
                {
                    cell = new ScoreCell(score);
                }
                else
                {
                    cell.value += score;
                }

                occurrences.Merge(k, 1, (a, b) => a + b);
                return cell;
            }),
            ScoreMode.None => (_, _) =>
            {
                throw new NotSupportedException();
            }
            ,
            _ => throw new ArgumentException(string.Format(Locale.Root, "Score mode {0} isn't supported.", scoreMode))
        };

        LongFloatFunction joinScorer;
        if (scoreMode == ScoreMode.Avg)
        {
            joinScorer = joinValue =>
            {
                double aggregatedScore = aggregatedScores.GetValueOrDefault(joinValue).value;
                int occurrence = occurrences[joinValue];
                return (float)(aggregatedScore / occurrence);
            };
        }
        else
        {
            joinScorer = joinValue => (float)aggregatedScores.GetValueOrDefault(joinValue).value;
        }

        ICollectorManager<NumericValuesCollector, LongHashSet> collectorManager = new AnonymousCollectorManager(fromField, multipleValuesPerDocument, needsScore, scoreAggregator);
        LongHashSet joinValues = fromSearcher.Search(fromQuery, collectorManager);
        LongArrayList joinValuesList = new LongArrayList(joinValues.Count);
        joinValuesList.AddAll(joinValues);
        Arrays.Sort(joinValuesList.buffer, 0, joinValuesList.Count);
        IEnumerator<LongCursor> iterator = joinValuesList.GetEnumerator();
        int bytesPerDim;
        BytesRef encoded = new BytesRef();
        PointInSetIncludingScoreQuery.Stream stream;
        if (typeof(int).Equals(numericType))
        {
            bytesPerDim = sizeof(int);
            stream = new AnonymousStream(iterator, encoded, needsScore, joinScorer);
        }
        else if (typeof(long).Equals(numericType))
        {
            bytesPerDim = sizeof(long);
            stream = new AnonymousStream1(iterator, encoded, needsScore, joinScorer);
        }
        else if (typeof(float).Equals(numericType))
        {
            bytesPerDim = sizeof(float);
            stream = new AnonymousStream2(iterator, encoded, needsScore, joinScorer);
        }
        else if (typeof(double).Equals(numericType))
        {
            bytesPerDim = sizeof(double);
            stream = new AnonymousStream3(iterator, encoded, needsScore, joinScorer);
        }
        else
        {
            throw new ArgumentException("unsupported numeric type, only Integer, Long, Float and Double are supported");
        }

        encoded.Bytes = new byte[bytesPerDim];
        encoded.Length = bytesPerDim;

        if (needsScore)
        {
            return new AnonymousPointInSetIncludingScoreQuery(numericType, scoreMode, fromQuery, multipleValuesPerDocument, toField, bytesPerDim, stream);
        }
        else
        {
            return new AnonymousPointInSetQuery(numericType, toField, bytesPerDim, stream);
        }
    }

    private sealed class AnonymousCollectorManager(string fromField, bool multipleValuesPerDocument, bool needsScore, LongFloatProcedure scoreAggregator) : ICollectorManager<NumericValuesCollector, LongHashSet>
    {
        public NumericValuesCollector NewCollector()
        {
            return JoinUtil.NewCollector(fromField, multipleValuesPerDocument, needsScore, scoreAggregator);
        }

        public LongHashSet Reduce(ICollection<NumericValuesCollector> collectors)
        {
            LongHashSet allValues = new LongHashSet();
            foreach (NumericValuesCollector collector in collectors)
            {
                allValues.AddAll(collector.joinValues);
            }

            return allValues;
        }
    }

    private sealed class AnonymousStream(IEnumerator<LongCursor> iterator, BytesRef encoded, bool needsScore, LongFloatFunction joinScorer) : PointInSetIncludingScoreQuery.Stream
    {
        public override BytesRef Next()
        {
            if (iterator.MoveNext())
            {
                LongCursor value = iterator.Current;
                IntPoint.EncodeDimension((int)value.value, encoded.Bytes, 0);
                if (needsScore)
                {
                    score = joinScorer(value.value);
                }

                return encoded;
            }
            else
            {
                return null;
            }
        }
    }

    private sealed class AnonymousStream1(IEnumerator<LongCursor> iterator, BytesRef encoded, bool needsScore, LongFloatFunction joinScorer) : PointInSetIncludingScoreQuery.Stream
    {
        public override BytesRef Next()
        {
            if (iterator.MoveNext())
            {
                LongCursor value = iterator.Current;
                LongPoint.EncodeDimension(value.value, encoded.Bytes, 0);
                if (needsScore)
                {
                    score = joinScorer(value.value);
                }

                return encoded;
            }
            else
            {
                return null;
            }
        }
    }

    private sealed class AnonymousStream2(IEnumerator<LongCursor> iterator, BytesRef encoded, bool needsScore, LongFloatFunction joinScorer) : PointInSetIncludingScoreQuery.Stream
    {
        public override BytesRef Next()
        {
            if (iterator.MoveNext())
            {
                LongCursor value = iterator.Current;
                FloatPoint.EncodeDimension(FloatUtils.IntBitsToFloat((int)value.value), encoded.Bytes, 0);
                if (needsScore)
                {
                    score = joinScorer(value.value);
                }

                return encoded;
            }
            else
            {
                return null;
            }
        }
    }

    private sealed class AnonymousStream3(IEnumerator<LongCursor> iterator, BytesRef encoded, bool needsScore, LongFloatFunction joinScorer) : PointInSetIncludingScoreQuery.Stream
    {
        public override BytesRef Next()
        {
            if (iterator.MoveNext())
            {
                LongCursor value = iterator.Current;
                DoublePoint.EncodeDimension(BitConverter.Int64BitsToDouble(value.value), encoded.Bytes, 0);
                if (needsScore)
                {
                    score = joinScorer(value.value);
                }

                return encoded;
            }
            else
            {
                return null;
            }
        }
    }

    private sealed class AnonymousPointInSetIncludingScoreQuery(Type numericType, ScoreMode scoreMode, Query fromQuery, bool multipleValuesPerDocument, string toField, int bytesPerDim, PointInSetIncludingScoreQuery.Stream stream) : PointInSetIncludingScoreQuery(scoreMode, fromQuery, multipleValuesPerDocument, toField, bytesPerDim, stream)
    {
        protected override string ToString(byte[] value)
        {
            return toString(value, numericType);
        }
    }

    private sealed class AnonymousPointInSetQuery(Type numericType, string toField, int bytesPerDim, PointInSetIncludingScoreQuery.Stream stream) : PointInSetQuery(toField, 1, bytesPerDim, stream)
    {
        protected override string ToString(byte[] value)
        {
            return PointInSetIncludingScoreQuery.toString(value, numericType);
        }
    }

    internal abstract class NumericValuesLeafCollector : ILeafCollector
    {
        internal Scorable scorer;

        public virtual void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        public abstract void Collect(int doc);
    }

    internal class NumericValuesCollector : ICollector
    {
        private readonly string fromField;
        private readonly bool multipleValuesPerDocument;
        private readonly bool needsScore;
        private readonly LongFloatProcedure scoreAggregator;
        internal readonly LongHashSet joinValues = new LongHashSet();

        internal NumericValuesCollector(string fromField, bool multipleValuesPerDocument, bool needsScore, LongFloatProcedure scoreAggregator)
        {
            this.fromField = fromField;
            this.multipleValuesPerDocument = multipleValuesPerDocument;
            this.needsScore = needsScore;
            this.scoreAggregator = scoreAggregator;
        }

        public virtual Lucene.Search.ScoreMode ScoreMode => needsScore ? Lucene.Search.ScoreMode.Complete : Lucene.Search.ScoreMode.CompleteNoScores;

        public virtual ILeafCollector GetLeafCollector(LeafReaderContext ctx)
        {
            if (multipleValuesPerDocument)
            {
                return new AnonymousNumericValuesLeafCollector(this, ctx);
            }
            else
            {
                return new AnonymousNumericValuesLeafCollector1(this, ctx);
            }
        }

        private sealed class AnonymousNumericValuesLeafCollector(NumericValuesCollector pclass, LeafReaderContext ctx) : NumericValuesLeafCollector
        {
            internal SortedNumericDocValues sortedNumericDocValues = DocValues.GetSortedNumeric(ctx.Reader, pclass.fromField);

            public override void Collect(int doc)
            {
                if (sortedNumericDocValues.AdvanceExact(doc))
                {
                    for (int i = 0, count = sortedNumericDocValues.DocValueCount; i < count; i++)
                    {
                        long value = sortedNumericDocValues.NextValue();
                        pclass.joinValues.Add(value);
                        if (pclass.needsScore)
                        {
                            pclass.scoreAggregator(value, scorer.Score());
                        }
                    }
                }
            }
        }

        private sealed class AnonymousNumericValuesLeafCollector1(NumericValuesCollector pclass, LeafReaderContext ctx) : NumericValuesLeafCollector
        {
            internal NumericDocValues numericDocValues = DocValues.GetNumeric(ctx.Reader, pclass.fromField);
            internal int lastDocID = -1;

            private bool DocsInOrder(int docID)
            {
                if (docID < lastDocID)
                {
                    throw new InvalidOperationException("docs out of order: lastDocID=" + lastDocID + " vs docID=" + docID);
                }

                lastDocID = docID;
                return true;
            }

            public override void Collect(int doc)
            {
                if (Asserts.Enabled && !DocsInOrder(doc))
                    throw new InvalidOperationException("DocsInOrder(doc)");
                long value = 0;
                if (numericDocValues.AdvanceExact(doc))
                {
                    value = numericDocValues.LongValue;
                }

                pclass.joinValues.Add(value);
                if (pclass.needsScore)
                {
                    pclass.scoreAggregator(value, scorer.Score());
                }
            }
        }
    }

    private static NumericValuesCollector NewCollector(string fromField, bool multipleValuesPerDocument, bool needsScore, LongFloatProcedure scoreAggregator)
    {
        return new NumericValuesCollector(fromField, multipleValuesPerDocument, needsScore, scoreAggregator);
    }

    private static Query CreateJoinQuery(bool multipleValuesPerDocument, string toField, Query fromQuery, string fromField, IndexSearcher fromSearcher, ScoreMode scoreMode, ICollectorManager<IGenericTermsCollector, IGenericTermsCollector.TermsAndScores> collectorManager)
    {
        IGenericTermsCollector.TermsAndScores termsAndScores = fromSearcher.Search(fromQuery, collectorManager);
        switch (scoreMode)
        {
            case ScoreMode.None:
                return new TermsQuery(toField, termsAndScores.Terms, fromField, fromQuery, fromSearcher.TopReaderContext.Id);
            case ScoreMode.Total:
            case ScoreMode.Max:
            case ScoreMode.Min:
            case ScoreMode.Avg:
                return new TermsIncludingScoreQuery(scoreMode, toField, multipleValuesPerDocument, termsAndScores.Terms, termsAndScores.Scores, fromField, fromQuery, fromSearcher.TopReaderContext.Id);
            default:
                throw new ArgumentException(string.Format(Locale.Root, "Score mode {0} isn't supported.", scoreMode));
        }
    }

    /// <summary>
    /// Delegates to <see cref="CreateJoinQuery(string, Query, Query, IndexSearcher, ScoreMode, OrdinalMap, int, int)"/>, but disables the min and max filtering.
    /// </summary>
    /// <param name="joinField">The <see cref="SortedDocValues"/> field containing the join values</param>
    /// <param name="fromQuery">The query containing the actual user query. Also the fromQuery can only match
    ///     "from" documents.</param>
    /// <param name="toQuery">The query identifying all documents on the "to" side.</param>
    /// <param name="searcher">The index searcher used to execute the from query</param>
    /// <param name="scoreMode">Instructs how scores from the fromQuery are mapped to the returned query</param>
    /// <param name="ordinalMap">The ordinal map constructed over the joinField. In case of a single segment
    ///     index, no ordinal map needs to be provided.</param>
    /// <returns>a <see cref="Query"/> instance that can be used to join documents based on the join field</returns>
    /// <exception cref="IOException">If I/O related errors occur</exception>
    public static Query CreateJoinQuery(string joinField, Query fromQuery, Query toQuery, IndexSearcher searcher, ScoreMode scoreMode, OrdinalMap ordinalMap)
    {
        return CreateJoinQuery(joinField, fromQuery, toQuery, searcher, scoreMode, ordinalMap, 0, int.MaxValue);
    }

    /// <summary>
    /// <para>
    /// A query time join using global ordinals over a dedicated join field.
    /// </para>
    /// <para>
    /// This join has certain restrictions and requirements: 1) A document can only refer to one
    /// other document. (but can be referred by one or more documents) 2) Documents on each side of the
    /// join must be distinguishable. Typically this can be done by adding an extra field that
    /// identifies the "from" and "to" side and then the fromQuery and toQuery must take this into
    /// account. 3) There must be a single sorted doc values join field used by both the "from" and
    /// "to" documents. This join field should store the join values as UTF-8 strings. 4) An ordinal
    /// map must be provided that is created on top of the join field.
    /// </para>
    /// <para>
    /// Note: min and max filtering and the avg score mode will require this join to keep track of
    /// the number of times a document matches per join value. This will increase the per join cost in
    /// terms of execution time and memory.
    /// </para>
    /// </summary>
    /// <param name="joinField">The <see cref="SortedDocValues"/> field containing the join values</param>
    /// <param name="fromQuery">The query containing the actual user query. Also the fromQuery can only match
    ///     "from" documents.</param>
    /// <param name="toQuery">The query identifying all documents on the "to" side.</param>
    /// <param name="searcher">The index searcher used to execute the from query</param>
    /// <param name="scoreMode">Instructs how scores from the fromQuery are mapped to the returned query</param>
    /// <param name="ordinalMap">The ordinal map constructed over the joinField. In case of a single segment
    ///     index, no ordinal map needs to be provided.</param>
    /// <param name="min">Optionally the minimum number of "from" documents that are required to match for a
    ///     "to" document to be a match. The min is inclusive. Setting min to 0 and max to <c>Integer.MAX_VALUE</c> disables the min and max "from" documents filtering</param>
    /// <param name="max">Optionally the maximum number of "from" documents that are allowed to match for a
    ///     "to" document to be a match. The max is inclusive. Setting min to 0 and max to <c>Integer.MAX_VALUE</c> disables the min and max "from" documents filtering</param>
    /// <returns>a <see cref="Query"/> instance that can be used to join documents based on the join field</returns>
    /// <exception cref="IOException">If I/O related errors occur</exception>
    public static Query CreateJoinQuery(string joinField, Query fromQuery, Query toQuery, IndexSearcher searcher, ScoreMode scoreMode, OrdinalMap ordinalMap, int min, int max)
    {
        int numSegments = searcher.IndexReader.Leaves.Count;
        long valueCount;
        if (numSegments == 0)
        {
            return new MatchNoDocsQuery("JoinUtil.createJoinQuery with no segments");
        }
        else if (numSegments == 1)
        {
            // No need to use the ordinal map, because there is just one segment.
            ordinalMap = null;
            LeafReader leafReader = searcher.IndexReader.Leaves[0].Reader;
            SortedDocValues joinSortedDocValues = leafReader.GetSortedDocValues(joinField);
            if (joinSortedDocValues != null)
            {
                valueCount = joinSortedDocValues.ValueCount;
            }
            else
            {
                return new MatchNoDocsQuery("JoinUtil.createJoinQuery: no join values");
            }
        }
        else
        {
            if (ordinalMap == null)
            {
                throw new ArgumentException("OrdinalMap is required, because there is more than 1 segment");
            }

            valueCount = ordinalMap.ValueCount;
        }

        Query rewrittenFromQuery = searcher.Rewrite(fromQuery);
        Query rewrittenToQuery = searcher.Rewrite(toQuery);
        if (scoreMode == ScoreMode.None && min <= 1 && max == int.MaxValue)
        {
            return new GlobalOrdinalsQuery(searcher.Search(rewrittenFromQuery, new GlobalOrdinalsCollectorManager(joinField, ordinalMap, valueCount)), joinField, ordinalMap, rewrittenToQuery, rewrittenFromQuery, searcher.TopReaderContext.Id);
        }

        GlobalOrdinalsWithScoreCollectorManager globalOrdinalsWithScoreCollectorManager = new GlobalOrdinalsWithScoreCollectorManager(joinField, ordinalMap, valueCount, scoreMode, min, max);
        searcher.Search(rewrittenFromQuery, globalOrdinalsWithScoreCollectorManager);
        return new GlobalOrdinalsWithScoreQuery(globalOrdinalsWithScoreCollectorManager, scoreMode, joinField, ordinalMap, rewrittenToQuery, rewrittenFromQuery, min, max, searcher.TopReaderContext.Id);
    }

    /// <summary>
    /// A mutable double precision score accumulator, kept in double rather than float since float
    /// addition isn't associative: summing the same per-document scores in a different order may round
    /// to a different float.
    /// </summary>
    private sealed class ScoreCell
    {
        internal double value;

        internal ScoreCell(double value)
        {
            this.value = value;
        }
    }

    /// <summary>
    /// Similar to <c>java.util.function.LongFunction</c> for primitive argument and result.
    /// </summary>
    private delegate float LongFloatFunction(long value);

    /// <summary>
    /// Similar to <see cref="Action"/> for primitive arguments.
    /// </summary>
    internal delegate void LongFloatProcedure(long key, float value);
}
