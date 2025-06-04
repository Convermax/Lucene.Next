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

namespace Lucene.Util.Hnsw;
public interface RandomVectorScorerSupplier
{
    /// <summary>
    /// This creates a {@link UpdateableRandomVectorScorer} for scoring random nodes in batches against
    /// an ordinal.
    /// </summary>
    /// <returns>a new {@link UpdateableRandomVectorScorer}</returns>
    UpdateableRandomVectorScorer Scorer();
    /// <summary>
    /// Make a copy of the supplier, which will copy the underlying vectorValues so the copy is safe to
    /// be used in other threads.
    /// </summary>
    RandomVectorScorerSupplier Copy();
}