using System.Text;
using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Search;

/// <summary>
/// <para>
/// A Query that matches documents within an range of terms.
/// </para>
/// <para>
/// This query matches the documents looking for terms that fall into the supplied range according
/// to <c>BytesRef.CompareTo(BytesRef)</c>.
/// </para>
/// <para>
/// <b>NOTE</b>: <see cref="TermRangeQuery"/> performs significantly slower than <see cref="PointRangeQuery">point-based ranges</see> as it needs to visit all terms that match the range and merges their matches.
/// </para>
/// <para>
/// This query uses the <see cref="MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE"/> rewrite method.
/// </para>
/// </summary>
/// <remarks>Since: 2.9</remarks>
public class TermRangeQuery : AutomatonQuery
{
    private readonly BytesRef lowerTerm;
    private readonly BytesRef upperTerm;
    private readonly bool includeLower;
    private readonly bool includeUpper;
    /// <summary>
    /// <para>
    /// Constructs a query selecting all terms greater/equal than <c>lowerTerm</c> but less/equal
    /// than <c>upperTerm</c>.
    /// </para>
    /// <para>
    /// If an endpoint is null, it is said to be "open". Either or both endpoints may be open. Open
    /// endpoints may not be exclusive (you can't select all but the first or last term without
    /// explicitly specifying the term to exclude.)
    /// </para>
    /// </summary>
    /// <param name="field">The field that holds both lower and upper terms.</param>
    /// <param name="lowerTerm">The term text at the lower end of the range</param>
    /// <param name="upperTerm">The term text at the upper end of the range</param>
    /// <param name="includeLower">If true, the <c>lowerTerm</c> is included in the range.</param>
    /// <param name="includeUpper">If true, the <c>upperTerm</c> is included in the range.</param>
    public TermRangeQuery(string field, BytesRef lowerTerm, BytesRef upperTerm, bool includeLower, bool includeUpper) : this(field, lowerTerm, upperTerm, includeLower, includeUpper, CONSTANT_SCORE_BLENDED_REWRITE)
    {
    }

    /// <summary>
    /// <para>
    /// Constructs a query selecting all terms greater/equal than <c>lowerTerm</c> but less/equal
    /// than <c>upperTerm</c>.
    /// </para>
    /// <para>
    /// If an endpoint is null, it is said to be "open". Either or both endpoints may be open. Open
    /// endpoints may not be exclusive (you can't select all but the first or last term without
    /// explicitly specifying the term to exclude.)
    /// </para>
    /// </summary>
    /// <param name="field">The field that holds both lower and upper terms.</param>
    /// <param name="lowerTerm">The term text at the lower end of the range</param>
    /// <param name="upperTerm">The term text at the upper end of the range</param>
    /// <param name="includeLower">If true, the <c>lowerTerm</c> is included in the range.</param>
    /// <param name="includeUpper">If true, the <c>upperTerm</c> is included in the range.</param>
    /// <param name="rewriteMethod">the rewrite method to use when building the final query</param>
    public TermRangeQuery(string field, BytesRef lowerTerm, BytesRef upperTerm, bool includeLower, bool includeUpper, MultiTermQuery.RewriteMethod rewriteMethod) : base(new Term(field, lowerTerm), ToAutomaton(lowerTerm, upperTerm, includeLower, includeUpper), true, rewriteMethod)
    {
        this.lowerTerm = lowerTerm;
        this.upperTerm = upperTerm;
        this.includeLower = includeLower;
        this.includeUpper = includeUpper;
    }

    public static Automaton ToAutomaton(BytesRef lowerTerm, BytesRef upperTerm, bool includeLower, bool includeUpper)
    {
        if (lowerTerm == null)
        {
            // makeBinaryInterval is more picky than we are:
            includeLower = true;
        }

        if (upperTerm == null)
        {
            // makeBinaryInterval is more picky than we are:
            includeUpper = true;
        }

        return Automata.MakeBinaryInterval(lowerTerm, includeLower, upperTerm, includeUpper);
    }

    /// <summary>
    /// Factory that creates a new TermRangeQuery using Strings for term text.
    /// </summary>
    public static TermRangeQuery NewStringRange(string field, string lowerTerm, string upperTerm, bool includeLower, bool includeUpper)
    {
        return NewStringRange(field, lowerTerm, upperTerm, includeLower, includeUpper, CONSTANT_SCORE_BLENDED_REWRITE);
    }

    /// <summary>
    /// Factory that creates a new TermRangeQuery using Strings for term text.
    /// </summary>
    public static TermRangeQuery NewStringRange(string field, string lowerTerm, string upperTerm, bool includeLower, bool includeUpper, MultiTermQuery.RewriteMethod rewriteMethod)
    {
        BytesRef lower = lowerTerm == null ? null : new BytesRef(lowerTerm);
        BytesRef upper = upperTerm == null ? null : new BytesRef(upperTerm);
        return new TermRangeQuery(field, lower, upper, includeLower, includeUpper, rewriteMethod);
    }

    /// <summary>
    /// Returns the lower value of this range query
    /// </summary>
    public virtual BytesRef GetLowerTerm()
    {
        return lowerTerm;
    }

    /// <summary>
    /// Returns the upper value of this range query
    /// </summary>
    public virtual BytesRef GetUpperTerm()
    {
        return upperTerm;
    }

    /// <summary>
    /// Returns <c>true</c> if the lower endpoint is inclusive
    /// </summary>
    public virtual bool IncludesLower()
    {
        return includeLower;
    }

    /// <summary>
    /// Returns <c>true</c> if the upper endpoint is inclusive
    /// </summary>
    public virtual bool IncludesUpper()
    {
        return includeUpper;
    }

    /// <summary>
    /// Prints a user-readable version of this query.
    /// </summary>
    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        if (!GetField().Equals(field))
        {
            buffer.Append(GetField());
            buffer.Append(":");
        }

        buffer.Append(includeLower ? '[' : '{');
        // TODO: all these toStrings for queries should just output the bytes, it might not be UTF-8!
        buffer.Append(lowerTerm != null ? ("*".Equals(Term.ToString(lowerTerm)) ? "\\*" : Term.ToString(lowerTerm)) : "*");
        buffer.Append(" TO ");
        buffer.Append(upperTerm != null ? ("*".Equals(Term.ToString(upperTerm)) ? "\\*" : Term.ToString(upperTerm)) : "*");
        buffer.Append(includeUpper ? ']' : '}');
        return buffer.ToString();
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = base.GetHashCode();
        result = prime * result + (includeLower ? 1231 : 1237);
        result = prime * result + (includeUpper ? 1231 : 1237);
        result = prime * result + ((lowerTerm == null) ? 0 : lowerTerm.GetHashCode());
        result = prime * result + ((upperTerm == null) ? 0 : upperTerm.GetHashCode());
        return result;
    }

    public override bool Equals(Query obj)
    {
        if (this == obj)
            return true;
        if (!base.Equals(obj))
            return false;
        if (!SameClassAs(obj))
            return false;
        TermRangeQuery other = (TermRangeQuery)obj;
        if (includeLower != other.includeLower)
            return false;
        if (includeUpper != other.includeUpper)
            return false;
        if (lowerTerm == null)
        {
            if (other.lowerTerm != null)
                return false;
        }
        else if (!lowerTerm.Equals(other.lowerTerm))
            return false;
        if (upperTerm == null)
        {
            if (other.upperTerm != null)
                return false;
        }
        else if (!upperTerm.Equals(other.upperTerm))
            return false;
        return true;
    }
}
