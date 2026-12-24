using System.Text;
using Lucene.Search.Similarities;

namespace Lucene.Misc;

/// <summary>
/// <para>
/// A similarity with a lengthNorm that provides for a "plateau" of equally good lengths, and tf
/// helper functions.
/// </para>
/// <para>
/// For lengthNorm, A min/max can be specified to define the plateau of lengths that should all
/// have a norm of 1.0. Below the min, and above the max the lengthNorm drops off in a sqrt function.
/// </para>
/// <para>
/// For tf, baselineTf and hyperbolicTf functions are provided, which subclasses can choose
/// between.
/// </para>
/// </summary>
/// <remarks>See A Gnuplot file used to generate some of the visualizations
///     referenced from each function.</remarks>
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
    /// <seealso cref="BaselineTf"/>
    public virtual void SetBaselineTfFactors(float @base, float min)
    {
        tf_min = min;
        tf_base = @base;
    }

    /// <summary>
    /// Sets the function variables for the hyperbolicTf functions
    /// </summary>
    /// <param name="min">the minimum tf value to ever be returned (default: 0.0)</param>
    /// <param name="max">the maximum tf value to ever be returned (default: 2.0)</param>
    /// <param name="base">the base value to be used in the exponential for the hyperbolic function (default:
    ///     1.3)</param>
    /// <param name="xoffset">the midpoint of the hyperbolic function (default: 10.0)</param>
    /// <seealso cref="HyperbolicTf"/>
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
    /// <seealso cref="LengthNorm"/>
    public virtual void SetLengthNormFactors(int min, int max, float steepness)
    {
        this.ln_min = min;
        this.ln_max = max;
        this.ln_steep = steepness;
    }

    /// <summary>
    /// <para>
    /// Implemented as: <c>1/sqrt( steepness * (abs(x-min) + abs(x-max) - (max-min)) + 1 )</c>.
    /// </para>
    /// <para>
    /// This degrades to <c>1/sqrt(x)</c> when min and max are both 1 and steepness is 0.5
    /// </para>
    /// <para>
    /// :TODO: potential optimization is to just flat out return 1.0f if numTerms is between min and
    /// max.
    /// </para>
    /// </summary>
    /// <seealso cref="SetLengthNormFactors"/>
    /// <remarks>See An SVG visualization of this function</remarks>
    public override float LengthNorm(int numTerms)
    {
        int l = ln_min;
        int h = ln_max;
        float s = ln_steep;
        return (float)(1.0F / Math.Sqrt((s * (float)(Math.Abs(numTerms - l) + Math.Abs(numTerms - h) - (h - l))) + 1.0F));
    }

    /// <summary>
    /// Delegates to baselineTf
    /// </summary>
    /// <seealso cref="BaselineTf"/>
    public override float Tf(float freq)
    {
        return BaselineTf(freq);
    }

    /// <summary>
    /// <para>
    /// Implemented as: <c>(x &lt;= min) &#63; base : sqrt(x+(base**2)-min)</c> ...but with a special case check for 0.
    /// </para>
    /// <para>
    /// This degrades to <c>sqrt(x)</c> when min and base are both 0
    /// </para>
    /// </summary>
    /// <seealso cref="SetBaselineTfFactors"/>
    /// <remarks>See An SVG visualization of this function</remarks>
    public virtual float BaselineTf(float freq)
    {
        if (0.0F == freq)
            return 0.0F;
        return (freq <= tf_min) ? tf_base : (float)Math.Sqrt(freq + (tf_base * tf_base) - tf_min);
    }

    /// <summary>
    /// <para>
    /// Uses a hyperbolic tangent function that allows for a hard max... <c>tf(x)=min+(max-min)/2*(((base**(x-xoffset)-base**-(x-xoffset))/(base**(x-xoffset)+base**-(x-xoffset)))+1)</c>
    /// </para>
    /// <para>
    /// This code is provided as a convenience for subclasses that want to use a hyperbolic tf
    /// function.
    /// </para>
    /// </summary>
    /// <seealso cref="SetHyperbolicTfFactors"/>
    /// <remarks>See An SVG visualization of this function</remarks>
    public virtual float HyperbolicTf(float freq)
    {
        if (0.0F == freq)
            return 0.0F;
        float min = tf_hyper_min;
        float max = tf_hyper_max;
        double @base = tf_hyper_base;
        float xoffset = tf_hyper_xoffset;
        double x = (double)(freq - xoffset);
        float result = min + (float)((max - min) / 2.0F * (((Math.Pow(@base, x) - Math.Pow(@base, -x)) / (Math.Pow(@base, x) + Math.Pow(@base, -x))) + 1.0D));
        return float.IsNaN(result) ? max : result;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("SweetSpotSimilarity").Append('(').Append("ln_min=").Append(ln_min).Append(", ").Append("ln_max=").Append(ln_max).Append(", ").Append("ln_steep=").Append(JavaText.Format(ln_steep)).Append(", ").Append("tf_base=").Append(JavaText.Format(tf_base)).Append(", ").Append("tf_min=").Append(JavaText.Format(tf_min)).Append(", ").Append("tf_hyper_min=").Append(JavaText.Format(tf_hyper_min)).Append(", ").Append("tf_hyper_max=").Append(JavaText.Format(tf_hyper_max)).Append(", ").Append("tf_hyper_base=").Append(JavaText.Format(tf_hyper_base)).Append(", ").Append("tf_hyper_xoffset=").Append(JavaText.Format(tf_hyper_xoffset)).Append(")");
        return sb.ToString();
    }
}
