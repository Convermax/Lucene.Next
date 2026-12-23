using Lucene.Geo;
using Lucene.Search;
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

namespace Lucene.Document;
internal sealed class LatLonPointSortField : SortField
{
    internal readonly double latitude;
    internal readonly double longitude;
    internal LatLonPointSortField(string field, double latitude, double longitude) : base(field, SortField.Type.CUSTOM, false, double.PositiveInfinity)
    {
        if (field == null)
        {
            throw new ArgumentException("field must not be null");
        }

        GeoUtils.CheckLatitude(latitude);
        GeoUtils.CheckLongitude(longitude);
        this.latitude = latitude;
        this.longitude = longitude;
    }

    public override FieldComparator GetComparator(int numHits, Pruning pruning)
    {
        return new LatLonPointDistanceComparator(GetField(), latitude, longitude, numHits);
    }

    public override object GetMissingValue()
    {
        return base.GetMissingValue();
    }

    public new double GetMissingValueD()
    {
        return (double)(base.GetMissingValue());
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = base.GetHashCode();
        long temp;
        temp = DoubleUtils.DoubleToInt64Bits(latitude);
        result = prime * result + (int)((temp ^ (temp >>> 32)));
        temp = DoubleUtils.DoubleToInt64Bits(longitude);
        result = prime * result + (int)((temp ^ (temp >>> 32)));
        return result;
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (!base.Equals(obj))
            return false;
        if (((object)this).GetType() != obj.GetType())
            return false;
        LatLonPointSortField other = (LatLonPointSortField)(obj);
        if (DoubleUtils.DoubleToInt64Bits(latitude) != DoubleUtils.DoubleToInt64Bits(other.latitude))
            return false;
        if (DoubleUtils.DoubleToInt64Bits(longitude) != DoubleUtils.DoubleToInt64Bits(other.longitude))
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
        builder.Append(" latitude=");
        builder.Append(JavaText.Format(latitude));
        builder.Append(" longitude=");
        builder.Append(JavaText.Format(longitude));
        if (double.PositiveInfinity != (double)GetMissingValue())
        {
            builder.Append(" missingValue=").Append(JavaText.Format(GetMissingValueD()));
        }

        builder.Append('>');
        return builder.ToString();
    }
}