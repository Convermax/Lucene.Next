using Org.Apache.Lucene.Search;
using static Org.Apache.Lucene.Search.Similarities.Normalization;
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
public class DFRSimilarity : SimilarityBase
{
    /// <summary>
    /// The basic model for information content.
    /// </summary>
    protected readonly BasicModel basicModel;
    /// <summary>
    /// The first normalization of the information content.
    /// </summary>
    protected readonly AfterEffect afterEffect;
    /// <summary>
    /// The term frequency normalization.
    /// </summary>
    protected readonly Normalization normalization;
    /// <summary>
    /// Creates DFRSimilarity from the three components and using default discountOverlaps value.
    /// 
    /// <p>Note that <code>null</code> values are not allowed: if you want no normalization, instead
    /// pass {@link NoNormalization}.
    /// </summary>
    /// <param name = "basicModel">Basic model of information content</param>
    /// <param name = "afterEffect">First normalization of information gain</param>
    /// <param name = "normalization">Second (length) normalization</param>
    public DFRSimilarity(BasicModel basicModel, AfterEffect afterEffect, Normalization normalization) : this(basicModel, afterEffect, normalization, true)
    {
    }

    /// <summary>
    /// Creates DFRSimilarity from the three components and with the specified discountOverlaps value.
    /// 
    /// <p>Note that <code>null</code> values are not allowed: if you want no normalization, instead
    /// pass {@link NoNormalization}.
    /// </summary>
    /// <param name = "basicModel">Basic model of information content</param>
    /// <param name = "afterEffect">First normalization of information gain</param>
    /// <param name = "normalization">Second (length) normalization</param>
    /// <param name = "discountOverlaps">True if overlap tokens (tokens with a position of increment of zero)
    ///     are discounted from the document's length.</param>
    public DFRSimilarity(BasicModel basicModel, AfterEffect afterEffect, Normalization normalization, bool discountOverlaps) : base(discountOverlaps)
    {
        if (basicModel == null || afterEffect == null || normalization == null)
        {
            throw new NullReferenceException("null parameters not allowed.");
        }

        this.basicModel = basicModel;
        this.afterEffect = afterEffect;
        this.normalization = normalization;
    }

    protected override double Score(BasicStats stats, double freq, double docLen)
    {
        double tfn = normalization.Tfn(stats, freq, docLen);
        double aeTimes1pTfn = afterEffect.ScoreTimes1pTfn(stats);
        return stats.GetBoost() * basicModel.Score(stats, tfn, aeTimes1pTfn);
    }

    protected override void Explain(IList<Explanation> subs, BasicStats stats, double freq, double docLen)
    {
        if (stats.GetBoost() != 1.0D)
        {
            subs.Add(Explanation.Match((float)(stats.GetBoost()), "boost, query boost"));
        }

        Explanation normExpl = normalization.Explain(stats, freq, docLen);
        double tfn = normalization.Tfn(stats, freq, docLen);
        double aeTimes1pTfn = afterEffect.ScoreTimes1pTfn(stats);
        subs.Add(normExpl);
        subs.Add(basicModel.Explain(stats, tfn, aeTimes1pTfn));
        subs.Add(afterEffect.Explain(stats, tfn));
    }

    protected override Explanation Explain(BasicStats stats, Explanation freq, double docLen)
    {
        IList<Explanation> subs = new List();
        Explain(subs, stats, freq.GetValue().DoubleValue(), docLen);
        return Explanation.Match((float)(Score(stats, freq.GetValue().DoubleValue(), docLen)), "score(" + GetType().GetSimpleName() + ", freq=" + freq.GetValue() + "), computed as boost * " + "basicModel.score(stats, tfn) * afterEffect.score(stats, tfn) from:", subs);
    }

    public override string ToString()
    {
        return "DFR " + basicModel.ToString() + afterEffect.ToString() + normalization.ToString();
    }

    /// <summary>
    /// Returns the basic model of information content
    /// </summary>
    public virtual BasicModel GetBasicModel()
    {
        return basicModel;
    }

    /// <summary>
    /// Returns the first normalization
    /// </summary>
    public virtual AfterEffect GetAfterEffect()
    {
        return afterEffect;
    }

    /// <summary>
    /// Returns the second normalization
    /// </summary>
    public virtual Normalization GetNormalization()
    {
        return normalization;
    }
}