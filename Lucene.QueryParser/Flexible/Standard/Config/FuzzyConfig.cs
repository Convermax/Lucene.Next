using Lucene.Search;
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

namespace Lucene.QueryParsers.Flexible.Standard.Config;

/// <summary>
/// Configuration parameters for <see cref="FuzzyQuery"/>s
/// </summary>
public class FuzzyConfig
{
    private int prefixLength = FuzzyQuery.DefaultPrefixLength;
    private float minSimilarity = FuzzyQuery.DefaultMaxEdits;
    public FuzzyConfig()
    {
    }

    public virtual int PrefixLength
    {
        get => prefixLength;
        set => this.prefixLength = value;
    }

    public virtual float MinSimilarity
    {
        get => minSimilarity;
        set => this.minSimilarity = value;
    }
}
