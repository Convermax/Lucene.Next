using Lucene.Util;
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

namespace Lucene.Internal.Vectorization;

/// <summary>
/// <para>
/// VectorUtilSupport implementation that uses native bindings for optimized vector operations(using
/// Foreign Function and Memory API (FFM)) if available(optional) or else fallback to
/// PanamaVectorUtil implementations.
/// </para>
/// <para>
/// This class provides access to native C implementations of dot product operations from the
/// loaded shared/dynamic library(.so|.dylib|.dll) which is generated from C code and linked at
/// runtime. The native library contains multiple optimized implementations:
/// </para>
/// <para>
/// PanamaVectorUtilSupport#dotProduct use this Native C implementation for dot product
/// calculation if system property <b>lucene.useNativeDotProduct=true</b> is passed it always tries
/// to ensure binary is provided and required methods are implemented
/// </para>
/// <para>
/// It Uses <c>Linker.Option.critical(true)</c> for optimal performance by eliminating the
/// overhead of ensuring MemorySegments are allocated off-heap before native calls.
/// </para>
/// <para>
/// The native functions are looked up by their name prefixed with <c>SYMBOL_PREFIX</c>, only
/// in libraries loaded by this class's class loader. Their signatures are declared in <c>lucene/misc/src/c/dotProduct.h</c>: where a function takes a single length argument, it is the
/// element count of its first array argument.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
internal sealed class NativeVectorUtilSupport : IVectorUtilSupport
{
    private readonly IVectorUtilSupport delegateVectorUtilSupport;
    public static readonly AddressLayout POINTER = ValueLayout.ADDRESS;
    private static readonly Linker LINKER = Linker.NativeLinker();
    private static readonly SymbolLookup SYMBOL_LOOKUP;
    private static bool isLibraryLoaded;
    // TODO: Make this dynamic?
    public static readonly string NATIVE_VECTOR_LIBRARY_NAME = "dotProduct";
    public NativeVectorUtilSupport(IVectorUtilSupport vectorUtilSupport)
    {
        this.delegateVectorUtilSupport = vectorUtilSupport;
    }

    static NativeVectorUtilSupport()
    {
        try
        {
            // Attempt to load the library
            System.LoadLibrary(NATIVE_VECTOR_LIBRARY_NAME);
            // If successful, set the flag to true
            isLibraryLoaded = true;
        }
        catch (UnsatisfiedLinkError e)
        {
            // If the library loading fails, set the flag to false
            isLibraryLoaded = false;
            Logger.GetLogger(typeof(NativeVectorUtilSupport).GetName()).Warning("No native library" + NATIVE_VECTOR_LIBRARY_NAME + " found : " + e.GetMessage());
        }
    }

    // Function descriptors
    // (POINTER, POINTER, INT) -> INT
    private static readonly FunctionDescriptor twoPointerIntToInt = FunctionDescriptor.Of(JAVA_INT, POINTER, POINTER, JAVA_INT);
    // (POINTER, POINTER, INT) -> LONG
    private static readonly FunctionDescriptor twoPointerIntToLong = FunctionDescriptor.Of(JAVA_LONG, POINTER, POINTER, JAVA_INT);
    // (POINTER, POINTER, INT) -> FLOAT
    private static readonly FunctionDescriptor twoPointerIntToFloat = FunctionDescriptor.Of(JAVA_FLOAT, POINTER, POINTER, JAVA_INT);
    // (POINTER, POINTER, FLOAT, FLOAT, FLOAT, FLOAT, INT) -> FLOAT
    private static readonly FunctionDescriptor minMaxScalarQuantizeDesc = FunctionDescriptor.Of(JAVA_FLOAT, POINTER, POINTER, JAVA_FLOAT, JAVA_FLOAT, JAVA_FLOAT, JAVA_FLOAT, JAVA_INT);
    // (POINTER, FLOAT, FLOAT, FLOAT, FLOAT, FLOAT, FLOAT, INT) -> FLOAT
    private static readonly FunctionDescriptor recalculateOffsetDesc = FunctionDescriptor.Of(JAVA_FLOAT, POINTER, JAVA_FLOAT, JAVA_FLOAT, JAVA_FLOAT, JAVA_FLOAT, JAVA_FLOAT, JAVA_FLOAT, JAVA_INT);
    // (POINTER, POINTER, DOUBLE, INT) -> INT
    private static readonly FunctionDescriptor filterByScoreDesc = FunctionDescriptor.Of(JAVA_INT, POINTER, POINTER, JAVA_DOUBLE, JAVA_INT);
    // (POINTER, BYTE, INT) -> POINTER
    private static readonly FunctionDescriptor l2normalizeDesc = FunctionDescriptor.Of(POINTER, POINTER, JAVA_BYTE, JAVA_INT);
    // (POINTER, INT) -> void
    private static readonly FunctionDescriptor expand8Desc = FunctionDescriptor.OfVoid(POINTER, JAVA_INT);
    // (POINTER, INT, INT, INT) -> INT
    private static readonly FunctionDescriptor findNextGEQDesc = FunctionDescriptor.Of(JAVA_INT, POINTER, JAVA_INT, JAVA_INT, JAVA_INT);
    // Method handles
    private static readonly MethodHandle dotProduct $MH ; private static readonly MethodHandle squareDistance $MH ; private static readonly MethodHandle cosine $MH ; private static readonly MethodHandle dotProductFloat $MH ; private static readonly MethodHandle squareDistanceFloat $MH ; private static readonly MethodHandle cosineFloat $MH ; private static readonly MethodHandle int4SquareDistance $MH ; private static readonly MethodHandle int4SquareDistanceSinglePacked $MH ; private static readonly MethodHandle int4SquareDistanceBothPacked $MH ; private static readonly MethodHandle uint8SquareDistance $MH ; private static readonly MethodHandle uint8DotProduct $MH ; private static readonly MethodHandle int4DotProduct $MH ; private static readonly MethodHandle int4DotProductSinglePacked $MH ; private static readonly MethodHandle int4DotProductBothPacked $MH ; private static readonly MethodHandle int4BitDotProduct $MH ; private static readonly MethodHandle int4DibitDotProduct $MH ; private static readonly MethodHandle minMaxScalarQuantize $MH ; private static readonly MethodHandle recalculateScalarQuantizationOffset $MH ; private static readonly MethodHandle filterByScore $MH ; private static readonly MethodHandle l2normalize $MH ; private static readonly MethodHandle expand8 $MH ; private static readonly MethodHandle findNextGEQ $MH ; public static bool IsLibraryLoaded()
    {
        return isLibraryLoaded;
    }

    static NativeVectorUtilSupport()
    {
        if (isLibraryLoaded)
        {
            SymbolLookup loaderLookup = SymbolLookup.LoaderLookup();
            SYMBOL_LOOKUP = ((name) => loaderLookup.Find(name).Or((() => LINKER.DefaultLookup().Find(name))));
            // Each method handle with a unique native method name
            dotProduct $
            MH = GetMethodHandle("dotProduct", twoPointerIntToInt);
            squareDistance $
            MH = GetMethodHandle("squareDistance", twoPointerIntToInt);
            cosine $
            MH = GetMethodHandle("cosine", twoPointerIntToInt);
            dotProductFloat $
            MH = GetMethodHandle("dotProductFloat", twoPointerIntToFloat);
            squareDistanceFloat $
            MH = GetMethodHandle("squareDistanceFloat", twoPointerIntToFloat);
            cosineFloat $
            MH = GetMethodHandle("cosineFloat", twoPointerIntToFloat);
            int4SquareDistance $
            MH = GetMethodHandle("int4SquareDistance", twoPointerIntToInt);
            int4SquareDistanceSinglePacked $
            MH = GetMethodHandle("int4SquareDistanceSinglePacked", twoPointerIntToInt);
            int4SquareDistanceBothPacked $
            MH = GetMethodHandle("int4SquareDistanceBothPacked", twoPointerIntToInt);
            uint8SquareDistance $
            MH = GetMethodHandle("uint8SquareDistance", twoPointerIntToInt);
            uint8DotProduct $
            MH = GetMethodHandle("uint8DotProduct", twoPointerIntToInt);
            int4DotProduct $
            MH = GetMethodHandle("int4DotProduct", twoPointerIntToInt);
            int4DotProductSinglePacked $
            MH = GetMethodHandle("int4DotProductSinglePacked", twoPointerIntToInt);
            int4DotProductBothPacked $
            MH = GetMethodHandle("int4DotProductBothPacked", twoPointerIntToInt);
            int4BitDotProduct $
            MH = GetMethodHandle("int4BitDotProduct", twoPointerIntToLong);
            int4DibitDotProduct $
            MH = GetMethodHandle("int4DibitDotProduct", twoPointerIntToLong);
            minMaxScalarQuantize $
            MH = GetMethodHandle("minMaxScalarQuantize", minMaxScalarQuantizeDesc);
            recalculateScalarQuantizationOffset $
            MH = GetMethodHandle("recalculateScalarQuantizationOffset", recalculateOffsetDesc);
            filterByScore $
            MH = GetMethodHandle("filterByScore", filterByScoreDesc);
            l2normalize $
            MH = GetMethodHandle("l2normalize", l2normalizeDesc);
            expand8 $
            MH = GetMethodHandle("expand8", expand8Desc);
            findNextGEQ $
            MH = GetMethodHandle("findNextGEQ", findNextGEQDesc);
        }
        else if (Constants.NATIVE_DOT_PRODUCT_ENABLED)
        {
            throw new Exception("Native library dotProduct missing!");
        }
        else
        {
            SYMBOL_LOOKUP = null;
            dotProduct $
            MH = null;
            squareDistance $
            MH = null;
            cosine $
            MH = null;
            dotProductFloat $
            MH = null;
            squareDistanceFloat $
            MH = null;
            cosineFloat $
            MH = null;
            int4SquareDistance $
            MH = null;
            int4SquareDistanceSinglePacked $
            MH = null;
            int4SquareDistanceBothPacked $
            MH = null;
            uint8SquareDistance $
            MH = null;
            uint8DotProduct $
            MH = null;
            int4DotProduct $
            MH = null;
            int4DotProductSinglePacked $
            MH = null;
            int4DotProductBothPacked $
            MH = null;
            int4BitDotProduct $
            MH = null;
            int4DibitDotProduct $
            MH = null;
            minMaxScalarQuantize $
            MH = null;
            recalculateScalarQuantizationOffset $
            MH = null;
            filterByScore $
            MH = null;
            l2normalize $
            MH = null;
            expand8 $
            MH = null;
            findNextGEQ $
            MH = null;
        }
    }

    private static MethodHandle GetMethodHandle(string methodName, FunctionDescriptor descriptor)
    {
        MethodHandle mh = SYMBOL_LOOKUP.Find(methodName).Map(((addr) => LINKER.DowncallHandle(addr, descriptor, Linker.Option.Critical(true)))).OrElse(null);
        if (mh == null && Constants.NATIVE_STRICT_MODE)
        {
            throw new Exception("C code for " + methodName + " was not linked!");
        }

        return mh;
    }

    // Reusable invoke helpers for signatures used multiple times
    private static int InvokeIntMethodHandle(MethodHandle mh, MemorySegment a, MemorySegment b)
    {
        try
        {
            return (int)(mh.InvokeExact(a, b, (int)(a.ByteSize())));
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("should not reach here", ex);
        }
    }

    private static long InvokeLongMethodHandle(MethodHandle mh, MemorySegment a, MemorySegment b)
    {
        try
        {
            return (long)(mh.InvokeExact(a, b, (int)(a.ByteSize())));
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("should not reach here", ex);
        }
    }

    private static float InvokeFloatMethodHandle(MethodHandle mh, MemorySegment a, MemorySegment b)
    {
        try
        {
            return (float)(mh.InvokeExact(a, b, (int)(a.ByteSize())));
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("should not reach here", ex);
        }
    }

    private static T InvokeOrDelegate<T>(MethodHandle mh, Func<T> @delegate, params object[] args)
    {
        if (mh != null)
        {
            try
            {
                // TODO: This is slow and we should avoid dynamic invocations and improve the test coverage
                // (https://github.com/apache/lucene/issues/15840)
                return (T)(mh.InvokeWithArguments(args));
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("should not reach here", ex);
            }
        }

        return @delegate.Get();
    }

    public static float Cosine(byte[] a, MemorySegment b)
    {
        return (cosine $
        MH != null ) ?
        Cosine(MemorySegment.OfArray(a), b) :
        PanamaVectorUtilSupport.Cosine(a, b);
    }

    public static float Cosine(MemorySegment a, MemorySegment b)
    {
        return (cosine $
        MH != null ) ?
        InvokeIntMethodHandle(cosine $MH, a, b) :
        PanamaVectorUtilSupport.Cosine(a, b);
    }

    public static int DotProduct(byte[] a, MemorySegment b)
    {
        return (dotProduct $
        MH != null ) ?
        DotProduct(MemorySegment.OfArray(a), b) :
        PanamaVectorUtilSupport.DotProduct(a, b);
    }

    public static int DotProduct(MemorySegment a, MemorySegment b)
    {
        return (dotProduct $
        MH != null ) ?
        InvokeIntMethodHandle(dotProduct $MH, a, b) :
        PanamaVectorUtilSupport.DotProduct(a, b);
    }

    public static int SquareDistance(byte[] a, MemorySegment b)
    {
        return (squareDistance $
        MH != null ) ?
        SquareDistance(MemorySegment.OfArray(a), b) :
        PanamaVectorUtilSupport.SquareDistance(a, b);
    }

    public static int SquareDistance(MemorySegment a, MemorySegment b)
    {
        return (squareDistance $
        MH != null ) ?
        InvokeIntMethodHandle(squareDistance $MH, a, b) :
        PanamaVectorUtilSupport.SquareDistance(a, b);
    }

    public static int Int4SquareDistance(byte[] a, MemorySegment b)
    {
        return (int4SquareDistance $
        MH != null ) ?
        Int4SquareDistance(MemorySegment.OfArray(a), b) :
        PanamaVectorUtilSupport.Int4SquareDistance(a, b);
    }

    public static int Int4SquareDistance(MemorySegment a, MemorySegment b)
    {
        return (int4SquareDistance $
        MH != null ) ?
        InvokeIntMethodHandle(int4SquareDistance $MH, a, b) :
        PanamaVectorUtilSupport.Int4SquareDistance(a, b);
    }

    public static int Int4SquareDistanceSinglePacked(byte[] a, MemorySegment b)
    {
        return (int4SquareDistanceSinglePacked $
        MH != null ) ?
        InvokeIntMethodHandle(int4SquareDistanceSinglePacked $MH, MemorySegment.OfArray(a), b) :
        PanamaVectorUtilSupport.Int4SquareDistanceSinglePacked(a, b);
    }

    public static int Uint8SquareDistance(byte[] a, MemorySegment b)
    {
        return (uint8SquareDistance $
        MH != null ) ?
        Uint8SquareDistance(MemorySegment.OfArray(a), b) :
        PanamaVectorUtilSupport.Uint8SquareDistance(a, b);
    }

    public static int Uint8SquareDistance(MemorySegment a, MemorySegment b)
    {
        return (uint8SquareDistance $
        MH != null ) ?
        InvokeIntMethodHandle(uint8SquareDistance $MH, a, b) :
        PanamaVectorUtilSupport.Uint8SquareDistance(a, b);
    }

    public static int Uint8DotProduct(byte[] a, MemorySegment b)
    {
        return (uint8DotProduct $
        MH != null ) ?
        Uint8DotProduct(MemorySegment.OfArray(a), b) :
        PanamaVectorUtilSupport.Uint8DotProduct(a, b);
    }

    public static int Uint8DotProduct(MemorySegment a, MemorySegment b)
    {
        return (uint8DotProduct $
        MH != null ) ?
        InvokeIntMethodHandle(uint8DotProduct $MH, a, b) :
        PanamaVectorUtilSupport.Uint8DotProduct(a, b);
    }

    public static int Int4DotProduct(byte[] a, MemorySegment b)
    {
        return (int4DotProduct $
        MH != null ) ?
        Int4DotProduct(MemorySegment.OfArray(a), b) :
        PanamaVectorUtilSupport.Int4DotProduct(a, b);
    }

    public static int Int4DotProduct(MemorySegment a, MemorySegment b)
    {
        return (int4DotProduct $
        MH != null ) ?
        InvokeIntMethodHandle(int4DotProduct $MH, a, b) :
        PanamaVectorUtilSupport.Int4DotProduct(a, b);
    }

    public static int Int4DotProductSinglePacked(byte[] unpacked, MemorySegment packed)
    {
        return (int4DotProductSinglePacked $
        MH != null ) ?
        InvokeIntMethodHandle(int4DotProductSinglePacked $MH, MemorySegment.OfArray(unpacked), packed) :
        PanamaVectorUtilSupport.Int4DotProductSinglePacked(unpacked, packed);
    }

    public static int Int4SquareDistanceBothPacked(MemorySegment a, MemorySegment b)
    {
        return (int4SquareDistanceBothPacked $
        MH != null ) ?
        InvokeIntMethodHandle(int4SquareDistanceBothPacked $MH, a, b) :
        PanamaVectorUtilSupport.Int4SquareDistanceBothPacked(a, b);
    }

    public static int Int4DotProductBothPacked(MemorySegment a, MemorySegment b)
    {
        return (int4DotProductBothPacked $
        MH != null ) ?
        InvokeIntMethodHandle(int4DotProductBothPacked $MH, a, b) :
        PanamaVectorUtilSupport.Int4DotProductBothPacked(a, b);
    }

    public float DotProduct(float[] a, float[] b)
    {
        return (dotProductFloat $
        MH != null ) ?
        InvokeFloatMethodHandle(dotProductFloat $MH, MemorySegment.OfArray(a), MemorySegment.OfArray(b)) :
        delegateVectorUtilSupport.DotProduct(a, b);
    }

    public float Cosine(float[] v1, float[] v2)
    {
        return (cosineFloat $
        MH != null ) ?
        InvokeFloatMethodHandle(cosineFloat $MH, MemorySegment.OfArray(v1), MemorySegment.OfArray(v2)) :
        delegateVectorUtilSupport.Cosine(v1, v2);
    }

    public float SquareDistance(float[] a, float[] b)
    {
        return (squareDistanceFloat $
        MH != null ) ?
        InvokeFloatMethodHandle(squareDistanceFloat $MH, MemorySegment.OfArray(a), MemorySegment.OfArray(b)) :
        delegateVectorUtilSupport.SquareDistance(a, b);
    }

    public int DotProduct(byte[] a, byte[] b)
    {
        return (dotProduct $
        MH != null ) ?
        DotProduct(MemorySegment.OfArray(a), MemorySegment.OfArray(b)) :
        delegateVectorUtilSupport.DotProduct(a, b);
    }

    public int Int4DotProduct(byte[] a, byte[] b)
    {
        return (int4DotProduct $
        MH != null ) ?
        Int4DotProduct(MemorySegment.OfArray(a), MemorySegment.OfArray(b)) :
        delegateVectorUtilSupport.Int4DotProduct(a, b);
    }

    public int Int4DotProductSinglePacked(byte[] unpacked, byte[] packed)
    {
        return int4DotProductSinglePacked $
        MH != null ? Int4DotProductSinglePacked(unpacked, MemorySegment.OfArray(packed)) : delegateVectorUtilSupport.Int4DotProductSinglePacked(unpacked, packed);
    }

    public int Int4DotProductBothPacked(byte[] a, byte[] b)
    {
        return (int4DotProductBothPacked $
        MH != null ) ?
        Int4DotProductBothPacked(MemorySegment.OfArray(a), MemorySegment.OfArray(b)) :
        delegateVectorUtilSupport.Int4DotProductBothPacked(a, b);
    }

    public int Uint8DotProduct(byte[] a, byte[] b)
    {
        return (uint8DotProduct $
        MH != null ) ?
        Uint8DotProduct(MemorySegment.OfArray(a), MemorySegment.OfArray(b)) :
        delegateVectorUtilSupport.Uint8DotProduct(a, b);
    }

    public float Cosine(byte[] a, byte[] b)
    {
        return (cosine $
        MH != null ) ?
        Cosine(MemorySegment.OfArray(a), MemorySegment.OfArray(b)) :
        delegateVectorUtilSupport.Cosine(a, b);
    }

    public int SquareDistance(byte[] a, byte[] b)
    {
        return (squareDistance $
        MH != null ) ?
        SquareDistance(MemorySegment.OfArray(a), MemorySegment.OfArray(b)) :
        delegateVectorUtilSupport.SquareDistance(a, b);
    }

    public int Int4SquareDistance(byte[] a, byte[] b)
    {
        return (int4SquareDistance $
        MH != null ) ?
        Int4SquareDistance(MemorySegment.OfArray(a), MemorySegment.OfArray(b)) :
        delegateVectorUtilSupport.Int4SquareDistance(a, b);
    }

    public int Int4SquareDistanceSinglePacked(byte[] unpacked, byte[] packed)
    {
        return (int4SquareDistanceSinglePacked $
        MH != null ) ?
        Int4SquareDistanceSinglePacked(unpacked, MemorySegment.OfArray(packed)) :
        delegateVectorUtilSupport.Int4SquareDistanceSinglePacked(unpacked, packed);
    }

    public int Int4SquareDistanceBothPacked(byte[] a, byte[] b)
    {
        return (int4SquareDistanceBothPacked $
        MH != null ) ?
        Int4SquareDistanceBothPacked(MemorySegment.OfArray(a), MemorySegment.OfArray(b)) :
        delegateVectorUtilSupport.Int4SquareDistanceBothPacked(a, b);
    }

    public int Uint8SquareDistance(byte[] a, byte[] b)
    {
        return (uint8SquareDistance $
        MH != null ) ?
        Uint8SquareDistance(MemorySegment.OfArray(a), MemorySegment.OfArray(b)) :
        delegateVectorUtilSupport.Uint8SquareDistance(a, b);
    }

    public long Int4BitDotProduct(byte[] int4Quantized, byte[] binaryQuantized)
    {
        if (int4BitDotProduct $
        MH != null )
        {
            return InvokeLongMethodHandle(int4BitDotProduct $MH, MemorySegment.OfArray(int4Quantized), MemorySegment.OfArray(binaryQuantized));
        }

        return delegateVectorUtilSupport.Int4BitDotProduct(int4Quantized, binaryQuantized);
    }

    public long Int4DibitDotProduct(byte[] int4Quantized, byte[] dibitQuantized)
    {
        if (int4DibitDotProduct $
        MH != null )
        {
            return InvokeLongMethodHandle(int4DibitDotProduct $MH, MemorySegment.OfArray(int4Quantized), MemorySegment.OfArray(dibitQuantized));
        }

        return delegateVectorUtilSupport.Int4DibitDotProduct(int4Quantized, dibitQuantized);
    }

    public int FindNextGEQ(int[] buffer, int target, int from, int to)
    {
        return InvokeOrDelegate(findNextGEQ $MH, (() => delegateVectorUtilSupport.FindNextGEQ(buffer, target, from, to)), MemorySegment.OfArray(buffer), target, from, to);
    }

    public float MinMaxScalarQuantize(float[] vector, byte[] dest, float scale, float alpha, float minQuantile, float maxQuantile)
    {
        return InvokeOrDelegate(minMaxScalarQuantize $MH, (() => delegateVectorUtilSupport.MinMaxScalarQuantize(vector, dest, scale, alpha, minQuantile, maxQuantile)), MemorySegment.OfArray(vector), MemorySegment.OfArray(dest), scale, alpha, minQuantile, maxQuantile, vector.Length);
    }

    public float RecalculateScalarQuantizationOffset(byte[] vector, float oldAlpha, float oldMinQuantile, float scale, float alpha, float minQuantile, float maxQuantile)
    {
        return InvokeOrDelegate(recalculateScalarQuantizationOffset $MH, (() => delegateVectorUtilSupport.RecalculateScalarQuantizationOffset(vector, oldAlpha, oldMinQuantile, scale, alpha, minQuantile, maxQuantile)), MemorySegment.OfArray(vector), oldAlpha, oldMinQuantile, scale, alpha, minQuantile, maxQuantile, vector.Length);
    }

    public int FilterByScore(int[] docBuffer, double[] scoreBuffer, double minScoreInclusive, int upTo)
    {
        return InvokeOrDelegate(filterByScore $MH, (() => delegateVectorUtilSupport.FilterByScore(docBuffer, scoreBuffer, minScoreInclusive, upTo)), MemorySegment.OfArray(docBuffer), MemorySegment.OfArray(scoreBuffer), minScoreInclusive, upTo);
    }

    public float[] L2normalize(float[] v, bool throwOnZero)
    {
        InvokeOrDelegate(l2normalize $MH, (() => delegateVectorUtilSupport.L2normalize(v, throwOnZero)), MemorySegment.OfArray(v), (byte)((throwOnZero ? 1 : 0)), v.Length);
        return v;
    }

    public void Expand8(int[] arr)
    {
        InvokeOrDelegate(expand8 $MH, (() =>
        {
            delegateVectorUtilSupport.Expand8(arr);
            return null;
        }), MemorySegment.OfArray(arr), arr.Length);
    }
}
