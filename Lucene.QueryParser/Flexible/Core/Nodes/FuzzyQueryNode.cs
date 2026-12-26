using Lucene.QueryParsers.Flexible.Core.Parser;
using Lucene.QueryParsers.Flexible.Core.Util;

namespace Lucene.QueryParsers.Flexible.Core.Nodes;

/// <summary>
/// A <see cref="FuzzyQueryNode"/> represents a element that contains field/text/similarity tuple
/// </summary>
public class FuzzyQueryNode : FieldQueryNode
{
    private float similarity;
    private int prefixLength;
    /// <summary>
    /// </summary>
    /// <param name="field">- Field name</param>
    /// <param name="term">- Value</param>
    /// <param name="minSimilarity">- similarity value</param>
    /// <param name="begin">- position in the query string</param>
    /// <param name="end">- position in the query string</param>
    public FuzzyQueryNode(string field, string term, float minSimilarity, int begin, int end) : base(field, term, begin, end)
    {
        this.similarity = minSimilarity;
        IsLeaf = true;
    }

    public FuzzyQueryNode(string field, UnescapedCharSequence term, float minSimilarity, int begin, int end) : base(field, term, begin, end)
    {
        this.similarity = minSimilarity;
        IsLeaf = true;
    }

    public virtual int PrefixLength
    {
        get => this.prefixLength;
        set => this.prefixLength = value;
    }

    public override string ToQueryString(IEscapeQuerySyntax escaper)
    {
        if (IsDefaultField(this.field))
        {
            return GetTermEscaped(escaper) + "~" + JavaText.Format(this.similarity);
        }
        else
        {
            return this.field + ":" + GetTermEscaped(escaper) + "~" + JavaText.Format(this.similarity);
        }
    }

    public override string ToString()
    {
        return "<fuzzy field='" + this.field + "' similarity='" + JavaText.Format(this.similarity) + "' term='" + this.text + "'/>";
    }

    public override FuzzyQueryNode CloneTree()
    {
        FuzzyQueryNode clone = (FuzzyQueryNode)(base.CloneTree());
        clone.similarity = this.similarity;
        return clone;
    }

    /// <summary>
    /// </summary>
    /// <returns>the similarity</returns>
    public virtual float Similarity
    {
        get => this.similarity;
        set => this.similarity = value;
    }
}
