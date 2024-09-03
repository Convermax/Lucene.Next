using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util.Hnsw;
public interface HnswGraphMerger
{
    /// <summary>
    /// Adds a reader to the graph merger to record the state
    /// </summary>
    /// <param name = "reader">KnnVectorsReader to add to the merger</param>
    /// <param name = "docMap">MergeState.DocMap for the reader</param>
    /// <param name = "liveDocs">Bits representing live docs, can be null</param>
    /// <returns>this</returns>
    /// <exception cref = "IOException">If an error occurs while reading from the merge state</exception>
    HnswGraphMerger AddReader(KnnVectorsReader reader, MergeState.DocMap docMap, Bits liveDocs);
    /// <summary>
    /// Merge and produce the on heap graph
    /// </summary>
    /// <param name = "mergedVectorIterator">iterator over the vectors in the merged segment</param>
    /// <param name = "infoStream">optional info stream to set to builder</param>
    /// <param name = "maxOrd">max number of vectors that will be added to the graph</param>
    /// <returns>merged graph</returns>
    /// <exception cref = "IOException">during merge</exception>
    OnHeapHnswGraph Merge(DocIdSetIterator mergedVectorIterator, InfoStream infoStream, int maxOrd);
}