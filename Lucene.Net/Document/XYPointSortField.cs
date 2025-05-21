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
internal sealed class XYPointSortField : SortField
{
    internal readonly float x;
    internal readonly float y;
    internal XYPointSortField(string field, float x, float y) : base(field, Type.CUSTOM)
    {
        if (field == null)
        {
            throw new ArgumentException("field must not be null");
        }

        this.x = x;
        this.y = y;
        SetMissingValue(Double.POSITIVE_INFINITY);
    }

    public override FieldComparator<object> GetComparator(int numHits, Pruning pruning)
    {
        return new XYPointDistanceComparator(GetField(), x, y, numHits);
    }

    public override double GetMissingValue()
    {
        return (double)(base.GetMissingValue());
    }

    public override void SetMissingValue(object missingValue)
    {
        if (Double.ValueOf(Double.POSITIVE_INFINITY).Equals(missingValue) == false)
        {
            throw new ArgumentException("Missing value can only be Double.POSITIVE_INFINITY (missing values last), but got " + missingValue);
        }

        this.missingValue = missingValue;
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = base.GetHashCode();
        long temp;
        temp = Float.FloatToIntBits(x);
        result = prime * result + (int)((temp ^ (temp >>> 32)));
        temp = Float.FloatToIntBits(y);
        result = prime * result + (int)((temp ^ (temp >>> 32)));
        return result;
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (!base.Equals(obj))
            return false;
        if (GetType() != obj.GetType())
            return false;
        XYPointSortField other = (XYPointSortField)(obj);
        if (x != other.x || y != other.y)
            return false;
        return true;
    }

    public override string ToString()
    {
        StringBuilder builder = new StringBuilder();
        builder.Append("<distance:");
        builder.Append('"');
        builder.Append(GetField());
        builder.Append('"');
        builder.Append(" x=");
        builder.Append(x);
        builder.Append(" y=");
        builder.Append(y);
        if (Double.POSITIVE_INFINITY != GetMissingValue())
        {
            builder.Append(" missingValue=").Append(GetMissingValue());
        }

        builder.Append('>');
        return builder.ToString();
    }
}