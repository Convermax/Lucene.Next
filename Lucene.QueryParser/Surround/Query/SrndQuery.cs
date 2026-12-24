using System.Text;
using Lucene.Search;

namespace Lucene.QueryParsers.Surround.Query;

/// <summary>
/// Lowest level base class for surround queries
/// </summary>
public abstract class SrndQuery : ICloneable
{
    public SrndQuery()
    {
    }

    private float weight = (float)1.0;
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
        return JavaText.Format(GetWeight());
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
    /// This method is used by <see cref="GetHashCode()"/> and <see cref="Equals(object)"/>, see LUCENE-2945.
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
            return (SrndQuery)base.MemberwiseClone();
        }
        catch (CloneNotSupportedException cns)
        {
            throw new Exception(nameof(CloneNotSupportedException), cns);
        }
    }

    /// <summary>
    /// For subclasses of <see cref="SrndQuery"/> within the package <c>Lucene.QueryParsers.Surround.Query</c> it is not necessary to override this method,
    /// </summary>
    /// <seealso cref="ToString()"/>
    public override int GetHashCode()
    {
        return GetType().GetHashCode() ^ ToString().GetHashCode();
    }

    /// <summary>
    /// For subclasses of <see cref="SrndQuery"/> within the package <c>Lucene.QueryParsers.Surround.Query</c> it is not necessary to override this method,
    /// </summary>
    /// <seealso cref="ToString()"/>
    public override bool Equals(object obj)
    {
        if (obj == null)
            return false;
        if (!GetType().Equals(obj.GetType()))
            return false;
        return ToString().Equals(obj.ToString());
    }

    object ICloneable.Clone()
    {
        return Clone();
    }
}
