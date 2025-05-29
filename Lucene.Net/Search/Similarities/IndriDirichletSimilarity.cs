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
public class IndriDirichletSimilarity : LMSimilarity
{
    /// <summary>
    /// The &mu; parameter.
    /// </summary>
    private readonly float mu;
    /// <summary>
    /// Instantiates the similarity with the provided parameters.
    /// </summary>
    public IndriDirichletSimilarity(CollectionModel collectionModel, bool discountOverlaps, float mu) : base(collectionModel, discountOverlaps)
    {
        this.mu = mu;
    }

    /// <summary>
    /// Instantiates the similarity with the provided &mu; parameter.
    /// </summary>
    public IndriDirichletSimilarity(CollectionModel collectionModel, float mu) : base(collectionModel)
    {
        this.mu = mu;
    }

    /// <summary>
    /// Instantiates the similarity with the provided &mu; parameter.
    /// </summary>
    public IndriDirichletSimilarity(float mu)
    {
        this.mu = mu;
    }

    /// <summary>
    /// Instantiates the similarity with the default &mu; value of 2000.
    /// </summary>
    public IndriDirichletSimilarity(CollectionModel collectionModel) : this(collectionModel, 2000)
    {
    }

    /// <summary>
    /// Instantiates the similarity with the default &mu; value of 2000.
    /// </summary>
    public IndriDirichletSimilarity() : this(new IndriCollectionModel(), 2000)
    {
    }

    protected override double Score(BasicStats stats, double freq, double docLen)
    {
        double collectionProbability = ((LMStats)(stats)).GetCollectionProbability();
        double score = (freq + (mu * collectionProbability)) / (docLen + mu);
        return (Math.Log(score));
    }

    protected override void Explain(IList<Explanation> subs, BasicStats stats, double freq, double docLen)
    {
        if (stats.GetBoost() != 1.0F)
        {
            subs.Add(Explanation.Match(stats.GetBoost(), "boost"));
        }

        subs.Add(Explanation.Match(mu, "mu"));
        double collectionProbability = ((LMStats)(stats)).GetCollectionProbability();
        Explanation weightExpl = Explanation.Match((float)(Math.Log((freq + (mu * collectionProbability)) / (docLen + mu))), "term weight");
        subs.Add(weightExpl);
        subs.Add(Explanation.Match((float)(Math.Log(mu / (docLen + mu))), "document norm"));
        base.Explain(subs, stats, freq, docLen);
    }

    /// <summary>
    /// Returns the &mu; parameter.
    /// </summary>
    public virtual float GetMu()
    {
        return mu;
    }

    public override string GetName()
    {
        return String.Format(Locale.ROOT, "IndriDirichlet(%f)", GetMu());
    }

    /// <summary>
    /// Models {@code p(w|C)} as the number of occurrences of the term in the collection, divided by
    /// the total number of tokens {@code + 1}.
    /// </summary>
    public class IndriCollectionModel : CollectionModel
    {
        /// <summary>
        /// Sole constructor: parameter-free
        /// </summary>
        public IndriCollectionModel()
        {
        }

        public virtual double ComputeProbability(BasicStats stats)
        {
            return ((double)(stats.GetTotalTermFreq())) / ((double)(stats.GetNumberOfFieldTokens()));
        }

        public virtual string GetName()
        {
            return null;
        }
    }
}