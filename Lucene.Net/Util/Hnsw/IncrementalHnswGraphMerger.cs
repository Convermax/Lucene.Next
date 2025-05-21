using static Org.Apache.Lucene.Search.DocIdSetIterator;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Hnsw;
using Org.Apache.Lucene.Codecs.Perfield;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Internal.Hppc;
using Org.Apache.Lucene.Util;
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
public class IncrementalHnswGraphMerger : HnswGraphMerger
{
    protected readonly FieldInfo fieldInfo;
    protected readonly RandomVectorScorerSupplier scorerSupplier;
    protected readonly int M;
    protected readonly int beamWidth;
    protected KnnVectorsReader initReader;
    protected MergeState.DocMap initDocMap;
    protected int initGraphSize;
    /// <summary>
    /// </summary>
    /// <param name = "fieldInfo">FieldInfo for the field being merged</param>
    public IncrementalHnswGraphMerger(FieldInfo fieldInfo, RandomVectorScorerSupplier scorerSupplier, int M, int beamWidth)
    {
        this.fieldInfo = fieldInfo;
        this.scorerSupplier = scorerSupplier;
        this.M = M;
        this.beamWidth = beamWidth;
    }

    /// <summary>
    /// Adds a reader to the graph merger if it meets the following criteria: 1. Does not contain any
    /// deleted docs 2. Is a HnswGraphProvider/PerFieldKnnVectorReader 3. Has the most docs of any
    /// previous reader that met the above criteria
    /// </summary>
    public virtual IncrementalHnswGraphMerger AddReader(KnnVectorsReader reader, MergeState.DocMap docMap, Bits liveDocs)
    {
        KnnVectorsReader currKnnVectorsReader = reader;
        if (reader is PerFieldKnnVectorsFormat.FieldsReader candidateReader)
        {
            currKnnVectorsReader = candidateReader.GetFieldReader(fieldInfo.name);
        }

        if (!(currKnnVectorsReader is HnswGraphProvider) || !NoDeletes(liveDocs))
        {
            return this;
        }

        int candidateVectorCount = 0;
        switch (fieldInfo.GetVectorEncoding())
        {
            case BYTE:
            {
                ByteVectorValues byteVectorValues = currKnnVectorsReader.GetByteVectorValues(fieldInfo.name);
                if (byteVectorValues == null)
                {
                    return this;
                }

                candidateVectorCount = byteVectorValues.Count();
            }

            case FLOAT32:
            {
                FloatVectorValues vectorValues = currKnnVectorsReader.GetFloatVectorValues(fieldInfo.name);
                if (vectorValues == null)
                {
                    return this;
                }

                candidateVectorCount = vectorValues.Count();
            }
        }

        if (candidateVectorCount > initGraphSize)
        {
            initReader = currKnnVectorsReader;
            initDocMap = docMap;
            initGraphSize = candidateVectorCount;
        }

        return this;
    }

    /// <summary>
    /// Builds a new HnswGraphBuilder using the biggest graph from the merge state as a starting point.
    /// If no valid readers were added to the merge state, a new graph is created.
    /// </summary>
    /// <param name = "mergedVectorValues">vector values in the merged segment</param>
    /// <param name = "maxOrd">max num of vectors that will be merged into the graph</param>
    /// <returns>HnswGraphBuilder</returns>
    /// <exception cref = "IOException">If an error occurs while reading from the merge state</exception>
    protected virtual HnswBuilder CreateBuilder(KnnVectorValues mergedVectorValues, int maxOrd)
    {
        if (initReader == null)
        {
            return HnswGraphBuilder.Create(scorerSupplier, M, beamWidth, HnswGraphBuilder.randSeed, maxOrd);
        }

        HnswGraph initializerGraph = ((HnswGraphProvider)(initReader)).GetGraph(fieldInfo.name);
        Org.Apache.Lucene.Util.BitSet initializedNodes = new FixedBitSet(maxOrd);
        int[] oldToNewOrdinalMap = GetNewOrdMapping(mergedVectorValues, initializedNodes);
        return InitializedHnswGraphBuilder.FromGraph(scorerSupplier, M, beamWidth, HnswGraphBuilder.randSeed, initializerGraph, oldToNewOrdinalMap, initializedNodes, maxOrd);
    }

    public virtual OnHeapHnswGraph Merge(KnnVectorValues mergedVectorValues, InfoStream infoStream, int maxOrd)
    {
        HnswBuilder builder = CreateBuilder(mergedVectorValues, maxOrd);
        builder.SetInfoStream(infoStream);
        return builder.Build(maxOrd);
    }

    /// <summary>
    /// Creates a new mapping from old ordinals to new ordinals and returns the total number of vectors
    /// in the newly merged segment.
    /// </summary>
    /// <param name = "mergedVectorValues">vector values in the merged segment</param>
    /// <param name = "initializedNodes">track what nodes have been initialized</param>
    /// <returns>the mapping from old ordinals to new ordinals</returns>
    /// <exception cref = "IOException">If an error occurs while reading from the merge state</exception>
    protected int[] GetNewOrdMapping(KnnVectorValues mergedVectorValues, Org.Apache.Lucene.Util.BitSet initializedNodes)
    {
        KnnVectorValues.DocIndexIterator initializerIterator = null;
        switch (fieldInfo.GetVectorEncoding())
        {
            case BYTE:
                initializerIterator = initReader.GetByteVectorValues(fieldInfo.name).GetEnumerator();
            case FLOAT32:
                initializerIterator = initReader.GetFloatVectorValues(fieldInfo.name).GetEnumerator();
        }

        IntIntHashMap newIdToOldOrdinal = new IntIntHashMap(initGraphSize);
        int maxNewDocID = -1;
        for (int docId = initializerIterator.NextDoc(); docId != NO_MORE_DOCS; docId = initializerIterator.NextDoc())
        {
            int newId = initDocMap[docId];
            maxNewDocID = Math.Max(newId, maxNewDocID);
            newIdToOldOrdinal.Put(newId, initializerIterator.Index());
        }

        if (maxNewDocID == -1)
        {
            return new int[0];
        }

        int[] oldToNewOrdinalMap = new int[initGraphSize];
        KnnVectorValues.DocIndexIterator mergedVectorIterator = mergedVectorValues.GetEnumerator();
        for (int newDocId = mergedVectorIterator.NextDoc(); newDocId <= maxNewDocID; newDocId = mergedVectorIterator.NextDoc())
        {
            int hashDocIndex = newIdToOldOrdinal.IndexOf(newDocId);
            if (newIdToOldOrdinal.IndexExists(hashDocIndex))
            {
                int newOrd = mergedVectorIterator.Index();
                initializedNodes.Set(newOrd);
                oldToNewOrdinalMap[newIdToOldOrdinal.IndexGet(hashDocIndex)] = newOrd;
            }
        }

        return oldToNewOrdinalMap;
    }

    private static bool NoDeletes(Bits liveDocs)
    {
        if (liveDocs == null)
        {
            return true;
        }

        for (int i = 0; i < liveDocs.Length(); i++)
        {
            if (!liveDocs[i])
            {
                return false;
            }
        }

        return true;
    }

    Org.Apache.Lucene.Util.Hnsw.HnswGraphMerger Org.Apache.Lucene.Util.Hnsw.HnswGraphMerger.AddReader(Org.Apache.Lucene.Codecs.KnnVectorsReader reader, Org.Apache.Lucene.Index.MergeState.DocMap docMap, Org.Apache.Lucene.Util.Bits liveDocs)
    {
        return AddReader(reader, docMap, liveDocs);
    }
}
