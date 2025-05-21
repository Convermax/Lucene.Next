using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Hnsw;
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

namespace Org.Apache.Lucene.Codecs.Hnsw;
public abstract class FlatVectorsReader : KnnVectorsReader, Accountable
{
    /// <summary>
    /// Scorer for flat vectors
    /// </summary>
    protected readonly FlatVectorsScorer vectorScorer;
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected FlatVectorsReader(FlatVectorsScorer vectorsScorer)
    {
        this.vectorScorer = vectorsScorer;
    }

    /// <summary>
    /// </summary>
    /// <returns>the {@link FlatVectorsScorer} for this reader.</returns>
    public virtual FlatVectorsScorer GetFlatVectorScorer()
    {
        return vectorScorer;
    }

    public override void Search(string field, float[] target, KnnCollector knnCollector, Bits acceptDocs)
    {
    }

    public override void Search(string field, byte[] target, KnnCollector knnCollector, Bits acceptDocs)
    {
    }

    /// <summary>
    /// Returns a {@link RandomVectorScorer} for the given field and target vector.
    /// </summary>
    /// <param name = "field">the field to search</param>
    /// <param name = "target">the target vector</param>
    /// <returns>a {@link RandomVectorScorer} for the given field and target vector.</returns>
    /// <exception cref = "IOException">if an I/O error occurs when reading from the index.</exception>
    public abstract RandomVectorScorer GetRandomVectorScorer(string field, float[] target);
    /// <summary>
    /// Returns a {@link RandomVectorScorer} for the given field and target vector.
    /// </summary>
    /// <param name = "field">the field to search</param>
    /// <param name = "target">the target vector</param>
    /// <returns>a {@link RandomVectorScorer} for the given field and target vector.</returns>
    /// <exception cref = "IOException">if an I/O error occurs when reading from the index.</exception>
    public abstract RandomVectorScorer GetRandomVectorScorer(string field, byte[] target);
    public abstract long RamBytesUsed();
}