using Lucene.Codecs;
using Lucene.Index;
using Lucene.Util;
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

namespace Lucene.Codecs.Hnsw;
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
    public override IORunnable MergeOneField(FieldInfo fieldInfo, MergeState mergeState)
    {
        MergeOneFlatVectorField(fieldInfo, mergeState);
        return null;
    }

    public abstract void MergeOneFlatVectorField(FieldInfo fieldInfo, MergeState mergeState);
}