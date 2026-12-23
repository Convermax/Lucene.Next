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
using System.Globalization;

namespace Lucene.Internal.Vectorization;
public abstract class VectorizationProvider
{
    internal static readonly Optional<int> TESTS_VECTOR_SIZE;
    internal static readonly bool TESTS_FORCE_INTEGER_VECTORS;
    static VectorizationProvider()
    {
        var vs = Optional<int>.Empty();
        try
        {
            vs = Stream<string>.OfNullable(DummySystem.GetProperty("tests.vectorsize")).Filter(v=>!Set.Of("", "default").Contains(v)).MapToInt(int.Parse).FindAny();
        }
        catch (SecurityException _)
        {
        }

        TESTS_VECTOR_SIZE = vs;
    }

    private static readonly string UPPER_JAVA_FEATURE_VERSION_SYSPROP = "Lucene.vectorization.upperJavaFeatureVersion";
    private static readonly int DEFAULT_UPPER_JAVA_FEATURE_VERSION = 26;
    private static int GetUpperJavaFeatureVersion()
    {
        int runtimeVersion = DEFAULT_UPPER_JAVA_FEATURE_VERSION;
        try
        {
            string str = DummySystem.GetProperty(UPPER_JAVA_FEATURE_VERSION_SYSPROP);
            if (str != null)
            {
                runtimeVersion = Math.Max(int.Parse(str, CultureInfo.InvariantCulture), runtimeVersion);
            }
        }
        catch (Exception e) when (e is FormatException or OverflowException)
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
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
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
        return Vector.IsHardwareAccelerated ? new SimdVectorizationProvider() : new DefaultVectorizationProvider();
/*
        int runtimeVersion = System.Environment.Version.Major;
        if (!(runtimeVersion >= 21))
            throw new InvalidOperationException("runtimeVersion>=21");
        if (runtimeVersion <= UPPER_JAVA_FEATURE_VERSION)
        {
            // only use vector module with Hotspot VM
            if (!Constants.IS_HOTSPOT_VM)
            {
                LOG.Warning("Java runtime is not using Hotspot VM; Java vector incubator API can't be enabled.");
                return new DefaultVectorizationProvider();
            }

            // don't use vector module with JVMCI (it does not work)
            if (Constants.IS_JVMCI_VM && Runtime.Version().Feature() < 25)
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
    /// Looks up the vector module from Lucene's {@link ModuleLayer} or the root layer (if unnamed).
    /// </summary>
    private static Optional<Module> LookupVectorModule()
    {
        return Optional<ModuleLayer>.OfNullable(typeof(VectorizationProvider).GetModule().GetLayer()).OrElse(ModuleLayer.Boot()).FindModule("jdk.incubator.vector");
    }

    // add all possible callers here as FQCN:
    private static readonly HashSet<string> VALID_CALLERS = Set.Of("Lucene.Codecs.Hnsw.FlatVectorScorerUtil", "Lucene.Util.VectorUtil", "Lucene.Codecs.Lucene104.Lucene104PostingsReader", "Lucene.Codecs.Lucene104.PostingIndexInput", "Lucene.Codecs.Lucene90.Lucene90DocValuesProducer", "Lucene.Tests.Util.TestSysoutsLimits");
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void EnsureCaller()
    {
        var trace = new System.Diagnostics.StackTrace();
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