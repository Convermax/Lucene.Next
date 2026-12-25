using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Globalization;
using System.Numerics;
using Lucene.Codecs.Hnsw;
using Lucene.Store;

namespace Lucene.Internal.Vectorization;

/// <summary>
/// <para>
/// A provider of vectorization implementations. Depending on the Java version and availability of
/// vectorization modules in the Java runtime this class provides optimized implementations (using
/// SIMD) of several algorithms used throughout Apache Lucene.
/// </para>
/// <para>
/// Expert: set the <c>UPPER_JAVA_FEATURE_VERSION_SYSPROP</c> system property to increase the
/// set of Java versions this class will provide optimized implementations for.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class VectorizationProvider
{
    internal static readonly Optional<int> TESTS_VECTOR_SIZE;
    internal static readonly bool TESTS_FORCE_INTEGER_VECTORS;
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

        TESTS_VECTOR_SIZE = vs;
    }

    private static readonly string UPPER_JAVA_FEATURE_VERSION_SYSPROP = "Lucene.vectorization.upperJavaFeatureVersion";
    private static readonly int DEFAULT_UPPER_JAVA_FEATURE_VERSION = 27;
    private static int GetUpperJavaFeatureVersion()
    {
        int runtimeVersion = DEFAULT_UPPER_JAVA_FEATURE_VERSION;
        try
        {
            string str = JavaSystem.GetProperty(UPPER_JAVA_FEATURE_VERSION_SYSPROP);
            if (str != null)
            {
                runtimeVersion = Math.Max(int.Parse(str, CultureInfo.InvariantCulture), runtimeVersion);
            }
        }
        catch (Exception e) when (e is FormatException or OverflowException)
        {
            Logger.GetLogger(typeof(VectorizationProvider).GetName()).Warning("Cannot read sysprop " + UPPER_JAVA_FEATURE_VERSION_SYSPROP + ", so the default value will be used.");
        }
        catch (SecurityException)
        {
            Logger.GetLogger(typeof(VectorizationProvider).GetName()).Warning("Cannot read sysprop " + UPPER_JAVA_FEATURE_VERSION_SYSPROP + ", so the default value will be used.");
        }

        return runtimeVersion;
    }

    /// <summary>
    /// Returns the default instance of the provider matching vectorization possibilities of actual
    /// runtime.
    /// </summary>
    /// <exception cref = "IllegalCallerException">if the singleton getter is not called from known Lucene classes.</exception>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static VectorizationProvider GetInstance()
    {
        EnsureCaller();
        return Objects.RequireNonNull(Holder.INSTANCE, "call to getInstance() from subclass of VectorizationProvider");
    }

    internal VectorizationProvider()
    {
    }

    /// <summary>
    /// Returns a singleton (stateless) <see cref="IVectorUtilSupport"/> to support SIMD usage in <see cref="Lucene.Util.VectorUtil"/>.
    /// </summary>
    public abstract IVectorUtilSupport GetVectorUtilSupport();
    /// <summary>
    /// Returns a FlatVectorsScorer that supports the Lucene99 format.
    /// </summary>
    public abstract IFlatVectorsScorer GetLucene99FlatVectorsScorer();
    /// <summary>
    /// Returns a FlatVectorsScorer that supports the Lucene99 format.
    /// </summary>
    public abstract IFlatVectorsScorer GetLucene99ScalarQuantizedVectorsScorer();
    /// <summary>
    /// Create a new <see cref="PostingDecodingUtil"/> for the given <see cref="IndexInput"/>.
    /// </summary>
    public abstract PostingDecodingUtil NewPostingDecodingUtil(IndexInput input);
    /// <summary>
    /// Returns a <see cref="IDocValuesRangeSupport"/> instance for bulk numeric range evaluation. The
    /// returned instance uses SIMD when available (Panama Vector API), falling back to a scalar loop
    /// otherwise.
    /// </summary>
    public abstract IDocValuesRangeSupport GetDocValuesRangeSupport();
    /// <summary>
    /// Returns a <see cref="IDocValuesBulkDecodeSupport"/> instance for bulk numeric value decode. The
    /// returned instance uses SIMD when available (Panama Vector API), falling back to a scalar loop
    /// otherwise.
    /// </summary>
    public abstract IDocValuesBulkDecodeSupport GetDocValuesBulkDecodeSupport();
    private static readonly Logger LOG = Logger.GetLogger(typeof(VectorizationProvider).GetName());
    // visible for tests
    internal static VectorizationProvider Lookup(bool testMode)
    {
        return Vector.IsHardwareAccelerated ? new SimdVectorizationProvider() : new DefaultVectorizationProvider();
        /*
                int runtimeVersion = System.Environment.Version.Major;
                if (Asserts.Enabled && !(runtimeVersion >= 25))
                    throw new InvalidOperationException("runtimeVersion>=25");
                if (runtimeVersion <= UPPER_JAVA_FEATURE_VERSION)
                {
                    // only use vector module with Hotspot VM
                    if (!Constants.IS_HOTSPOT_VM)
                    {
                        LOG.Warning("Java runtime is not using Hotspot VM; Java vector incubator API can't be enabled.");
                        return new DefaultVectorizationProvider();
                    }

                    // is the incubator module present and readable (JVM providers may to exclude them or it is
                    // build with jlink)
                    var vectorMod = LookupVectorModule();
                    if (vectorMod.IsEmpty())
                    {
                        LOG.Warning("Java vector incubator module is not readable. For optimal vector performance, pass '--add-modules jdk.incubator.vector' to enable Vector API.");
                        return new DefaultVectorizationProvider();
                    }

                    vectorMod.IfPresent(typeof(VectorizationProvider).GetModule().AddReads());
                    // check for testMode and otherwise fallback to default if slowness could happen
                    if (!testMode)
                    {
                        if (TESTS_VECTOR_SIZE.IsPresent())
                        {
                            LOG.Warning("Vector bitsize enforcement; using default vectorization provider outside of testMode");
                            return new DefaultVectorizationProvider();
                        }

                        if (Constants.IS_CLIENT_VM)
                        {
                            LOG.Warning("C2 compiler is disabled; Java vector incubator API can't be enabled");
                            return new DefaultVectorizationProvider();
                        }
                    }

                    if (Constants.NATIVE_DOT_PRODUCT_ENABLED)
                    {
                        return Lookup("NativeVectorizationProvider");
                    }

                    return Lookup("PanamaVectorizationProvider");
                }
                else
                {
                    LOG.Warning("You are running with unsupported Java " + runtimeVersion + ". To make full use of the Vector API, please update Apache Lucene.");
                }

                return new DefaultVectorizationProvider();*/
    }

    private static VectorizationProvider Lookup(string className)
    {
        try
        {
            //// we use method handles with lookup, so we do not need to deal with setAccessible as we
            //// have private access through the lookup:
            //var lookup = MethodHandles.Lookup();
            //var cls = lookup.FindClass("Lucene.internal.vectorization." + className);
            //var constr = lookup.FindConstructor(cls, MethodType.MethodType(typeof(void)));
            //try
            //{
            //    return (VectorizationProvider)(constr.Invoke());
            //}
            //catch (NotSupportedException uoe)
            //{
            // not supported because preferred vector size too small or similar
            //LOG.Warning("Java vector incubator API was not enabled. " + uoe.GetMessage());
            return new DefaultVectorizationProvider();
            //}
            //catch (Exception e)
            //{
            //    throw;
            //}
            //catch (Exception e)
            //{
            //    throw;
            //}
            //catch (Exception th)
            //{
            //    throw new InvalidOperationException(nameof(Exception) , th);
            //}
        }
        catch (NoSuchMethodException e)
        {
            throw new LinkageError(className + " is missing correctly typed constructor", e);
        }
        catch (MemberAccessException e)
        {
            throw new LinkageError(className + " is missing correctly typed constructor", e);
        }
        catch (ClassNotFoundException cnfe)
        {
            throw new LinkageError(className + " is missing in Lucene JAR file", cnfe);
        }
    }

    /// <summary>
    /// Looks up the vector module from Lucene's <see cref="ModuleLayer"/> or the root layer (if unnamed).
    /// </summary>
    private static Optional<Module> LookupVectorModule()
    {
        return Optional<ModuleLayer>.OfNullable(typeof(VectorizationProvider).GetModule().GetLayer()).OrElse(ModuleLayer.Boot()).FindModule("jdk.incubator.vector");
    }

    // add all possible callers here as FQCN:
    private static readonly HashSet<string> VALID_CALLERS = Set.Of("Lucene.Codecs.Hnsw.FlatVectorScorerUtil", "Lucene.Util.VectorUtil", "Lucene.Codecs.Lucene104.Lucene104PostingsReader", "Lucene.Codecs.Lucene104.PostingIndexInput", "Lucene.Codecs.Lucene90.Lucene90DocValuesProducer", "Lucene.Tests.Util.TestSysoutsLimits");
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void EnsureCaller()
    {
        var trace = new StackTrace();
        bool validCaller = trace.GetFrames().Skip(2).Take(1).Any(f => VALID_CALLERS.Contains(f.GetMethod().DeclaringType.FullName));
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

        internal static readonly VectorizationProvider INSTANCE = Lookup(false);
    }
}
