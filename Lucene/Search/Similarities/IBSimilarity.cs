using Lucene.Search;
using static Lucene.Search.Similarities.Normalization;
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

namespace Lucene.Search.Similarities;
public class IBSimilarity : SimilarityBase
{
    /// <summary>
    /// The probabilistic distribution used to model term occurrence.
    /// </summary>
    protected readonly Distribution distribution;
    /// <summary>
    /// The <em>lambda (&lambda;<sub>w</sub>)</em> parameter.
    /// </summary>
    protected readonly Lambda lambda;
    /// <summary>
    /// The term frequency normalization.
    /// </summary>
    protected readonly Normalization normalization;
    /// <summary>
    /// Creates IBSimilarity from the three components and using default discountOverlaps value.
    /// 
    /// <p>Note that <code>null</code> values are not allowed: if you want no normalization, instead
    /// pass {@link NoNormalization}.
    /// </summary>
    /// <param name = "distribution">probabilistic distribution modeling term occurrence</param>
    /// <param name = "lambda">distribution's &lambda;<sub>w</sub> parameter</param>
    /// <param name = "normalization">term frequency normalization</param>
    public IBSimilarity(Distribution distribution, Lambda lambda, Normalization normalization) : this(distribution, lambda, normalization, true)
    {
    }

    /// <summary>
    /// Creates IBSimilarity from the three components and with the specified discountOverlaps value.
    /// 
    /// <p>Note that <code>null</code> values are not allowed: if you want no normalization, instead
    /// pass {@link NoNormalization}.
    /// </summary>
    /// <param name = "distribution">probabilistic distribution modeling term occurrence</param>
    /// <param name = "lambda">distribution's &lambda;<sub>w</sub> parameter</param>
    /// <param name = "normalization">term frequency normalization</param>
    /// <param name = "discountOverlaps">true if overlap tokens should not impact document length for scoring.</param>
    public IBSimilarity(Distribution distribution, Lambda lambda, Normalization normalization, bool discountOverlaps) : base(discountOverlaps)
    {
        this.distribution = distribution;
        this.lambda = lambda;
        this.normalization = normalization;
    }

    protected internal override double Score(BasicStats stats, double freq, double docLen)
    {
        return stats.GetBoost() * distribution.Score(stats, normalization.Tfn(stats, freq, docLen), lambda.DoLambda(stats));
    }

    protected override void Explain(IList<Explanation> subs, BasicStats stats, double freq, double docLen)
    {
        if (stats.GetBoost() != 1.0D)
        {
            subs.Add(Explanation.Match((float)(stats.GetBoost()), "boost, query boost"));
        }

        Explanation normExpl = normalization.Explain(stats, freq, docLen);
        Explanation lambdaExpl = lambda.Explain(stats);
        subs.Add(normExpl);
        subs.Add(lambdaExpl);
        subs.Add(distribution.Explain(stats, normExpl.GetValue().FloatValue(), lambdaExpl.GetValue().FloatValue()));
    }

    protected internal override Explanation Explain(BasicStats stats, Explanation freq, double docLen)
    {
        IList<Explanation> subs = new List<Explanation>();
        Explain(subs, stats, freq.GetValue().DoubleValue(), docLen);
        return Explanation.Match((float)(Score(stats, freq.GetValue().DoubleValue(), docLen)), "score(" + GetType().GetSimpleName() + ", freq=" + freq.GetValue() + "), computed as boost * " + "distribution.score(stats, normalization.tfn(stats, freq," + " docLen), lambda.lambda(stats)) from:", subs);
    }

    /// <summary>
    /// The name of IB methods follow the pattern {@code IB <distribution> <lambda><normalization>}.
    /// The name of the distribution is the same as in the original paper; for the names of lambda
    /// parameters, refer to the javadoc of the {@link Lambda} classes.
    /// </summary>
    public override string ToString()
    {
        return "IB " + distribution.ToString() + "-" + lambda.ToString() + normalization.ToString();
    }

    /// <summary>
    /// Returns the distribution
    /// </summary>
    public virtual Distribution GetDistribution()
    {
        return distribution;
    }

    /// <summary>
    /// Returns the distribution's lambda parameter
    /// </summary>
    public virtual Lambda GetLambda()
    {
        return lambda;
    }

    /// <summary>
    /// Returns the term frequency normalization
    /// </summary>
    public virtual Normalization GetNormalization()
    {
        return normalization;
    }
}