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
internal class DoubleRangeSlowRangeQuery : BinaryRangeFieldRangeQuery
{
    private readonly string field;
    private readonly double[] min;
    private readonly double[] max;
    internal DoubleRangeSlowRangeQuery(string field, double[] min, double[] max, RangeFieldQuery.QueryType queryType) : base(field, EncodeRanges(min, max), DoubleRange.BYTES, min.Length, queryType)
    {
        this.field = field;
        this.min = min;
        this.max = max;
    }

    public override bool Equals(object obj)
    {
        if (SameClassAs(obj) == false)
        {
            return false;
        }

        DoubleRangeSlowRangeQuery that = (DoubleRangeSlowRangeQuery)(obj);
        return Objects.Equals(field, that.field) && DummyArrays.Equals(min, that.min) && DummyArrays.Equals(max, that.max);
    }

    public override int GetHashCode()
    {
        int h = ClassHash();
        h = 31 * h + field.GetHashCode();
        h = 31 * h + DummyArrays.GetHashCode(min);
        h = 31 * h + DummyArrays.GetHashCode(max);
        return h;
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(field))
        {
            visitor.VisitLeaf(this);
        }
    }

    public override string ToString(string field)
    {
        StringBuilder b = new StringBuilder();
        if (this.field.Equals(field) == false)
        {
            b.Append(this.field).Append(":");
        }

        return b.Append("[").Append(Arrays.ToString(min)).Append(" TO ").Append(Arrays.ToString(max)).Append("]").ToString();
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        return base.Rewrite(indexSearcher);
    }

    private static byte[] EncodeRanges(double[] min, double[] max)
    {
        byte[] result = new byte[2 * DoubleRange.BYTES * min.Length];
        DoubleRange.VerifyAndEncode(min, max, result);
        return result;
    }
}