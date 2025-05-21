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

namespace Org.Apache.Lucene.Util.Hnsw;
public interface RandomVectorScorerSupplier
{
    /// <summary>
    /// This creates a {@link RandomVectorScorer} for scoring random nodes in batches against the given
    /// ordinal.
    /// </summary>
    /// <param name = "ord">the ordinal of the node to compare</param>
    /// <returns>a new {@link RandomVectorScorer}</returns>
    RandomVectorScorer Scorer(int ord);
    /// <summary>
    /// Make a copy of the supplier, which will copy the underlying vectorValues so the copy is safe to
    /// be used in other threads.
    /// </summary>
    RandomVectorScorerSupplier Copy();
}