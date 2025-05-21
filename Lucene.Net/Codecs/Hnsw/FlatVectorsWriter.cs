using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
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
public abstract class FlatVectorsWriter : KnnVectorsWriter
{
    /// <summary>
    /// Scorer for flat vectors
    /// </summary>
    protected readonly FlatVectorsScorer vectorsScorer;
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected FlatVectorsWriter(FlatVectorsScorer vectorsScorer)
    {
        this.vectorsScorer = vectorsScorer;
    }

    /// <summary>
    /// </summary>
    /// <returns>the {@link FlatVectorsScorer} for this reader.</returns>
    public virtual FlatVectorsScorer GetFlatVectorScorer()
    {
        return vectorsScorer;
    }

    /// <summary>
    /// Add a new field for indexing
    /// </summary>
    /// <param name = "fieldInfo">fieldInfo of the field to add</param>
    /// <returns>a writer for the field</returns>
    /// <exception cref = "IOException">if an I/O error occurs when adding the field</exception>
    public abstract override FlatFieldVectorsWriter<object> AddField(FieldInfo fieldInfo);
    /// <summary>
    /// Write the field for merging, providing a scorer over the newly merged flat vectors. This way
    /// any additional merging logic can be implemented by the user of this class.
    /// </summary>
    /// <param name = "fieldInfo">fieldInfo of the field to merge</param>
    /// <param name = "mergeState">mergeState of the segments to merge</param>
    /// <returns>a scorer over the newly merged flat vectors, which should be closed as it holds a
    ///     temporary file handle to read over the newly merged vectors</returns>
    /// <exception cref = "IOException">if an I/O error occurs when merging</exception>
    public abstract CloseableRandomVectorScorerSupplier MergeOneFieldToIndex(FieldInfo fieldInfo, MergeState mergeState);
}