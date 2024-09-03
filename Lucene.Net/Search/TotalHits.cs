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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search;
public sealed class TotalHits
{
    /// <summary>
    /// How the {@link TotalHits#value} should be interpreted.
    /// </summary>
    public enum Relation
    {
        /// <summary>
        /// The total hit count is equal to {@link TotalHits#value}.
        /// </summary>
        EQUAL_TO,
        /// <summary>
        /// The total hit count is greater than or equal to {@link TotalHits#value}.
        /// </summary>
        GREATER_THAN_OR_EQUAL_TO
    }

    /// <summary>
    /// The value of the total hit count. Must be interpreted in the context of {@link #relation}.
    /// </summary>
    public readonly long value;
    /// <summary>
    /// Whether {@link #value} is the exact hit count, in which case {@link #relation} is equal to
    /// {@link Relation#EQUAL_TO}, or a lower bound of the total hit count, in which case {@link
    /// #relation} is equal to {@link Relation#GREATER_THAN_OR_EQUAL_TO}.
    /// </summary>
    public readonly Org.Apache.Lucene.Index.PointValues.Relation relation;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public TotalHits(long value, Org.Apache.Lucene.Index.PointValues.Relation relation)
    {
        if (value < 0)
        {
            throw new ArgumentException("value must be >= 0, got " + value);
        }

        this.value = value;
        this.relation = Objects.RequireNonNull(relation);
    }

    public override bool Equals(object o)
    {
        if (this == o)
        {
            return true;
        }

        if (o == null || GetType() != o.GetType())
        {
            return false;
        }

        TotalHits totalHits = (TotalHits)(o);
        return value == totalHits.value && relation == totalHits.relation;
    }

    public override int GetHashCode()
    {
        return Objects.Hash(value, relation);
    }

    public override string ToString()
    {
        return value + (relation == Relation.EQUAL_TO ? "" : "+") + " hits";
    }
}