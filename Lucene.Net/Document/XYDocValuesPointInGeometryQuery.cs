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
public class XYDocValuesPointInGeometryQuery : Query
{
    private readonly string field;
    private readonly XYGeometry[] geometries;
    internal XYDocValuesPointInGeometryQuery(string field, params XYGeometry[] geometries)
    {
        if (field == null)
        {
            throw new ArgumentException("field must not be null");
        }

        if (geometries == null)
        {
            throw new ArgumentException("geometries must not be null");
        }

        if (geometries.Length == 0)
        {
            throw new ArgumentException("geometries must not be empty");
        }

        for (int i = 0; i < geometries.Length; i++)
        {
            if (geometries[i] == null)
            {
                throw new ArgumentException("geometries[" + i + "] must not be null");
            }
        }

        this.field = field;
        this.geometries = geometries.Clone();
    }

    public override string ToString(string field)
    {
        StringBuilder sb = new StringBuilder();
        if (!this.field.Equals(field))
        {
            sb.Append(this.field);
            sb.Append(':');
        }

        sb.Append("geometries(").Append(Arrays.ToString(geometries));
        return sb.Append(")").ToString();
    }

    public override bool Equals(object obj)
    {
        if (SameClassAs(obj) == false)
        {
            return false;
        }

        XYDocValuesPointInGeometryQuery other = (XYDocValuesPointInGeometryQuery)(obj);
        return field.Equals(other.field) && DummyArrays.Equals(geometries, other.geometries);
    }

    public override int GetHashCode()
    {
        int h = ClassHash();
        h = 31 * h + field.GetHashCode();
        h = 31 * h + DummyArrays.GetHashCode(geometries);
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
                double x = XYEncodingUtils.Decode((int)((value >>> 32)));
                double y = XYEncodingUtils.Decode((int)((value & 0xFFFFFFFF)));
                if (component2D.Contains(x, y))
                {
                    return true;
                }
            }

            return false;
        }

        public override float MatchCost()
        {
            // TODO: what should it be?
            return 1000F;
        }

        private readonly Org.Apache.Lucene.Search.DocIdSetIterator values;
        private readonly SortedNumericDocValues values;
        public AnonymousTwoPhaseIterator(Org.Apache.Lucene.Search.DocIdSetIterator values, SortedNumericDocValues values) : base(values)
        {
            this.values = values;
            this.values = values;
        }
    }

    private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
    {
        internal readonly Component2D component2D = XYGeometry.Create(this.pclass.geometries);
        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            SortedNumericDocValues values = context.Reader().GetSortedNumericDocValues(this.pclass.field);
            if (values == null)
            {
                return null;
            }

            TwoPhaseIterator iterator = new AnonymousTwoPhaseIterator(values, values);
            var scorer = new ConstantScoreScorer(boost, scoreMode, iterator);
            return new DefaultScorerSupplier(scorer);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return DocValues.IsCacheable(ctx, this.pclass.field);
        }

        private readonly Org.Apache.Lucene.Search.Query query;
        private readonly float boost;
        private readonly XYDocValuesPointInGeometryQuery pclass;
        private readonly float boost;
        private readonly ScoreMode scoreMode;
        public AnonymousConstantScoreWeight(Org.Apache.Lucene.Search.Query query, float boost, XYDocValuesPointInGeometryQuery pclass, float boost, ScoreMode scoreMode) : base(query, boost)
        {
            this.boost = boost;
            this.pclass = pclass;
            this.boost = boost;
            this.scoreMode = scoreMode;
        }
    }
}