using Org.Apache.Lucene.Geo;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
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
internal sealed class LatLonDocValuesBoxQuery : Query
{
    private readonly string field;
    private readonly int minLatitude, maxLatitude, minLongitude, maxLongitude;
    private readonly bool crossesDateline;
    internal LatLonDocValuesBoxQuery(string field, double minLatitude, double maxLatitude, double minLongitude, double maxLongitude)
    {
        GeoUtils.CheckLatitude(minLatitude);
        GeoUtils.CheckLatitude(maxLatitude);
        GeoUtils.CheckLongitude(minLongitude);
        GeoUtils.CheckLongitude(maxLongitude);
        if (field == null)
        {
            throw new ArgumentException("field must not be null");
        }

        this.field = field;
        // make sure to compute this before rounding
        this.crossesDateline = minLongitude > maxLongitude;
        this.minLatitude = GeoEncodingUtils.EncodeLatitudeCeil(minLatitude);
        this.maxLatitude = GeoEncodingUtils.EncodeLatitude(maxLatitude);
        this.minLongitude = GeoEncodingUtils.EncodeLongitudeCeil(minLongitude);
        this.maxLongitude = GeoEncodingUtils.EncodeLongitude(maxLongitude);
    }

    public override string ToString(string field)
    {
        StringBuilder sb = new StringBuilder();
        if (!this.field.Equals(field))
        {
            sb.Append(this.field);
            sb.Append(':');
        }

        sb.Append("box(minLat=").Append(GeoEncodingUtils.DecodeLatitude(minLatitude));
        sb.Append(", maxLat=").Append(GeoEncodingUtils.DecodeLatitude(maxLatitude));
        sb.Append(", minLon=").Append(GeoEncodingUtils.DecodeLongitude(minLongitude));
        sb.Append(", maxLon=").Append(GeoEncodingUtils.DecodeLongitude(maxLongitude));
        return sb.Append(")").ToString();
    }

    public override bool Equals(object obj)
    {
        if (SameClassAs(obj) == false)
        {
            return false;
        }

        LatLonDocValuesBoxQuery other = (LatLonDocValuesBoxQuery)(obj);
        return field.Equals(other.field) && crossesDateline == other.crossesDateline && minLatitude == other.minLatitude && maxLatitude == other.maxLatitude && minLongitude == other.minLongitude && maxLongitude == other.maxLongitude;
    }

    public override int GetHashCode()
    {
        int h = ClassHash();
        h = 31 * h + field.GetHashCode();
        h = 31 * h + Boolean.GetHashCode(crossesDateline);
        h = 31 * h + Integer.GetHashCode(minLatitude);
        h = 31 * h + Integer.GetHashCode(maxLatitude);
        h = 31 * h + Integer.GetHashCode(minLongitude);
        h = 31 * h + Integer.GetHashCode(maxLongitude);
        return h;
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(field))
        {
            visitor.VisitLeaf(this);
        }
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return new AnonymousConstantScoreWeight(this, boost, this, boost, scoreMode);
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public override bool Matches()
        {
            for (int i = 0, count = values.DocValueCount(); i < count; ++i)
            {
                long value = values.NextValue();
                int lat = (int)((value >>> 32));
                if (lat < this.pclass.minLatitude || lat > this.pclass.maxLatitude)
                {
                    // not within latitude range
                    continue;
                }

                int lon = (int)((value & 0xFFFFFFFF));
                if (this.pclass.crossesDateline)
                {
                    if (lon > this.pclass.maxLongitude && lon < this.pclass.minLongitude)
                    {
                        // not within longitude range
                        continue;
                    }
                }
                else
                {
                    if (lon < this.pclass.minLongitude || lon > this.pclass.maxLongitude)
                    {
                        // not within longitude range
                        continue;
                    }
                }

                return true;
            }

            return false;
        }

        public override float MatchCost()
        {
            // 5 comparisons
            return 5;
        }

        private readonly Org.Apache.Lucene.Search.DocIdSetIterator values;
        private readonly AnonymousConstantScoreWeight pclass;
        private readonly SortedNumericDocValues values;
        public AnonymousTwoPhaseIterator(Org.Apache.Lucene.Search.DocIdSetIterator values, AnonymousConstantScoreWeight pclass, SortedNumericDocValues values) : base(values)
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
            SortedNumericDocValues values = context.Reader().GetSortedNumericDocValues(this.pclass.field);
            if (values == null)
            {
                return null;
            }

            TwoPhaseIterator iterator = new AnonymousTwoPhaseIterator(values, this, values);
            var scorer = new ConstantScoreScorer(boost, scoreMode, iterator);
            return new DefaultScorerSupplier(scorer);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return DocValues.IsCacheable(ctx, this.pclass.field);
        }

        private readonly Org.Apache.Lucene.Search.Query query;
        private readonly float boost;
        private readonly LatLonDocValuesBoxQuery pclass;
        private readonly float boost;
        private readonly ScoreMode scoreMode;
        public AnonymousConstantScoreWeight(Org.Apache.Lucene.Search.Query query, float boost, LatLonDocValuesBoxQuery pclass, float boost, ScoreMode scoreMode) : base(query, boost)
        {
            this.boost = boost;
            this.pclass = pclass;
            this.boost = boost;
            this.scoreMode = scoreMode;
        }
    }
}