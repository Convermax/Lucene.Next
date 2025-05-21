using static Org.Apache.Lucene.Search.Similarities.SimilarityBase;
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
public class NormalizationH2 : Normalization
{
    private readonly float c;
    /// <summary>
    /// Creates NormalizationH2 with the supplied parameter <code>c</code>.
    /// </summary>
    /// <param name = "c">hyper-parameter that controls the term frequency normalization with respect to the
    ///     document length.</param>
    public NormalizationH2(float c)
    {
        // unbounded but typical range 0..10 or so
        if (Float.IsFinite(c) == false || c < 0)
        {
            throw new ArgumentException("illegal c value: " + c + ", must be a non-negative finite value");
        }

        this.c = c;
    }

    /// <summary>
    /// Calls {@link #NormalizationH2(float) NormalizationH2(1)}
    /// </summary>
    public NormalizationH2() : this(1)
    {
    }

    public override double Tfn(BasicStats stats, double tf, double len)
    {
        return tf * Log2(1 + c * stats.GetAvgFieldLength() / len);
    }

    public override Explanation Explain(BasicStats stats, double tf, double len)
    {
        return Explanation.Match((float)(Tfn(stats, tf, len)), GetType().GetSimpleName() + ", computed as tf * log2(1 + c * avgfl / fl) from:", Explanation.Match((float)(tf), "tf, number of occurrences of term in the document"), Explanation.Match(c, "c, hyper-parameter"), Explanation.Match((float)(stats.GetAvgFieldLength()), "avgfl, average length of field across all documents"), Explanation.Match((float)(len), "fl, field length of the document"));
    }

    public override string ToString()
    {
        return "2";
    }

    /// <summary>
    /// Returns the <code>c</code> parameter.
    /// </summary>
    /// <remarks>@see#NormalizationH2(float)</remarks>
    public virtual float GetC()
    {
        return c;
    }
}