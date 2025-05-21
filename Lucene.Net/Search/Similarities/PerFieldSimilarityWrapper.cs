using Org.Apache.Lucene.Index;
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
public abstract class PerFieldSimilarityWrapper : Similarity
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    public PerFieldSimilarityWrapper()
    {
    }

    public override long ComputeNorm(FieldInvertState state)
    {
        return Get(state.GetName()).ComputeNorm(state);
    }

    public override Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, CollectionStatistics collectionStats, params TermStatistics[] termStats)
    {
        return Get(collectionStats.Field()).Scorer(boost, collectionStats, termStats);
    }

    /// <summary>
    /// Returns a {@link Similarity} for scoring a field.
    /// </summary>
    public abstract Similarity Get(string name);
}