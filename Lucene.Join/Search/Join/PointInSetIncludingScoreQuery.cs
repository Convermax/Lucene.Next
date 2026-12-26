using System.Text;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Util;
using IntersectVisitor = Lucene.Index.PointValues.IntersectVisitor;
using Relation = Lucene.Index.PointValues.Relation;
using TermIterator = Lucene.Index.PrefixCodedTerms.TermIterator;

namespace Lucene.Search.Join;

// A TermsIncludingScoreQuery variant for point values:
internal abstract class PointInSetIncludingScoreQuery : Query, IAccountable
{
    protected static readonly long BaseRamBytes = RamUsageEstimator.ShallowSizeOfInstance(typeof(PointInSetIncludingScoreQuery));

    internal static readonly Func<byte[], Type, string> toString = (value, numericType) =>
    {
        if (typeof(int).Equals(numericType))
        {
            return JavaText.Format(IntPoint.DecodeDimension(value, 0));
        }
        else if (typeof(long).Equals(numericType))
        {
            return JavaText.Format(LongPoint.DecodeDimension(value, 0));
        }
        else if (typeof(float).Equals(numericType))
        {
            return JavaText.Format(FloatPoint.DecodeDimension(value, 0));
        }
        else if (typeof(double).Equals(numericType))
        {
            return JavaText.Format(DoublePoint.DecodeDimension(value, 0));
        }
        else
        {
            return "unsupported";
        }
    };

    internal readonly ScoreMode scoreMode;
    internal readonly Query originalQuery;
    internal readonly bool multipleValuesPerDocument;
    internal readonly PrefixCodedTerms sortedPackedPoints;
    internal readonly int sortedPackedPointsHashCode;
    internal readonly string field;
    internal readonly int bytesPerDim;

    internal readonly FloatArrayList aggregatedJoinScores;

    private readonly long ramBytesUsed; // cache

    internal abstract class Stream : PointInSetQuery.Stream
    {
        internal float score;
    }

    internal PointInSetIncludingScoreQuery(ScoreMode scoreMode, Query originalQuery, bool multipleValuesPerDocument, string field, int bytesPerDim, Stream packedPoints)
    {
        this.scoreMode = scoreMode;
        this.originalQuery = originalQuery;
        this.multipleValuesPerDocument = multipleValuesPerDocument;
        this.field = field;
        if (bytesPerDim < 1 || bytesPerDim > PointValues.MaxNumBytes)
        {
            throw new ArgumentException("bytesPerDim must be > 0 and <= " + PointValues.MaxNumBytes + "; got " + bytesPerDim);
        }

        this.bytesPerDim = bytesPerDim;

        aggregatedJoinScores = new FloatArrayList();
        PrefixCodedTerms.Builder builder = new PrefixCodedTerms.Builder();
        BytesRefBuilder previous = null;
        BytesRef current;
        while ((current = packedPoints.Next()) != null)
        {
            if (current.Length != bytesPerDim)
            {
                throw new ArgumentException("packed point length should be " + (bytesPerDim) + " but got " + current.Length + "; field=\"" + field + "\"bytesPerDim=" + bytesPerDim);
            }

            if (previous == null)
            {
                previous = new BytesRefBuilder();
            }
            else
            {
                int cmp = previous.Get().CompareTo(current);
                if (cmp == 0)
                {
                    throw new ArgumentException("unexpected duplicated value: " + current);
                }
                else if (cmp >= 0)
                {
                    throw new ArgumentException("values are out of order: saw " + previous + " before " + current);
                }
            }

            builder.Add(field, current);
            aggregatedJoinScores.Add(packedPoints.score);
            previous.CopyBytes(current);
        }

        sortedPackedPoints = builder.Finish();
        sortedPackedPointsHashCode = sortedPackedPoints.GetHashCode();

        this.ramBytesUsed = BaseRamBytes + RamUsageEstimator.SizeOfObject(this.field) + RamUsageEstimator.SizeOfObject(this.originalQuery, RamUsageEstimator.QueryDefaultRamBytesUsed) + RamUsageEstimator.SizeOfObject(this.sortedPackedPoints);
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(field))
        {
            visitor.VisitLeaf(this);
        }
    }

    public sealed override Weight CreateWeight(IndexSearcher searcher, Lucene.Search.ScoreMode scoreMode, float boost)
    {
        return new AnonymousWeight(this);
    }

    private sealed class AnonymousWeight(PointInSetIncludingScoreQuery pclass) : Weight(pclass)
    {
        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            Scorer scorer = GetScorer(context);
            if (scorer != null)
            {
                int target = scorer.GetIterator().Advance(doc);
                if (doc == target)
                {
                    return Explanation.Match(scorer.Score(), "A match");
                }
            }

            return Explanation.NoMatch("Not a match");
        }

        public override ScorerSupplier GetScorerSupplier(LeafReaderContext context)
        {
            LeafReader reader = context.Reader;
            FieldInfo fieldInfo = reader.FieldInfos.GetFieldInfo(pclass.field);
            if (fieldInfo == null)
            {
                return null;
            }

            if (fieldInfo.PointDimensionCount != 1)
            {
                throw new ArgumentException("field=\"" + pclass.field + "\" was indexed with numDims=" + fieldInfo.PointDimensionCount + " but this query has numDims=1");
            }

            if (fieldInfo.PointNumBytes != pclass.bytesPerDim)
            {
                throw new ArgumentException("field=\"" + pclass.field + "\" was indexed with bytesPerDim=" + fieldInfo.PointNumBytes + " but this query has bytesPerDim=" + pclass.bytesPerDim);
            }

            PointValues values = reader.GetPointValues(pclass.field);
            if (values == null)
            {
                return null;
            }

            FixedBitSet result = new FixedBitSet(reader.MaxDoc);
            float[] scores = new float[reader.MaxDoc];
            values.Intersect(new MergePointVisitor(pclass, pclass.sortedPackedPoints, result, scores));
            var scorer = new AnonymousScorer(result, scores);
            return new DefaultScorerSupplier(scorer);
        }

        private sealed class AnonymousScorer(FixedBitSet result, float[] scores) : Scorer
        {
            internal DocIdSetIterator disi = new BitSetIterator(result, 10L);

            public override float Score()
            {
                return scores[DocID];
            }

            public override float GetMaxScore(int upTo)
            {
                return float.PositiveInfinity;
            }

            public override int DocID => disi.DocID;

            public override DocIdSetIterator GetIterator()
            {
                return disi;
            }
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }
    }

    private class MergePointVisitor : IntersectVisitor
    {
        private readonly PointInSetIncludingScoreQuery pclass;
        private readonly FixedBitSet result;
        private readonly float[] scores;

        private readonly TermIterator iterator;
        private readonly IEnumerator<FloatCursor> scoreIterator;
        private BytesRef nextQueryPoint;
        internal float nextScore;
        private readonly BytesRef scratch = new BytesRef();

        internal MergePointVisitor(PointInSetIncludingScoreQuery pclass, PrefixCodedTerms sortedPackedPoints, FixedBitSet result, float[] scores)
        {
            this.pclass = pclass;
            this.result = result;
            this.scores = scores;
            scratch.Length = pclass.bytesPerDim;
            this.iterator = sortedPackedPoints.GetIterator();
            this.scoreIterator = pclass.aggregatedJoinScores.GetEnumerator();
            nextQueryPoint = iterator.Next();
            if (scoreIterator.MoveNext())
            {
                nextScore = scoreIterator.Current.value;
            }
        }

        public override void Visit(int docID)
        {
            throw new InvalidOperationException("shouldn't get here, since CELL_INSIDE_QUERY isn't emitted");
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            scratch.Bytes = packedValue;
            while (nextQueryPoint != null)
            {
                int cmp = nextQueryPoint.CompareTo(scratch);
                if (cmp == 0)
                {
                    // Query point equals index point, so collect and return
                    if (pclass.multipleValuesPerDocument)
                    {
                        if (result.GetAndSet(docID) == false)
                        {
                            scores[docID] = nextScore;
                        }
                    }
                    else
                    {
                        result.Set(docID);
                        scores[docID] = nextScore;
                    }

                    break;
                }
                else if (cmp < 0)
                {
                    // Query point is before index point, so we move to next query point
                    nextQueryPoint = iterator.Next();
                    if (scoreIterator.MoveNext())
                    {
                        nextScore = scoreIterator.Current.value;
                    }
                }
                else
                {
                    // Query point is after index point, so we don't collect and we return:
                    break;
                }
            }
        }

        public override Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            while (nextQueryPoint != null)
            {
                scratch.Bytes = minPackedValue;
                int cmpMin = nextQueryPoint.CompareTo(scratch);
                if (cmpMin < 0)
                {
                    // query point is before the start of this cell
                    nextQueryPoint = iterator.Next();
                    if (scoreIterator.MoveNext())
                    {
                        nextScore = scoreIterator.Current.value;
                    }

                    continue;
                }

                scratch.Bytes = maxPackedValue;
                int cmpMax = nextQueryPoint.CompareTo(scratch);
                if (cmpMax > 0)
                {
                    // query point is after the end of this cell
                    return Relation.CellOutsideQuery;
                }

                return Relation.CellCrossesQuery;
            }

            // We exhausted all points in the query:
            return Relation.CellOutsideQuery;
        }
    }

    public sealed override int GetHashCode()
    {
        int hash = ClassHash;
        hash = 31 * hash + scoreMode.GetHashCode();
        hash = 31 * hash + field.GetHashCode();
        hash = 31 * hash + originalQuery.GetHashCode();
        hash = 31 * hash + sortedPackedPointsHashCode;
        hash = 31 * hash + bytesPerDim;
        return hash;
    }

    public sealed override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((PointInSetIncludingScoreQuery)other);
    }

    private bool EqualsTo(PointInSetIncludingScoreQuery other)
    {
        return other.scoreMode.Equals(scoreMode) && other.field.Equals(field) && other.originalQuery.Equals(originalQuery) && other.bytesPerDim == bytesPerDim && other.sortedPackedPointsHashCode == sortedPackedPointsHashCode && other.sortedPackedPoints.Equals(sortedPackedPoints);
    }

    public sealed override string ToString(string field)
    {
        StringBuilder sb = new StringBuilder();
        if (this.field.Equals(field) == false)
        {
            sb.Append(this.field);
            sb.Append(':');
        }

        sb.Append("{");

        TermIterator iterator = sortedPackedPoints.GetIterator();
        byte[] pointBytes = new byte[bytesPerDim];
        bool first = true;
        for (BytesRef point = iterator.Next(); point != null; point = iterator.Next())
        {
            if (first == false)
            {
                sb.Append(" ");
            }

            first = false;
            Array.Copy(point.Bytes, point.Offset, pointBytes, 0, pointBytes.Length);
            sb.Append(ToString(pointBytes));
        }

        sb.Append("}");
        return sb.ToString();
    }

    protected abstract string ToString(byte[] value);

    public long RamBytesUsed => ramBytesUsed;
}
