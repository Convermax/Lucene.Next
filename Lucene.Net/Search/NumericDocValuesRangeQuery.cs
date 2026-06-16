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
public abstract class NumericDocValuesRangeQuery : Query
{
    protected readonly string field;
    protected readonly long lowerValue;
    protected readonly long upperValue;
    protected NumericDocValuesRangeQuery(string field, long lowerValue, long upperValue)
    {
        this.field = Objects.RequireNonNull(field);
        this.lowerValue = lowerValue;
        this.upperValue = upperValue;
    }

    /// <summary>
    /// </summary>
    /// <returns>the field this Query applies to</returns>
    public string GetField()
    {
        return field;
    }

    /// <summary>
    /// </summary>
    /// <returns>the lower bound value</returns>
    public long LowerValue()
    {
        return lowerValue;
    }

    /// <summary>
    /// </summary>
    /// <returns>the upper bound value</returns>
    public long UpperValue()
    {
        return upperValue;
    }
}