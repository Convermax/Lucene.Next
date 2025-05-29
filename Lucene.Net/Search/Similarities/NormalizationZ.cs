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
public class NormalizationZ : Normalization
{
    internal readonly float z;
    /// <summary>
    /// Calls {@link #NormalizationZ(float) NormalizationZ(0.3)}
    /// </summary>
    public NormalizationZ() : this(0.30F)
    {
    }

    /// <summary>
    /// Creates NormalizationZ with the supplied parameter <code>z</code>.
    /// </summary>
    /// <param name = "z">represents <code>A/(A+1)</code> where <code>A</code> measures the specificity of the
    ///     language. It ranges from (0 .. 0.5)</param>
    public NormalizationZ(float z)
    {
        if (Float.IsNaN(z) || z <= 0F || z >= 0.5F)
        {
            throw new ArgumentException("illegal z value: " + z + ", must be in the range (0 .. 0.5)");
        }

        this.z = z;
    }

    public override double Tfn(BasicStats stats, double tf, double len)
    {
        return tf * Math.Pow(stats.avgFieldLength / len, z);
    }

    public override Explanation Explain(BasicStats stats, double tf, double len)
    {
        return Explanation.Match((float)(Tfn(stats, tf, len)), GetType().GetSimpleName() + ", computed as tf * Math.pow(avgfl / fl, z) from:", Explanation.Match((float)(tf), "tf, number of occurrences of term in the document"), Explanation.Match((float)(stats.GetAvgFieldLength()), "avgfl, average length of field across all documents"), Explanation.Match((float)(len), "fl, field length of the document"), Explanation.Match(z, "z, relates to specificity of the language"));
    }

    public override string ToString()
    {
        return "Z(" + z + ")";
    }

    /// <summary>
    /// Returns the parameter <code>z</code>
    /// </summary>
    /// <remarks>@see#NormalizationZ(float)</remarks>
    public virtual float GetZ()
    {
        return z;
    }
}