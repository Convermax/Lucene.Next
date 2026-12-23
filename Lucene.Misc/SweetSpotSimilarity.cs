using Lucene.Search.Similarities;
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

namespace Lucene.Misc;
public class SweetSpotSimilarity : ClassicSimilarity
{
    private int ln_min = 1;
    private int ln_max = 1;
    private float ln_steep = 0.5F;
    private float tf_base = 0.0F;
    private float tf_min = 0.0F;
    private float tf_hyper_min = 0.0F;
    private float tf_hyper_max = 2.0F;
    private double tf_hyper_base = 1.3D;
    private float tf_hyper_xoffset = 10.0F;
    /// <summary>
    /// Default constructor: parameter-free
    /// </summary>
    public SweetSpotSimilarity() : base()
    {
    }

    /// <summary>
    /// Primary constructor.
    /// </summary>
    public SweetSpotSimilarity(bool discountOverlaps) : base(discountOverlaps)
    {
    }

    /// <summary>
    /// Sets the baseline and minimum function variables for baselineTf
    /// </summary>
    /// <remarks>@see#baselineTf</remarks>
    public virtual void SetBaselineTfFactors(float @base, float min)
    {
        tf_min = min;
        tf_base = @base;
    }

    /// <summary>
    /// Sets the function variables for the hyperbolicTf functions
    /// </summary>
    /// <param name = "min">the minimum tf value to ever be returned (default: 0.0)</param>
    /// <param name = "max">the maximum tf value to ever be returned (default: 2.0)</param>
    /// <param name = "base">the base value to be used in the exponential for the hyperbolic function (default:
    ///     1.3)</param>
    /// <param name = "xoffset">the midpoint of the hyperbolic function (default: 10.0)</param>
    /// <remarks>@see#hyperbolicTf</remarks>
    public virtual void SetHyperbolicTfFactors(float min, float max, double @base, float xoffset)
    {
        tf_hyper_min = min;
        tf_hyper_max = max;
        tf_hyper_base = @base;
        tf_hyper_xoffset = xoffset;
    }

    /// <summary>
    /// Sets the default function variables used by lengthNorm when no field specific variables have
    /// been set.
    /// </summary>
    /// <remarks>@see#lengthNorm</remarks>
    public virtual void SetLengthNormFactors(int min, int max, float steepness)
    {
        this.ln_min = min;
        this.ln_max = max;
        this.ln_steep = steepness;
    }

    /// <summary>
    /// Implemented as: <code>
    /// 1/sqrt( steepness * (abs(x-min) + abs(x-max) - (max-min)) + 1 )
    /// </code>.
    /// 
    /// <p>This degrades to <code>1/sqrt(x)</code> when min and max are both 1 and steepness is 0.5
    /// 
    /// <p>:TODO: potential optimization is to just flat out return 1.0f if numTerms is between min and
    /// max.
    /// </summary>
    /// <remarks>
    /// @see#setLengthNormFactors
    /// @see<a href="doc-files/ss.computeLengthNorm.svg">An SVG visualization of this function</a>
    /// </remarks>
    public override float LengthNorm(int numTerms)
    {
        int l = ln_min;
        int h = ln_max;
        float s = ln_steep;
        return (float)((1.0F / Math.Sqrt((s * (float)((Math.Abs(numTerms - l) + Math.Abs(numTerms - h) - (h - l)))) + 1.0F)));
    }

    /// <summary>
    /// Delegates to baselineTf
    /// </summary>
    /// <remarks>@see#baselineTf</remarks>
    public override float Tf(float freq)
    {
        return BaselineTf(freq);
    }

    /// <summary>
    /// Implemented as: <code>
    ///  (x &lt;= min) &#63; base : sqrt(x+(base**2)-min)
    /// </code> ...but with a special case check for 0.
    /// 
    /// <p>This degrades to <code>sqrt(x)</code> when min and base are both 0
    /// </summary>
    /// <remarks>
    /// @see#setBaselineTfFactors
    /// @see<a href="doc-files/ss.baselineTf.svg">An SVG visualization of this function</a>
    /// </remarks>
    public virtual float BaselineTf(float freq)
    {
        if (0.0F == freq)
            return 0.0F;
        return (freq <= tf_min) ? tf_base : (float)(Math.Sqrt(freq + (tf_base * tf_base) - tf_min));
    }

    /// <summary>
    /// Uses a hyperbolic tangent function that allows for a hard max... <code>
    /// tf(x)=min+(max-min)/2*(((base**(x-xoffset)-base**-(x-xoffset))/(base**(x-xoffset)+base**-(x-xoffset)))+1)
    /// </code>
    /// 
    /// <p>This code is provided as a convenience for subclasses that want to use a hyperbolic tf
    /// function.
    /// </summary>
    /// <remarks>
    /// @see#setHyperbolicTfFactors
    /// @see<a href="doc-files/ss.hyperbolicTf.svg">An SVG visualization of this function</a>
    /// </remarks>
    public virtual float HyperbolicTf(float freq)
    {
        if (0.0F == freq)
            return 0.0F;
        float min = tf_hyper_min;
        float max = tf_hyper_max;
        double @base = tf_hyper_base;
        float xoffset = tf_hyper_xoffset;
        double x = (double)((freq - xoffset));
        float result = min + (float)(((max - min) / 2.0F * (((Math.Pow(@base, x) - Math.Pow(@base, -x)) / (Math.Pow(@base, x) + Math.Pow(@base, -x))) + 1.0D)));
        return float.IsNaN(result) ? max : result;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("SweetSpotSimilarity").Append('(').Append("ln_min=").Append(ln_min).Append(", ").Append("ln_max=").Append(ln_max).Append(", ").Append("ln_steep=").Append(JavaText.Format(ln_steep)).Append(", ").Append("tf_base=").Append(JavaText.Format(tf_base)).Append(", ").Append("tf_min=").Append(JavaText.Format(tf_min)).Append(", ").Append("tf_hyper_min=").Append(JavaText.Format(tf_hyper_min)).Append(", ").Append("tf_hyper_max=").Append(JavaText.Format(tf_hyper_max)).Append(", ").Append("tf_hyper_base=").Append(JavaText.Format(tf_hyper_base)).Append(", ").Append("tf_hyper_xoffset=").Append(JavaText.Format(tf_hyper_xoffset)).Append(")");
        return sb.ToString();
    }
}