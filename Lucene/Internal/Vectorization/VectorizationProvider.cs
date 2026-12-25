using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using Lucene.Codecs.Hnsw;
using Lucene.Store;

namespace Lucene.Internal.Vectorization;

/// <summary>
/// A provider of vectorization implementations. Where the processor allows it, this class provides
/// optimized implementations (using SIMD) of several algorithms used throughout Apache Lucene.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class VectorizationProvider
{
    internal static readonly Optional<int> TestsVectorSize;
    static VectorizationProvider()
    {
        var vs = Optional<int>.Empty();
        try
        {
            vs = Stream<string>.OfNullable(JavaSystem.GetProperty("tests.vectorsize")).Filter(v => !Set.Of("", "default").Contains(v)).MapToInt(int.Parse).FindAny();
        }
        catch (SecurityException)
        {
        }

        TestsVectorSize = vs;
    }

    /// <summary>
    /// Returns the default instance of the provider matching vectorization possibilities of actual
    /// runtime.
    /// </summary>
    /// <exception cref="IllegalCallerException">if the singleton getter is not called from known Lucene classes.</exception>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static VectorizationProvider GetInstance()
    {
        EnsureCaller();
        return Objects.RequireNonNull(Holder.Instance, "call to getInstance() from subclass of VectorizationProvider");
    }

    internal VectorizationProvider()
    {
    }

    /// <summary>
    /// Returns a singleton (stateless) <see cref="IVectorUtilSupport"/> to support SIMD usage in <see cref="Lucene.Util.VectorUtil"/>.
    /// </summary>
    public abstract IVectorUtilSupport VectorUtilSupport { get; }
    /// <summary>
    /// Returns a FlatVectorsScorer that supports the Lucene99 format.
    /// </summary>
    public abstract IFlatVectorsScorer Lucene99FlatVectorsScorer { get; }
    /// <summary>
    /// Returns a FlatVectorsScorer that supports the Lucene99 format.
    /// </summary>
    public abstract IFlatVectorsScorer Lucene99ScalarQuantizedVectorsScorer { get; }
    /// <summary>
    /// Create a new <see cref="PostingDecodingUtil"/> for the given <see cref="IndexInput"/>.
    /// </summary>
    public abstract PostingDecodingUtil NewPostingDecodingUtil(IndexInput input);
    /// <summary>
    /// Returns a <see cref="IDocValuesRangeSupport"/> instance for bulk numeric range evaluation. The
    /// returned instance uses SIMD when available (Panama Vector API), falling back to a scalar loop
    /// otherwise.
    /// </summary>
    public abstract IDocValuesRangeSupport DocValuesRangeSupport { get; }
    /// <summary>
    /// Returns a <see cref="IDocValuesBulkDecodeSupport"/> instance for bulk numeric value decode. The
    /// returned instance uses SIMD when available (Panama Vector API), falling back to a scalar loop
    /// otherwise.
    /// </summary>
    public abstract IDocValuesBulkDecodeSupport DocValuesBulkDecodeSupport { get; }
    private static readonly Logger Log = Logger.GetLogger(typeof(VectorizationProvider).GetName());
    // visible for tests
    internal static VectorizationProvider Lookup(bool testMode)
    {
        return Vector.IsHardwareAccelerated ? new SimdVectorizationProvider() : new DefaultVectorizationProvider();
    }

    // add all possible callers here as FQCN:
    private static readonly HashSet<string> ValidCallers = Set.Of("Lucene.Codecs.Hnsw.FlatVectorScorerUtil", "Lucene.Util.VectorUtil", "Lucene.Codecs.Lucene104.Lucene104PostingsReader", "Lucene.Codecs.Lucene104.PostingIndexInput", "Lucene.Codecs.Lucene90.Lucene90DocValuesProducer", "Lucene.Tests.Util.TestSysoutsLimits");
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void EnsureCaller()
    {
        var trace = new StackTrace();
        bool validCaller = trace.GetFrames().Skip(2).Take(1).Any(f => ValidCallers.Contains(f.GetMethod().DeclaringType.FullName));
        if (!validCaller)
        {
            throw new IllegalCallerException("VectorizationProvider is internal and can only be used by known Lucene classes.");
        }
    }

    /// <summary>
    /// This static holder class prevents classloading deadlock.
    /// </summary>
    private sealed class Holder
    {
        private Holder()
        {
        }

        internal static readonly VectorizationProvider Instance = Lookup(false);
    }
}
