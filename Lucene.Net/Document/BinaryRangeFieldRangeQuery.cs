using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util;
using static Org.Apache.Lucene.Util.ArrayUtil;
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

namespace Org.Apache.Lucene.Document;
internal abstract class BinaryRangeFieldRangeQuery : Query
{
    private readonly string field;
    private byte[] queryPackedValue;
    private readonly int numBytesPerDimension;
    private readonly Org.Apache.Lucene.Util.ArrayUtil.ByteArrayComparator comparator;
    private readonly int numDims;
    private readonly RangeFieldQuery.QueryType queryType;
    internal BinaryRangeFieldRangeQuery(string field, byte[] queryPackedValue, int numBytesPerDimension, int numDims, RangeFieldQuery.QueryType queryType)
    {
        this.field = field;
        this.queryPackedValue = queryPackedValue;
        this.numBytesPerDimension = numBytesPerDimension;
        this.comparator = ArrayUtil.GetUnsignedComparator(numBytesPerDimension);
        this.numDims = numDims;
        if (!(queryType == RangeFieldQuery.QueryType.INTERSECTS))
        {
            throw new NotSupportedException("INTERSECTS is the only query type supported for this field type right now");
        }

        this.queryType = queryType;
    }

    public override bool Equals(object obj)
    {
        if (SameClassAs(obj) == false)
        {
            return false;
        }

        BinaryRangeFieldRangeQuery that = (BinaryRangeFieldRangeQuery)(obj);
        return Objects.Equals(field, that.field) && DummyArrays.Equals(queryPackedValue, that.queryPackedValue);
    }

    public override int GetHashCode()
    {
        int h = ClassHash();
        h = 31 * h + field.GetHashCode();
        h = 31 * h + DummyArrays.GetHashCode(queryPackedValue);
        return h;
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(field))
        {
            visitor.VisitLeaf(this);
        }
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        return base.Rewrite(indexSearcher);
    }

    private BinaryRangeDocValues GetValues(LeafReader reader, string field)
    {
        if (reader.GetFieldInfos().FieldInfo(field) == null)
        {
            // Returning null when the field doesn't exist in the segment allows us to return a null
            // Scorer, which is
            // just a bit more efficient:
            return null;
        }

        return new BinaryRangeDocValues(DocValues.GetBinary(reader, field), numDims, numBytesPerDimension);
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return new AnonymousConstantScoreWeight(this, boost, this, scoreMode);
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public override bool Matches()
        {
            return this.pclass.queryType.Matches(this.pclass.queryPackedValue, values.GetPackedValue(), this.pclass.numDims, this.pclass.numBytesPerDimension, this.pclass.comparator);
        }

        public override float MatchCost()
        {
            return this.pclass.queryPackedValue.length;
        }

        private readonly Org.Apache.Lucene.Search.DocIdSetIterator values;
        private readonly AnonymousConstantScoreWeight pclass;
        private readonly BinaryRangeDocValues values;
        public AnonymousTwoPhaseIterator(Org.Apache.Lucene.Search.DocIdSetIterator values, AnonymousConstantScoreWeight pclass, BinaryRangeDocValues values) : base(values)
        {
            this.values = values;
            this.pclass = pclass;
            this.values = values;
        }
    }

    private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
    {
        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            BinaryRangeDocValues values = this.pclass.GetValues(context.Reader(), this.pclass.field);
            if (values == null)
            {
                return null;
            }

            TwoPhaseIterator iterator;
            iterator = new AnonymousTwoPhaseIterator(values, this, values);
            var scorer = new ConstantScoreScorer(Score(), scoreMode, iterator);
            return new DefaultScorerSupplier(scorer);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return DocValues.IsCacheable(ctx, this.pclass.field);
        }

        private readonly Org.Apache.Lucene.Search.Query query;
        private readonly float boost;
        private readonly BinaryRangeFieldRangeQuery pclass;
        private readonly ScoreMode scoreMode;
        public AnonymousConstantScoreWeight(Org.Apache.Lucene.Search.Query query, float boost, BinaryRangeFieldRangeQuery pclass, ScoreMode scoreMode) : base(query, boost)
        {
            this.boost = boost;
            this.pclass = pclass;
            this.scoreMode = scoreMode;
        }
    }
}