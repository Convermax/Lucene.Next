using Lucene.Search;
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

namespace Lucene.Queryparser.Flexible.Standard.Config;

public class FuzzyConfig
{
    private int prefixLength = FuzzyQuery.defaultPrefixLength;
    private float minSimilarity = FuzzyQuery.defaultMaxEdits;
    public FuzzyConfig()
    {
    }

    public virtual int GetPrefixLength()
    {
        return prefixLength;
    }

    public virtual void SetPrefixLength(int prefixLength)
    {
        this.prefixLength = prefixLength;
    }

    public virtual float GetMinSimilarity()
    {
        return minSimilarity;
    }

    public virtual void SetMinSimilarity(float minSimilarity)
    {
        this.minSimilarity = minSimilarity;
    }
}
