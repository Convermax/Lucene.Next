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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search;
public abstract class Scorable
{
    /// <summary>
    /// Returns the score of the current document matching the query.
    /// </summary>
    public abstract float Score();
    /// <summary>
    /// Returns the smoothing score of the current document matching the query. This score is used when
    /// the query/term does not appear in the document, and behaves like an idf. The smoothing score is
    /// particularly important when the Scorer returns a product of probabilities so that the document
    /// score does not go to zero when one probability is zero. This can return 0 or a smoothing score.
    /// 
    /// <p>Smoothing scores are described in many papers, including: Metzler, D. and Croft, W. B. ,
    /// "Combining the Language Model and Inference Network Approaches to Retrieval," Information
    /// Processing and Management Special Issue on Bayesian Networks and Information Retrieval, 40(5),
    /// pp.735-750.
    /// </summary>
    public virtual float SmoothingScore(int docId)
    {
        return 0F;
    }

    /// <summary>
    /// Optional method: Tell the scorer that its iterator may safely ignore all documents whose score
    /// is less than the given {@code minScore}. This is a no-op by default.
    /// 
    /// <p>This method may only be called from collectors that use {@link ScoreMode#TOP_SCORES}, and
    /// successive calls may only set increasing values of {@code minScore}.
    /// </summary>
    public virtual void SetMinCompetitiveScore(float minScore)
    {
    }

    /// <summary>
    /// Returns child sub-scorers positioned on the current document
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public virtual Collection<ChildScorable> GetChildren()
    {
        return Collections.EmptyList();
    }

    /// <summary>
    /// A child Scorer and its relationship to its parent. The meaning of the relationship depends upon
    /// the parent query.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public class ChildScorable
    {
        /// <summary>
        /// Child Scorer. (note this is typically a direct child, and may itself also have children).
        /// </summary>
        public readonly Scorable child;
        /// <summary>
        /// An arbitrary string relating this scorer to the parent.
        /// </summary>
        public readonly string relationship;
        /// <summary>
        /// Creates a new ChildScorer node with the specified relationship.
        /// 
        /// <p>The relationship can be any string that makes sense to the parent Scorer.
        /// </summary>
        public ChildScorable(Scorable child, string relationship)
        {
            this.child = child;
            this.relationship = relationship;
        }
    }
}