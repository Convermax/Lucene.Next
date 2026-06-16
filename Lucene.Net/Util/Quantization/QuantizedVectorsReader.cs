using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Hnsw;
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

namespace Lucene.Util.Quantization;
public interface QuantizedVectorsReader : IDisposable, Accountable
{
    BaseQuantizedByteVectorValues GetQuantizedVectorValues(string fieldName);
    ScalarQuantizer GetQuantizationState(string fieldName);
    /// <summary>
    /// Provides a scorer for merging this quantized vector reader. This way any additional merging
    /// logic can be implemented by the user of this class.
    /// </summary>
    /// <param name = "fieldInfo">fieldInfo of the field to merge</param>
    /// <param name = "segmentWriteState">the SegmentWriteState to write temporary files if needed</param>
    /// <returns>a scorer over the newly merged flat vectors, which should be closed as it may hold
    ///     temporary file handles to read over auxiliary data structures</returns>
    /// <exception cref = "IOException">if an I/O error occurs when merging</exception>
    CloseableRandomVectorScorerSupplier GetRandomVectorScorerSupplierForMerge(FieldInfo fieldInfo, SegmentWriteState segmentWriteState);
}