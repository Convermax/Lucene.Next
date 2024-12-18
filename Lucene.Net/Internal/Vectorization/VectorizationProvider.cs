using Lucene.Codecs.Hnsw;
using Lucene.Store;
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
using System.Diagnostics;

namespace Lucene.Internal.Vectorization;
public abstract class VectorizationProvider
{
    internal static readonly OptionalInt TESTS_VECTOR_SIZE;
    internal static readonly int UPPER_JAVA_FEATURE_VERSION = GetUpperJavaFeatureVersion();
    static VectorizationProvider()
    {
        var vs = OptionalInt.Empty();
        try
        {
            vs = Stream<string>.OfNullable(DummySystem.GetProperty("tests.vectorsize")).Filter(v=>!Set.Of("", "default").Contains(v)).MapToInt(int.Parse).FindAny();
        }
        catch (SecurityException _)
        {
        }

        TESTS_VECTOR_SIZE = vs;
    }

    private static readonly string UPPER_JAVA_FEATURE_VERSION_SYSPROP = "org.apache.lucene.vectorization.upperJavaFeatureVersion";
    private static readonly int DEFAULT_UPPER_JAVA_FEATURE_VERSION = 26;
    private static int GetUpperJavaFeatureVersion()
    {
        int runtimeVersion = DEFAULT_UPPER_JAVA_FEATURE_VERSION;
        try
        {
            string str = System.GetProperty(UPPER_JAVA_FEATURE_VERSION_SYSPROP);
            if (str != null)
            {
                runtimeVersion = Math.Max(int.Parse(str), runtimeVersion);
            }
        }
        catch (NumberFormatException _)
        {
            Logger.GetLogger(typeof(VectorizationProvider).GetName()).Warning("Cannot read sysprop " + UPPER_JAVA_FEATURE_VERSION_SYSPROP + ", so the default value will be used.");
        }
        catch (SecurityException _)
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
    public static VectorizationProvider GetInstance()
    {
        EnsureCaller();
        return Objects.RequireNonNull(Holder.INSTANCE, "call to getInstance() from subclass of VectorizationProvider");
    }

    internal VectorizationProvider()
    {
    }

    /// <summary>
    /// Returns a singleton (stateless) {@link VectorUtilSupport} to support SIMD usage in {@link
    /// VectorUtil}.
    /// </summary>
    public abstract VectorUtilSupport GetVectorUtilSupport();
    /// <summary>
    /// Returns a FlatVectorsScorer that supports the Lucene99 format.
    /// </summary>
    public abstract FlatVectorsScorer GetLucene99FlatVectorsScorer();
    /// <summary>
    /// Returns a FlatVectorsScorer that supports the Lucene99 format.
    /// </summary>
    public abstract FlatVectorsScorer GetLucene99ScalarQuantizedVectorsScorer();
    /// <summary>
    /// Create a new {@link PostingDecodingUtil} for the given {@link IndexInput}.
    /// </summary>
    public abstract PostingDecodingUtil NewPostingDecodingUtil(IndexInput input);
    /// <summary>
    /// Returns a {@link DocValuesRangeSupport} instance for bulk numeric range evaluation. The
    /// returned instance uses SIMD when available (Panama Vector API), falling back to a scalar loop
    /// otherwise.
    /// </summary>
    public abstract DocValuesRangeSupport GetDocValuesRangeSupport();
    /// <summary>
    /// Returns a {@link DocValuesBulkDecodeSupport} instance for bulk numeric value decode. The
    /// returned instance uses SIMD when available (Panama Vector API), falling back to a scalar loop
    /// otherwise.
    /// </summary>
    public abstract DocValuesBulkDecodeSupport GetDocValuesBulkDecodeSupport();
    private static readonly Logger LOG = Logger.GetLogger(typeof(VectorizationProvider).GetName());
    // visible for tests
    internal static VectorizationProvider Lookup(bool testMode)
    {
        int runtimeVersion = System.Environment.Version.Major;
        if (!(runtimeVersion >= 21))
            Debug.Fail("runtimeVersion>=21");
        if (runtimeVersion <= UPPER_JAVA_FEATURE_VERSION)
        {
            // only use vector module with Hotspot VM
            if (!Constants.IS_HOTSPOT_VM)
            {
                LOG.Warning("Java runtime is not using Hotspot VM; Java vector incubator API can't be enabled.");
                return new DefaultVectorizationProvider();
            }

            // don't use vector module with JVMCI (it does not work)
            if (Constants.IS_JVMCI_VM)
            {
                LOG.Warning("Java runtime is using JVMCI Compiler; Java vector incubator API can't be enabled.");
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

        return new DefaultVectorizationProvider();
    }

    private static VectorizationProvider Lookup(string className)
    {
        try
        {
            // we use method handles with lookup, so we do not need to deal with setAccessible as we
            // have private access through the lookup:
            var lookup = MethodHandles.Lookup();
            var cls = lookup.FindClass("org.apache.lucene.internal.vectorization." + className);
            var constr = lookup.FindConstructor(cls, MethodType.MethodType(typeof(void)));
            try
            {
                return (VectorizationProvider)(constr.Invoke());
            }
            catch (NotSupportedException uoe)
            {
                // not supported because preferred vector size too small or similar
                LOG.Warning("Java vector incubator API was not enabled. " + uoe.GetMessage());
                return new DefaultVectorizationProvider();
            }
            catch (Exception e)
            {
                throw e;
            }
            catch (Exception e)
            {
                throw e;
            }
            catch (Exception th)
            {
                throw new InvalidOperationException(th);
            }
        }
        catch (NoSuchMethodException e)
        {
            throw new LinkageError(className + " is missing correctly typed constructor", e);
        }
        catch (IllegalAccessException e)
        {
            throw new LinkageError(className + " is missing correctly typed constructor", e);
        }
        catch (ClassNotFoundException cnfe)
        {
            throw new LinkageError(className + " is missing in Lucene JAR file", cnfe);
        }
    }

    /// <summary>
    /// Looks up the vector module from Lucene's {@link ModuleLayer} or the root layer (if unnamed).
    /// </summary>
    private static Optional<Module> LookupVectorModule()
    {
        return Optional<ModuleLayer>.OfNullable(typeof(VectorizationProvider).GetModule().GetLayer()).OrElse(ModuleLayer.Boot()).FindModule("jdk.incubator.vector");
    }

    // add all possible callers here as FQCN:
    private static readonly HashSet<string> VALID_CALLERS = Set.Of("org.apache.lucene.benchmark.jmh.VectorUtilBenchmark", "org.apache.lucene.codecs.hnsw.FlatVectorScorerUtil", "org.apache.lucene.util.VectorUtil", "org.apache.lucene.codecs.lucene104.Lucene104PostingsReader", "org.apache.lucene.codecs.lucene104.PostingIndexInput", "org.apache.lucene.codecs.lucene90.Lucene90DocValuesProducer", "org.apache.lucene.tests.util.TestSysoutsLimits");
    private static readonly StackWalker STACKWALKER = StackWalker.GetInstance(Set.Of(Option.DROP_METHOD_INFO), 3);
    private static void EnsureCaller()
    {
        bool validCaller = STACKWALKER.Walk(((s) => s.Skip(2).Limit(1).Map(StackFrame.GetClassName()).AnyMatch(VALID_CALLERS.Contains())));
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