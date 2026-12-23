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
using System.Globalization;

namespace Lucene.Queryparser.Surround.Query;
public abstract class SrndQuery : ICloneable
{
    public SrndQuery()
    {
    }

    private float weight = (float)(1.0);
    private bool weighted = false;
    public virtual void SetWeight(float w)
    {
        weight = w;
        /* as parsed from the query text */
        weighted = true;
    }

    public virtual bool IsWeighted()
    {
        return weighted;
    }

    public virtual float GetWeight()
    {
        return weight;
    }

    public virtual string GetWeightString()
    {
        return Convert.ToString(GetWeight(), CultureInfo.InvariantCulture);
    }

    public virtual string GetWeightOperator()
    {
        return "^";
    }

    protected virtual void WeightToString(StringBuilder r)
    {
        /* append the weight part of a query */
        if (IsWeighted())
        {
            r.Append(GetWeightOperator());
            r.Append(GetWeightString());
        }
    }

    public virtual Lucene.Search.Query MakeLuceneQueryField(string fieldName, BasicQueryFactory qf)
    {
        Lucene.Search.Query q = MakeLuceneQueryFieldNoBoost(fieldName, qf);
        if (IsWeighted())
        {
            q = new BoostQuery(q, GetWeight()); /* weight may be at any level in a SrndQuery */
        }

        return q;
    }

    public abstract Lucene.Search.Query MakeLuceneQueryFieldNoBoost(string fieldName, BasicQueryFactory qf);
    /// <summary>
    /// This method is used by {@link #hashCode()} and {@link #equals(Object)}, see LUCENE-2945.
    /// </summary>
    public abstract override string ToString();
    public virtual bool IsFieldsSubQueryAcceptable()
    {
        return true;
    }

    public virtual SrndQuery Clone()
    {
        try
        {
            return (SrndQuery)(base.MemberwiseClone());
        }
        catch (CloneNotSupportedException cns)
        {
            throw new Exception(nameof(CloneNotSupportedException), cns);
        }
    }

    /// <summary>
    /// For subclasses of {@link SrndQuery} within the package {@link
    /// org.apache.lucene.queryparser.surround.query} it is not necessary to override this method,
    /// </summary>
    /// <remarks>@see#toString()</remarks>
    public override int GetHashCode()
    {
        return GetType().GetHashCode() ^ ToString().GetHashCode();
    }

    /// <summary>
    /// For subclasses of {@link SrndQuery} within the package {@link
    /// org.apache.lucene.queryparser.surround.query} it is not necessary to override this method,
    /// </summary>
    /// <remarks>@see#toString()</remarks>
    public override bool Equals(object obj)
    {
        if (obj == null)
            return false;
        if (!GetType().Equals(obj.GetType()))
            return false;
        return ToString().Equals(obj.ToString());
    }

    object System.ICloneable.Clone()
    {
        return Clone();
    }
}