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

namespace Lucene.Search;
public record TotalHits(long value, TotalHits.Relation relation):ValidatedRecord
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
    /// Sole constructor.
    /// </summary>
    protected override void Validate()
    {
        if (value < 0)
        {
            throw new ArgumentException("value must be >= 0, got " + value);
        }

        Objects.RequireNonNull(relation);
    }

    public override string ToString()
    {
        return value + (relation == Relation.EQUAL_TO ? "" : "+") + " hits";
    }
}