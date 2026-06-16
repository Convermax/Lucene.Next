using Lucene.Index;
using Lucene.Search;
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

    public override Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, FieldStats fieldStats, params TermStats[] termStats)
    {
        return Get(fieldStats.Field()).Scorer(boost, fieldStats, termStats);
    }

    /// <summary>
    /// Returns a {@link Similarity} for scoring a field.
    /// </summary>
    public abstract Similarity Get(string name);
    public Lucene.Search.Similarities.Similarity this[string name]
    {
        get
        {
            return Get(name);
        }
    }
}