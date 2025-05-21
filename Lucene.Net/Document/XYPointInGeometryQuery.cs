using Org.Apache.Lucene.Geo;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Index.PointValues;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util;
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
internal sealed class XYPointInGeometryQuery : Query
{
    internal readonly string field;
    internal readonly XYGeometry[] xyGeometries;
    internal XYPointInGeometryQuery(string field, params XYGeometry[] xyGeometries)
    {
        if (field == null)
        {
            throw new ArgumentException("field must not be null");
        }

        if (xyGeometries == null)
        {
            throw new ArgumentException("geometries must not be null");
        }

        if (xyGeometries.Length == 0)
        {
            throw new ArgumentException("geometries must not be empty");
        }

        this.field = field;
        this.xyGeometries = xyGeometries.Clone();
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(field))
        {
            visitor.VisitLeaf(this);
        }
    }

    private Org.Apache.Lucene.Index.PointValues.IntersectVisitor GetIntersectVisitor(DocIdSetBuilder result, Component2D tree)
    {
        return new AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor(result, tree);
    }

    private sealed class AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor : Org.Apache.Lucene.Index.PointValues.IntersectVisitor
    {
        internal DocIdSetBuilder.BulkAdder adder;
        public void Grow(int count)
        {
            adder = result.Grow(count);
        }

        public void Visit(int docID)
        {
            adder.Add(docID);
        }

        public void Visit(DocIdSetIterator iterator)
        {
            adder.Add(iterator);
        }

        public void Visit(int docID, byte[] packedValue)
        {
            double x = XYEncodingUtils.Decode(packedValue, 0);
            double y = XYEncodingUtils.Decode(packedValue, sizeof(int));
            if (tree.Contains(x, y))
            {
                Visit(docID);
            }
        }

        public void Visit(DocIdSetIterator iterator, byte[] packedValue)
        {
            double x = XYEncodingUtils.Decode(packedValue, 0);
            double y = XYEncodingUtils.Decode(packedValue, sizeof(int));
            if (tree.Contains(x, y))
            {
                adder.Add(iterator);
            }
        }

        public Org.Apache.Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            double cellMinX = XYEncodingUtils.Decode(minPackedValue, 0);
            double cellMinY = XYEncodingUtils.Decode(minPackedValue, sizeof(int));
            double cellMaxX = XYEncodingUtils.Decode(maxPackedValue, 0);
            double cellMaxY = XYEncodingUtils.Decode(maxPackedValue, sizeof(int));
            return tree.Relate(cellMinX, cellMaxX, cellMinY, cellMaxY);
        }

        private readonly DocIdSetBuilder result;
        private readonly Component2D tree;
        public AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor(DocIdSetBuilder result, Component2D tree)
        {
            this.result = result;
            this.tree = tree;
        }
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        Component2D tree = XYGeometry.Create(xyGeometries);
        return new AnonymousConstantScoreWeight(this, boost, this);
    }

    private sealed class AnonymousScorerSupplier : ScorerSupplier
    {
        internal long cost = -1;
        internal DocIdSetBuilder result = new DocIdSetBuilder(reader.MaxDoc(), values, this.pclass.field);
        internal readonly Org.Apache.Lucene.Index.PointValues.IntersectVisitor visitor = GetIntersectVisitor(result, tree);
        public override Scorer Get(long leadCost)
        {
            values.Intersect(visitor);
            return new ConstantScoreScorer(Score(), scoreMode, result.Build().GetEnumerator());
        }

        public override long Cost()
        {
            if (cost == -1)
            {
                // Computing the cost may be expensive, so only do it if necessary
                cost = values.EstimateDocCount(visitor);
                if (!(cost >= 0))
                    Debug.Fail("cost>=0");
            }

            return cost;
        }

        private readonly AnonymousConstantScoreWeight pclass;
        private readonly LeafReader reader;
        private readonly PointValues values;
        public AnonymousScorerSupplier(AnonymousConstantScoreWeight pclass, LeafReader reader, PointValues values)
        {
            this.pclass = pclass;
            this.reader = reader;
            this.values = values;
        }
    }

    private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
    {
        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            LeafReader reader = context.Reader();
            PointValues values = reader.GetPointValues(this.pclass.field);
            if (values == null)
            {
                // No docs in this segment had any points fields
                return null;
            }

            FieldInfo fieldInfo = reader.GetFieldInfos().FieldInfo(this.pclass.field);
            if (fieldInfo == null)
            {
                // No docs in this segment indexed this field at all
                return null;
            }

            XYPointField.CheckCompatible(fieldInfo);
            return new AnonymousScorerSupplier(this, reader, values);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }

        private readonly Org.Apache.Lucene.Search.Query query;
        private readonly float boost;
        private readonly XYPointInGeometryQuery pclass;
        public AnonymousConstantScoreWeight(Org.Apache.Lucene.Search.Query query, float boost, XYPointInGeometryQuery pclass) : base(query, boost)
        {
            this.boost = boost;
            this.pclass = pclass;
        }
    }

    /// <summary>
    /// Returns the query field
    /// </summary>
    public string GetField()
    {
        return field;
    }

    /// <summary>
    /// Returns a copy of the internal geometries array
    /// </summary>
    public XYGeometry[] GetGeometries()
    {
        return xyGeometries.Clone();
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = ClassHash();
        result = prime * result + field.GetHashCode();
        result = prime * result + DummyArrays.GetHashCode(xyGeometries);
        return result;
    }

    public override bool Equals(object other)
    {
        return SameClassAs(other) && EqualsTo(GetType().Cast(other));
    }

    private bool EqualsTo(XYPointInGeometryQuery other)
    {
        return field.Equals(other.field) && DummyArrays.Equals(xyGeometries, other.xyGeometries);
    }

    public override string ToString(string field)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append(GetType().GetSimpleName());
        sb.Append(':');
        if (this.field.Equals(field) == false)
        {
            sb.Append(" field=");
            sb.Append(this.field);
            sb.Append(':');
        }

        sb.Append(Arrays.ToString(xyGeometries));
        return sb.ToString();
    }
}