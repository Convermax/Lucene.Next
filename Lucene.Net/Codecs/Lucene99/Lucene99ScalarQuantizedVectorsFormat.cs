using Org.Apache.Lucene.Codecs.Hnsw;
using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Codecs.Lucene99;
public class Lucene99ScalarQuantizedVectorsFormat : FlatVectorsFormat
{
    // The bits that are allowed for scalar quantization
    // We only allow signed byte (7), and half-byte (4)
    // NOTE: we used to allow 8 bits as well, but it was broken so we removed it
    // (https://github.com/apache/lucene/issues/13519)
    private static readonly int ALLOWED_BITS = (1 << 7) | (1 << 4);
    public static readonly string QUANTIZED_VECTOR_COMPONENT = "QVEC";
    public static readonly string NAME = "Lucene99ScalarQuantizedVectorsFormat";
    internal static readonly int VERSION_START = 0;
    internal static readonly int VERSION_ADD_BITS = 1;
    internal static readonly int VERSION_CURRENT = VERSION_ADD_BITS;
    internal static readonly string META_CODEC_NAME = "Lucene99ScalarQuantizedVectorsFormatMeta";
    internal static readonly string VECTOR_DATA_CODEC_NAME = "Lucene99ScalarQuantizedVectorsFormatData";
    internal static readonly string META_EXTENSION = "vemq";
    internal static readonly string VECTOR_DATA_EXTENSION = "veq";
    private static readonly FlatVectorsFormat rawVectorFormat = new Lucene99FlatVectorsFormat(FlatVectorScorerUtil.GetLucene99FlatVectorsScorer());
    /// <summary>
    /// The minimum confidence interval
    /// </summary>
    private static readonly float MINIMUM_CONFIDENCE_INTERVAL = 0.9F;
    /// <summary>
    /// The maximum confidence interval
    /// </summary>
    private static readonly float MAXIMUM_CONFIDENCE_INTERVAL = 1F;
    /// <summary>
    /// Dynamic confidence interval
    /// </summary>
    public static readonly float DYNAMIC_CONFIDENCE_INTERVAL = 0F;
    /// <summary>
    /// Controls the confidence interval used to scalar quantize the vectors the default value is
    /// calculated as `1-1/(vector_dimensions + 1)`
    /// </summary>
    internal readonly float confidenceInterval;
    internal readonly byte bits;
    internal readonly bool compress;
    internal readonly Lucene99ScalarQuantizedVectorScorer flatVectorScorer;
    /// <summary>
    /// Constructs a format using default graph construction parameters
    /// </summary>
    public Lucene99ScalarQuantizedVectorsFormat() : this(null, 7, false)
    {
    }

    /// <summary>
    /// Constructs a format using the given graph construction parameters.
    /// </summary>
    /// <param name = "confidenceInterval">the confidenceInterval for scalar quantizing the vectors, when `null`
    ///     it is calculated based on the vector dimension. When `0`, the quantiles are dynamically
    ///     determined by sampling many confidence intervals and determining the most accurate pair.</param>
    /// <param name = "bits">the number of bits to use for scalar quantization (must be between 1 and 8,
    ///     inclusive)</param>
    /// <param name = "compress">whether to compress the quantized vectors by another 50% when bits=4. If
    ///     `true`, pairs of (4 bit quantized) dimensions are packed into a single byte. This must be
    ///     `false` when bits=7. This provides a trade-off of 50% reduction in hot vector memory usage
    ///     during searching, at some decode speed penalty.</param>
    public Lucene99ScalarQuantizedVectorsFormat(float confidenceInterval, int bits, bool compress) : base(NAME)
    {
        if (confidenceInterval != null && confidenceInterval != DYNAMIC_CONFIDENCE_INTERVAL && (confidenceInterval < MINIMUM_CONFIDENCE_INTERVAL || confidenceInterval > MAXIMUM_CONFIDENCE_INTERVAL))
        {
            throw new ArgumentException("confidenceInterval must be between " + MINIMUM_CONFIDENCE_INTERVAL + " and " + MAXIMUM_CONFIDENCE_INTERVAL + " or 0" + "; confidenceInterval=" + confidenceInterval);
        }

        if (bits < 1 || bits > 8 || (ALLOWED_BITS & (1 << bits)) == 0)
        {
            throw new ArgumentException("bits must be one of: 4, 7; bits=" + bits);
        }

        if (bits > 4 && compress)
        {
            // compress=true otherwise silently does nothing when bits=7?
            throw new ArgumentException("compress=true only applies when bits=4");
        }

        this.bits = (byte)(bits);
        this.confidenceInterval = confidenceInterval;
        this.compress = compress;
        this.flatVectorScorer = new Lucene99ScalarQuantizedVectorScorer(DefaultFlatVectorScorer.INSTANCE);
    }

    public static float CalculateDefaultConfidenceInterval(int vectorDimension)
    {
        return Math.Max(MINIMUM_CONFIDENCE_INTERVAL, 1F - (1F / (vectorDimension + 1)));
    }

    public virtual string ToString()
    {
        return NAME + "(name=" + NAME + ", confidenceInterval=" + confidenceInterval + ", bits=" + bits + ", compress=" + compress + ", flatVectorScorer=" + flatVectorScorer + ", rawVectorFormat=" + rawVectorFormat + ")";
    }

    public override FlatVectorsWriter FieldsWriter(SegmentWriteState state)
    {
        return new Lucene99ScalarQuantizedVectorsWriter(state, confidenceInterval, bits, compress, rawVectorFormat.FieldsWriter(state), flatVectorScorer);
    }

    public override FlatVectorsReader FieldsReader(SegmentReadState state)
    {
        return new Lucene99ScalarQuantizedVectorsReader(state, rawVectorFormat.FieldsReader(state), flatVectorScorer);
    }
}