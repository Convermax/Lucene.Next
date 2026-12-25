using Lucene.QueryParsers.Flexible.Core.Parser;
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
    /// <param name = "field">- Field name</param>
    /// <param name = "term">- Value</param>
    /// <param name = "minSimilarity">- similarity value</param>
    /// <param name = "begin">- position in the query string</param>
    /// <param name = "end">- position in the query string</param>
    public FuzzyQueryNode(ICharSequence field, ICharSequence term, float minSimilarity, int begin, int end) : base(field, term, begin, end)
    {
        this.similarity = minSimilarity;
        SetLeaf(true);
    }

    public virtual void SetPrefixLength(int prefixLength)
    {
        this.prefixLength = prefixLength;
    }

    public virtual int GetPrefixLength()
    {
        return this.prefixLength;
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escaper)
    {
        if (IsDefaultField(this.field))
        {
            return GetTermEscaped(escaper) + "~" + this.similarity;
        }
        else
        {
            return this.field + ":" + GetTermEscaped(escaper) + "~" + this.similarity;
        }
    }

    public override string ToString()
    {
        return "<fuzzy field='" + this.field + "' similarity='" + JavaText.Format(this.similarity) + "' term='" + this.text + "'/>";
    }

    public virtual void SetSimilarity(float similarity)
    {
        this.similarity = similarity;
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
    public virtual float GetSimilarity()
    {
        return this.similarity;
    }
}
