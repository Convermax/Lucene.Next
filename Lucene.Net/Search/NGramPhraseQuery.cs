using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Search;
public class NGramPhraseQuery : Query
{
    private readonly int n;
    private readonly PhraseQuery phraseQuery;
    /// <summary>
    /// Constructor that takes gram size.
    /// </summary>
    /// <param name = "n">n-gram size</param>
    public NGramPhraseQuery(int n, PhraseQuery query) : base()
    {
        this.n = n;
        this.phraseQuery = Objects.RequireNonNull(query);
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        Term[] terms = phraseQuery.GetTerms();
        int[] positions = phraseQuery.GetPositions();
        bool isOptimizable = phraseQuery.GetSlop() == 0 && n >= 2 && terms.Length >= 3; // short ones can't be optimized
        if (isOptimizable)
        {
            for (int i = 1; i < positions.Length; ++i)
            {
                if (positions[i] != positions[i - 1] + 1)
                {
                    isOptimizable = false;
                    break;
                }
            }
        }

        if (isOptimizable == false)
        {
            return phraseQuery.Rewrite(indexSearcher);
        }

        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        for (int i = 0; i < terms.Length; ++i)
        {
            if (i % n == 0 || i == terms.Length - 1)
            {
                builder.Add(terms[i], i);
            }
        }

        return builder.Build();
    }

    public override void Visit(QueryVisitor visitor)
    {
        phraseQuery.Visit(visitor.GetSubVisitor(BooleanClause.Occur.MUST, this));
    }

    public override bool Equals(object other)
    {
        return SameClassAs(other) && EqualsTo(GetType().Cast(other));
    }

    private bool EqualsTo(NGramPhraseQuery other)
    {
        return n == other.n && phraseQuery.Equals(other.phraseQuery);
    }

    public override int GetHashCode()
    {
        int h = ClassHash();
        h = 31 * h + phraseQuery.GetHashCode();
        h = 31 * h + n;
        return h;
    }

    /// <summary>
    /// Return the n in n-gram
    /// </summary>
    public virtual int GetN()
    {
        return n;
    }

    /// <summary>
    /// Return the list of terms.
    /// </summary>
    public virtual Term[] GetTerms()
    {
        return phraseQuery.GetTerms();
    }

    /// <summary>
    /// Return the list of relative positions that each term should appear at.
    /// </summary>
    public virtual int[] GetPositions()
    {
        return phraseQuery.GetPositions();
    }

    public override string ToString(string field)
    {
        return phraseQuery.ToString(field);
    }
}