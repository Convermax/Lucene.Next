using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Search.Similarities;
public class NormalizationH3 : Normalization
{
    private readonly float mu;
    /// <summary>
    /// Calls {@link #NormalizationH3(float) NormalizationH3(800)}
    /// </summary>
    public NormalizationH3() : this(800F)
    {
    }

    /// <summary>
    /// Creates NormalizationH3 with the supplied parameter <code>&mu;</code>.
    /// </summary>
    /// <param name = "mu">smoothing parameter <code>&mu;</code></param>
    public NormalizationH3(float mu)
    {
        if (Float.IsFinite(mu) == false || mu < 0)
        {
            throw new ArgumentException("illegal mu value: " + mu + ", must be a non-negative finite value");
        }

        this.mu = mu;
    }

    public override double Tfn(BasicStats stats, double tf, double len)
    {
        return (tf + mu * ((stats.GetTotalTermFreq() + 1F) / (stats.GetNumberOfFieldTokens() + 1F))) / (len + mu) * mu;
    }

    public override Explanation Explain(BasicStats stats, double tf, double len)
    {
        return Explanation.Match((float)(Tfn(stats, tf, len)), GetType().GetSimpleName() + ", computed as (tf + mu * ((F+1) / (T+1))) / (fl + mu) * mu from:", Explanation.Match((float)(tf), "tf, number of occurrences of term in the document"), Explanation.Match(mu, "mu, smoothing parameter"), Explanation.Match((float)(stats.GetTotalTermFreq()), "F,  total number of occurrences of term across all documents"), Explanation.Match((float)(stats.GetNumberOfFieldTokens()), "T, total number of tokens of the field across all documents"), Explanation.Match((float)(len), "fl, field length of the document"));
    }

    public override string ToString()
    {
        return "3(" + mu + ")";
    }

    /// <summary>
    /// Returns the parameter <code>&mu;</code>
    /// </summary>
    /// <remarks>@see#NormalizationH3(float)</remarks>
    public virtual float GetMu()
    {
        return mu;
    }
}