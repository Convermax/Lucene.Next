using System.Text;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Parser;
using StringUtils = Lucene.QueryParsers.Flexible.Core.Util.StringUtils;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes;

/// <summary>
/// This class should be extended by nodes intending to represent range queries.
/// </summary>
/// <typeparam name="T">the type of the range query bounds (lower and upper)</typeparam>
public class AbstractRangeQueryNode<T> : QueryNodeImpl, IRangeQueryNode<IFieldValuePairQueryNode>
    where T : IFieldValuePairQueryNode
{
    private bool lowerInclusive, upperInclusive;
    /// <summary>
    /// Constructs an <see cref="AbstractRangeQueryNode{T}"/>, it should be invoked only by its extenders.
    /// </summary>
    protected AbstractRangeQueryNode()
    {
        IsLeaf = false;
        Allocate();
    }

    /// <returns>the field associated with this node</returns>
    /// <seealso cref="IFieldableNode"/>
    public virtual ICharSequence Field
    {
        get
        {
            ICharSequence @field = null;
            T lower = LowerBound;
            T upper = UpperBound;
            if (lower != null)
            {
                @field = lower.Field;
            }
            else if (upper != null)
            {
                @field = upper.Field;
            }

            return @field;
        }
    }

    /// <summary>
    /// Sets the field associated with this node.
    /// </summary>
    /// <param name="fieldName">the field associated with this node</param>
    public virtual void SetField(ICharSequence fieldName)
    {
        T lower = LowerBound;
        T upper = UpperBound;
        if (lower != null)
        {
            lower.SetField(fieldName);
        }

        if (upper != null)
        {
            upper.SetField(fieldName);
        }
    }

    /// <summary>
    /// </summary>
    /// <returns>the lower bound node.</returns>
    public virtual T LowerBound => (T)(GetChildren()[0]);

    /// <summary>
    /// </summary>
    /// <returns>the upper bound node.</returns>
    public virtual T UpperBound => (T)(GetChildren()[1]);

    /// <summary>
    /// Returns whether the lower bound is inclusive or exclusive.
    /// </summary>
    /// <returns><c>true</c> if the lower bound is inclusive, otherwise, <c>false</c></returns>
    public virtual bool IsLowerInclusive => lowerInclusive;

    /// <summary>
    /// Returns whether the upper bound is inclusive or exclusive.
    /// </summary>
    /// <returns><c>true</c> if the upper bound is inclusive, otherwise, <c>false</c></returns>
    public virtual bool IsUpperInclusive => upperInclusive;

    /// <summary>
    /// Sets the lower and upper bounds.
    /// </summary>
    /// <param name="lower">the lower bound, <c>null</c> if lower bound is open</param>
    /// <param name="upper">the upper bound, <c>null</c> if upper bound is open</param>
    /// <param name="lowerInclusive"><c>true</c> if the lower bound is inclusive, otherwise, <c>false</c></param>
    /// <param name="upperInclusive"><c>true</c> if the upper bound is inclusive, otherwise, <c>false</c></param>
    /// <seealso cref="LowerBound"/>
    /// <seealso cref="UpperBound"/>
    /// <seealso cref="IsLowerInclusive"/>
    /// <seealso cref="IsUpperInclusive"/>
    public virtual void SetBounds(T lower, T upper, bool lowerInclusive, bool upperInclusive)
    {
        if (lower != null && upper != null)
        {
            string lowerField = StringUtils.ToString(lower.Field);
            string upperField = StringUtils.ToString(upper.Field);
            if ((upperField != null || lowerField != null) && ((upperField != null && !upperField.Equals(lowerField)) || !lowerField.Equals(upperField)))
            {
                throw new ArgumentException("lower and upper bounds should have the same field name!");
            }

            this.lowerInclusive = lowerInclusive;
            this.upperInclusive = upperInclusive;
            List<IQueryNode> children = new List<IQueryNode>(2);
            children.Add(lower);
            children.Add(upper);
            Set(children);
        }
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
    {
        StringBuilder sb = new StringBuilder();
        T lower = LowerBound;
        T upper = UpperBound;
        sb.Append(Field).Append(":");
        if (lowerInclusive)
        {
            sb.Append('[');
        }
        else
        {
            sb.Append('{');
        }

        if (lower != null)
        {
            sb.Append(lower.GetTermEscaped(escapeSyntaxParser));
        }
        else
        {
            sb.Append("...");
        }

        sb.Append(" TO ");
        if (upper != null)
        {
            sb.Append(upper.GetTermEscaped(escapeSyntaxParser));
        }
        else
        {
            sb.Append("...");
        }

        if (upperInclusive)
        {
            sb.Append(']');
        }
        else
        {
            sb.Append('}');
        }

        return CharBuffer.Wrap(sb.ToString());
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder("<").Append(GetType().GetCanonicalName());
        sb.Append(" lowerInclusive=").Append(JavaText.Format(IsLowerInclusive));
        sb.Append(" upperInclusive=").Append(JavaText.Format(IsUpperInclusive));
        sb.Append(">\n\t");
        sb.Append(UpperBound).Append("\n\t");
        sb.Append(LowerBound).Append("\n");
        sb.Append("</").Append(GetType().GetCanonicalName()).Append(">\n");
        return sb.ToString();
    }

    /// <returns>the lower bound node.</returns>
    IFieldValuePairQueryNode IRangeQueryNode<IFieldValuePairQueryNode>.LowerBound => LowerBound;

    /// <returns>the upper bound node.</returns>
    IFieldValuePairQueryNode IRangeQueryNode<IFieldValuePairQueryNode>.UpperBound => UpperBound;
}
