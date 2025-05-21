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
public sealed class Sort
{
    /// <summary>
    /// Represents sorting by computed relevance. Using this sort criteria returns the same results as
    /// calling {@link IndexSearcher#search(Query,int) IndexSearcher#search()}without a sort criteria,
    /// only with slightly more overhead.
    /// </summary>
    public static readonly Sort RELEVANCE = new Sort();
    /// <summary>
    /// Represents sorting by index order.
    /// </summary>
    public static readonly Sort INDEXORDER = new Sort(SortField.FIELD_DOC);
    // internal representation of the sort criteria
    private readonly SortField[] fields;
    /// <summary>
    /// Sorts by computed relevance. This is the same sort criteria as calling {@link
    /// IndexSearcher#search(Query,int) IndexSearcher#search()}without a sort criteria, only with
    /// slightly more overhead.
    /// </summary>
    public Sort() : this(SortField.FIELD_SCORE)
    {
    }

    /// <summary>
    /// Sets the sort to the given criteria in succession: the first SortField is checked first, but if
    /// it produces a tie, then the second SortField is used to break the tie, etc. Finally, if there
    /// is still a tie after all SortFields are checked, the internal Lucene docid is used to break it.
    /// </summary>
    public Sort(params SortField[] fields)
    {
        if (fields.Length == 0)
        {
            throw new ArgumentException("There must be at least 1 sort field");
        }

        this.fields = fields;
    }

    /// <summary>
    /// Representation of the sort criteria.
    /// </summary>
    /// <returns>Array of SortField objects used in this sort criteria</returns>
    public SortField[] GetSort()
    {
        return fields;
    }

    /// <summary>
    /// Rewrites the SortFields in this Sort, returning a new Sort if any of the fields changes during
    /// their rewriting.
    /// </summary>
    /// <param name = "searcher">IndexSearcher to use in the rewriting</param>
    /// <returns>{@code this} if the Sort/Fields have not changed, or a new Sort if there is a change</returns>
    /// <exception cref = "IOException">Can be thrown by the rewriting</exception>
    /// <remarks>@lucene.experimental</remarks>
    public Sort Rewrite(IndexSearcher searcher)
    {
        bool changed = false;
        SortField[] rewrittenSortFields = new SortField[fields.Length];
        for (int i = 0; i < fields.Length; i++)
        {
            rewrittenSortFields[i] = fields[i].Rewrite(searcher);
            if (fields[i] != rewrittenSortFields[i])
            {
                changed = true;
            }
        }

        return changed ? new Sort(rewrittenSortFields) : this;
    }

    public override string ToString()
    {
        StringBuilder buffer = new StringBuilder();
        for (int i = 0; i < fields.Length; i++)
        {
            buffer.Append(fields[i].ToString());
            if ((i + 1) < fields.Length)
                buffer.Append(',');
        }

        return buffer.ToString();
    }

    /// <summary>
    /// Returns true if <code>o</code> is equal to this.
    /// </summary>
    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (!(o is Sort))
            return false;
        Sort other = (Sort)(o);
        return DummyArrays.Equals(this.fields, other.fields);
    }

    /// <summary>
    /// Returns a hash code value for this object.
    /// </summary>
    public override int GetHashCode()
    {
        return 0x45aaf665 + DummyArrays.GetHashCode(fields);
    }

    /// <summary>
    /// Returns true if the relevance score is needed to sort documents.
    /// </summary>
    public bool NeedsScores()
    {
        foreach (SortField sortField in fields)
        {
            if (sortField.NeedsScores())
            {
                return true;
            }
        }

        return false;
    }
}