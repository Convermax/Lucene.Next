using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Lucene.Support;

namespace SupportCheck;

internal static class Group2Numbers
{
    private sealed class Pair : IComparable<Pair>
    {
        public readonly int Key;
        public readonly int Id;
        public Pair(int key, int id) { Key = key; Id = id; }
        public int CompareTo(Pair? o) => Key.CompareTo(o!.Key);
        public override string ToString() => $"{Key}:{Id}";
    }

    public static void BenchArrays()
    {
        const int dim = 1536;
        const int iters = 200_000;
        var fa = new float[dim];
        var fb = new float[dim];
        var da = new double[dim];
        var db = new double[dim];
        var ba = new byte[dim];
        var bb = new byte[dim];
        var sortSrc = new int[2048];
        var sortBuf = new int[2048];
        var rng = new Rng(99);
        for (int i = 0; i < dim; i++)
        {
            fa[i] = fb[i] = rng.NextFloat();
            da[i] = db[i] = rng.NextDouble();
            ba[i] = bb[i] = (byte)rng.NextInt(256);
        }
        for (int i = 0; i < sortSrc.Length; i++) sortSrc[i] = rng.NextInt();

        // warmup
        _ = Arrays.Equals(fa, fb);
        _ = Arrays.Equals(da, db);
        _ = Arrays.Mismatch(ba, bb);
        Array.Copy(sortSrc, sortBuf, sortSrc.Length);
        Arrays.Sort(sortBuf);

        int sink = 0;
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < iters; i++) if (Arrays.Equals(fa, fb)) sink++;
        long eqF = sw.ElapsedMilliseconds;

        sw.Restart();
        for (int i = 0; i < iters; i++) if (Arrays.Equals(da, db)) sink++;
        long eqD = sw.ElapsedMilliseconds;

        sw.Restart();
        for (int i = 0; i < iters; i++) sink += Arrays.Mismatch(ba, bb);
        long mmB = sw.ElapsedMilliseconds;

        sw.Restart();
        for (int i = 0; i < 2000; i++)
        {
            Array.Copy(sortSrc, sortBuf, sortSrc.Length);
            Arrays.Sort(sortBuf);
            sink += sortBuf[0];
        }
        long sortMs = sw.ElapsedMilliseconds;

        Console.WriteLine($"bench-arrays: eqFloat={eqF}ms eqDouble={eqD}ms mismatchByte={mmB}ms sortInt={sortMs}ms sink={sink}");
    }

    public static void Run(CheckOut o)
    {
        TestArrays(o);
        TestObjects(o);
        TestMathUtils(o);
        TestStrictMath(o);
        TestIntegerLong(o);
        TestFloatDoubleShort(o);
        TestNumberBigDecimal(o);
        TestRandoms(o);
    }

    private static string FmtD(double d)
    {
        long bits = double.IsNaN(d) ? 0x7ff8000000000000L : BitConverter.DoubleToInt64Bits(d);
        return bits.ToString("x16", CultureInfo.InvariantCulture);
    }

    private static string FmtF(float f)
    {
        int bits = float.IsNaN(f) ? 0x7fc00000 : BitConverter.SingleToInt32Bits(f);
        return bits.ToString("x8", CultureInfo.InvariantCulture);
    }

    private static string TagEx(Exception ex) => ex switch
    {
        FormatException => "IAE",
        _ => CheckOut.TagException(ex),
    };

    private static string CatchArith(CheckOut o, Action a)
    {
        o.Count();
        try { a(); return "OK"; }
        catch (Exception ex) { return TagEx(ex); }
    }

    private static string CatchArithVal<T>(CheckOut o, Func<T> f, Func<T, string> fmt)
    {
        o.Count();
        try { return "OK:" + fmt(f()); }
        catch (Exception ex) { return TagEx(ex); }
    }

    private static void TestArrays(CheckOut o)
    {
        o.Section("Arrays");

        int[] lens = [0, 1, 2, 7, 8, 15, 16, 33];
        foreach (int len in lens)
        {
            float[] fa = new float[len];
            float[] fb = new float[len];
            double[] da = new double[len];
            double[] db = new double[len];
            for (int i = 0; i < len; i++)
            {
                fa[i] = i * 1.5f;
                fb[i] = i * 1.5f;
                da[i] = i * 1.5;
                db[i] = i * 1.5;
            }
            o.Mix(Arrays.Equals(fa, fb));
            o.Mix(Arrays.Equals(da, db));
            o.Count(2);
            if (len > 0)
            {
                fa[0] = 0.0f; fb[0] = -0.0f;
                o.Mix(Arrays.Equals(fa, fb));
                fa[0] = BitConverter.Int32BitsToSingle(0x7fc00001);
                fb[0] = BitConverter.Int32BitsToSingle(unchecked((int)0xffc00000));
                o.Mix(Arrays.Equals(fa, fb));
                fa[0] = 0.0f; fb[0] = 0.0f;
                fa[len - 1] = 99.0f;
                o.Mix(Arrays.Equals(fa, fb));

                da[0] = 0.0; db[0] = -0.0;
                o.Mix(Arrays.Equals(da, db));
                da[0] = BitConverter.Int64BitsToDouble(0x7ff8000000000001L);
                db[0] = BitConverter.Int64BitsToDouble(unchecked((long)0xfff8000000000000UL));
                o.Mix(Arrays.Equals(da, db));
                da[0] = 0.0; db[0] = 0.0;
                da[len - 1] = 99.0;
                o.Mix(Arrays.Equals(da, db));
                o.Count(6);
            }
        }
        o.Line("fpEqNull", $"{(Arrays.Equals((float[])null!, Array.Empty<float>()) ? "true" : "false")},{(Arrays.Equals((float[])null!, (float[])null!) ? "true" : "false")}");
        o.DigestLine("fpEqMatrix");
        o.Count(2);

        string?[] sa1 = ["a", null, "b"];
        string?[] sa2 = ["a", null, "b"];
        string?[] sa3 = ["a", null];
        o.Line("strEqSame", Arrays.Equals(sa1!, sa2!));
        o.Line("strEqDiffLen", Arrays.Equals(sa1!, sa3!));
        o.Line("strMismatchNull", Arrays.Mismatch(sa1!, 0, 3, ["a", "x", "b"], 0, 3));
        o.Line("objEqDiffLen", Arrays.Equals(new object[] { "a", "b" }, new object[] { "a" }, (a, b) => Objects.Equals(a, b)));
        o.Line("objEqNullElem", Arrays.Equals(new object?[] { "a", null }, new object?[] { "a", null }, (a, b) => Objects.Equals(a!, b!)));
        o.Count(5);

        o.Line("cmpDblZero", Arrays.Compare([-0.0], 0, 1, [0.0], 0, 1));
        o.Line("cmpDblNaN", Arrays.Compare([double.NaN], 0, 1, [double.PositiveInfinity], 0, 1));
        o.Line("cmpIntSub", Arrays.Compare([9, 1, 2, 3], 1, 3, [1, 2, 5], 0, 2));
        o.Line("cmpByteUnsigned", Arrays.CompareUnsigned([0x7f], 0, 1, [0x80], 0, 1));
        o.Line("cmpByteUnsigned2", Arrays.CompareUnsigned([0xff], 0, 1, [0x00], 0, 1));
        o.Line("cmpByteLen", Arrays.CompareUnsigned([1, 2], 0, 2, [1, 2, 3], 0, 3));
        o.Count(6);

        o.Line("mmFltZero", Arrays.Mismatch([1.0f, -0.0f], 0, 2, [1.0f, 0.0f], 0, 2));
        o.Line("mmFltNaN", Arrays.Mismatch([BitConverter.Int32BitsToSingle(0x7fc00001)], 0, 1, [BitConverter.Int32BitsToSingle(unchecked((int)0xffc00000))], 0, 1));
        o.Line("mmDblZero", Arrays.Mismatch([-0.0], 0, 1, [0.0], 0, 1));
        o.Line("mmDblNaN", Arrays.Mismatch([BitConverter.Int64BitsToDouble(0x7ff8000000000001L)], 0, 1, [BitConverter.Int64BitsToDouble(unchecked((long)0xfff8000000000000UL))], 0, 1));
        o.Line("mmByteEq", Arrays.Mismatch([1, 2, 3], [1, 2, 3]));
        o.Line("mmBytePre", Arrays.Mismatch([1, 2], [1, 2, 3]));
        o.Line("mmByteNull", o.Catch(() => Arrays.Mismatch(null!, [1])));
        o.Line("mmBadRange", o.Catch(() => Arrays.Mismatch(new byte[] { 1, 2 }, 2, 1, new byte[] { 1, 2 }, 0, 1)));
        o.Count(6);

        Pair[] pairs = [new(2, 1), new(1, 1), new(2, 2), new(1, 2), new(0, 1), new(2, 3), new(1, 3), new(2, 4)];
        Arrays.Sort(pairs, 0, pairs.Length, null!);
        o.Line("sortStableNullCmp", Arrays.ToString(pairs)!);
        double[] dSort = [double.NaN, 1.0, 0.0, -0.0, -1.0];
        Arrays.Sort(dSort);
        o.Line("sortDoubles", string.Join(",", dSort.Select(FmtD)));
        o.Line("sortBadFromTo", o.Catch(() => Arrays.Sort(new[] { 1, 2, 3 }, 2, 1)));
        o.Line("sortNegFrom", o.Catch(() => Arrays.Sort(new[] { 1, 2, 3 }, -1, 2)));
        o.Line("fillBadFromTo", o.Catch(() => Arrays.Fill(new[] { 1, 2, 3 }, 2, 1, 9)));
        o.Line("bsBadFromTo", o.Catch(() => Arrays.BinarySearch(new[] { 1, 2, 3 }, 2, 1, 2)));
        o.Line("copyOfNeg", o.Catch(() => Arrays.CopyOf(new[] { 1, 2 }, -1)) == "AOORE" ? "NEG_EX" : "BAD");
        o.Count(2);

        int[] si = [10, 20, 30, 40, 50, 60, 70, 80, 90, 100];
        long[] sl = [10, 20, 30, 40, 50, 60, 70, 80, 90, 100];
        o.Line("streamIntSlice", string.Join(",", Arrays.Stream(si, 2, 5).ToArray()));
        o.Line("streamLongSlice", string.Join(",", Arrays.Stream(sl, 3, 6).ToArray()));
        o.Line("streamIntBad", o.Catch(() => Arrays.Stream(si, 5, 3)));
        o.Line("streamIntOver", o.Catch(() => Arrays.Stream(si, 0, 20)));
        o.Count(2);

        o.Line("hcNull", Arrays.GetHashCode((int[])null!));
        o.Line("hcInt", Arrays.GetHashCode([1, 2, 3]));
        o.Line("hcLong", Arrays.GetHashCode([1L, -1L, 0x123456789abcdef0L]));
        o.Line("hcBool", Arrays.GetHashCode([true, false, true]));
        o.Line("hcFloat", Arrays.GetHashCode([0.0f, -0.0f, BitConverter.Int32BitsToSingle(0x7fc00001)]));
        o.Line("hcDouble", Arrays.GetHashCode([0.0, -0.0, BitConverter.Int64BitsToDouble(0x7ff8000000000001L)]));
        o.Line("toStrNull", Arrays.ToString((int[])null!)!);
        o.Line("toStrBool", Arrays.ToString([true, false])!);
        o.Line("toStrDbl", Arrays.ToString([3.0, -0.0, double.NaN])!);
        float[][] f2a = [[1.0f, -0.0f], [float.NaN]];
        float[][] f2b = [[1.0f, 0.0f], [float.NaN]];
        float[][] f2c = [[1.0f, -0.0f], [BitConverter.Int32BitsToSingle(0x7fc00005)]];
        o.Line("deepEqZero", Arrays.DeepEquals(f2a, f2b));
        o.Line("deepEqNaN", Arrays.DeepEquals(f2a, f2c));
        o.Line("deepHc", Arrays.DeepHashCode(f2a));
        o.Line("deepHcNaN", Arrays.DeepHashCode(f2a) == Arrays.DeepHashCode(f2c));
        o.Line("deepToStr", Arrays.DeepToString(f2a));
        o.Count(14);

        var rng = new Rng(2001);
        for (int i = 0; i < 20000; i++)
        {
            int n = rng.NextInt(25);
            float[] a = new float[n];
            float[] b = new float[n];
            for (int j = 0; j < n; j++)
            {
                int kind = rng.NextInt(10);
                float v = kind switch
                {
                    0 => 0.0f,
                    1 => -0.0f,
                    2 => BitConverter.Int32BitsToSingle(0x7fc00000 | rng.NextInt(16)),
                    3 => BitConverter.Int32BitsToSingle(unchecked((int)(0xffc00000U | (uint)rng.NextInt(16)))),
                    _ => rng.NextFloat(),
                };
                a[j] = v;
                b[j] = rng.NextInt(12) == 0 ? (rng.NextBoolean() ? -v : BitConverter.Int32BitsToSingle(0x7fc00007)) : v;
            }
            o.Mix(Arrays.Equals(a, b));
            o.Mix(Arrays.Mismatch(a, 0, n, b, 0, n));
            o.Mix(Arrays.GetHashCode(a));
            o.Count(3);
        }
        o.DigestLine("rand20kFp");
        o.EndSection("Arrays");
    }

    private static void TestObjects(CheckOut o)
    {
        o.Section("Objects");
        int[] iv = [int.MinValue, -1, 0, 1, 5, int.MaxValue - 1, int.MaxValue];
        foreach (int i in iv)
        {
            foreach (int len in iv)
            {
                o.Mix(o.CatchVal(() => Objects.CheckIndex(i, len), x => x.ToString()));
            }
        }
        foreach (int a in iv)
        {
            foreach (int b in iv)
            {
                foreach (int len in new[] { -1, 0, 5, int.MaxValue })
                {
                    o.Mix(o.CatchVal(() => Objects.CheckFromToIndex(a, b, len), x => x.ToString()));
                    o.Mix(o.CatchVal(() => Objects.CheckFromIndexSize(a, b, len), x => x.ToString()));
                }
            }
        }
        o.DigestLine("checkIntMatrix");

        long[] lv = [long.MinValue, -1L, 0L, 1L, 5L, long.MaxValue - 1, long.MaxValue];
        foreach (long a in lv)
        {
            foreach (long len in lv)
            {
                o.Mix(o.CatchVal(() => Objects.CheckIndex(a, len), x => x.ToString()));
            }
        }
        foreach (long a in lv)
        {
            foreach (long b in lv)
            {
                foreach (long len in new[] { -1L, 0L, 5L, long.MaxValue })
                {
                    o.Mix(o.CatchVal(() => Objects.CheckFromIndexSize(a, b, len), x => x.ToString()));
                }
            }
        }
        o.DigestLine("checkLongMatrix");

        o.Line("reqElseGetOk", Objects.RequireNonNullElseGet<string>(null, () => "x"));
        o.Line("reqElseGetRetNull", o.Catch(() => Objects.RequireNonNullElseGet<string>(null, () => null!)));
        o.Line("reqElseGetNullSup", o.Catch(() => Objects.RequireNonNullElseGet<string>(null, null!)));
        o.Line("reqElseGetNonNull", Objects.RequireNonNullElseGet("a", null!));
        o.Line("toStrNull", Objects.ToString(null!));
        o.Line("toStrDbl", Objects.ToString(3.0));
        o.Line("toStrBool", Objects.ToString(true));
        o.Line("toStrStr", Objects.ToString("hi"));
        o.Count(6);
        o.EndSection("Objects");
    }

    private static void TestMathUtils(CheckOut o)
    {
        o.Section("MathUtils");

        long[] la = [long.MinValue, long.MinValue + 1, -7L, -2L, -1L, 0L, 1L, 2L, 7L, long.MaxValue];
        foreach (long x in la)
        {
            o.Mix(unchecked(MathUtils.Abs(x)));
            o.Count();
        }
        o.DigestLine("absLong");

        long[] ie = [long.MinValue, int.MinValue - 1L, int.MinValue, 0L, int.MaxValue, int.MaxValue + 1L, long.MaxValue];
        foreach (long x in ie)
        {
            o.Line("toIntExact_" + x, CatchArithVal(o, () => MathUtils.ToIntExact(x), v => v.ToString()));
        }

        int[] ia = [int.MinValue, int.MinValue + 1, -7, -2, -1, 0, 1, 2, 7, int.MaxValue];
        foreach (int x in ia)
        {
            foreach (int y in ia)
            {
                o.Mix(CatchArithVal(o, () => MathUtils.CeilDiv(x, y), v => v.ToString()));
            }
        }
        o.DigestLine("ceilDivInt");

        foreach (long x in la)
        {
            foreach (long y in la)
            {
                o.Mix(CatchArithVal(o, () => MathUtils.CeilDiv(x, y), v => v.ToString()));
                o.Mix(CatchArithVal(o, () => MathUtils.FloorDiv(x, y), v => v.ToString()));
                o.Mix(CatchArithVal(o, () => MathUtils.FloorMod(x, y), v => v.ToString()));
            }
        }
        o.DigestLine("divModLong");

        double[] rd =
        [
            double.NaN, double.NegativeInfinity, double.PositiveInfinity,
            0.0, -0.0, 0.49999999999999994, -0.49999999999999994,
            0.5, -0.5, 0.5000000000000001, -0.5000000000000001,
            1.5, -1.5, 2.5, -2.5,
            4503599627370495.5, -4503599627370495.5,
            4503599627370496.0, -4503599627370496.0,
            4503599627370497.0, -4503599627370497.0,
            9223372036854775808.0, -9223372036854775808.0,
            double.MaxValue, -double.MaxValue, double.Epsilon, -double.Epsilon
        ];
        foreach (double d in rd)
        {
            o.Line("roundD_" + FmtD(d), MathUtils.Round(d));
            o.Count();
        }

        float[] rf =
        [
            float.NaN, float.NegativeInfinity, float.PositiveInfinity,
            0.0f, -0.0f, 0.49999997f, -0.49999997f,
            0.5f, -0.5f, 0.50000006f, -0.50000006f,
            1.5f, -1.5f, 2.5f, -2.5f,
            8388607.5f, -8388607.5f, 8388608.0f, -8388608.0f,
            2147483648.0f, -2147483648.0f,
            float.MaxValue, -float.MaxValue, float.Epsilon, -float.Epsilon
        ];
        foreach (float f in rf)
        {
            o.Line("roundF_" + FmtF(f), MathUtils.Round(f));
            o.Count();
        }

        double[] dEdge =
        [
            double.NaN, double.NegativeInfinity, double.PositiveInfinity,
            -0.0, 0.0, double.Epsilon, -double.Epsilon,
            2.2250738585072014E-308, -2.2250738585072014E-308, 1.0, -1.0,
            double.MaxValue, -double.MaxValue
        ];
        foreach (double a in dEdge)
        {
            o.Mix(FmtD(MathUtils.NextUp(a)));
            o.Mix(FmtD(MathUtils.NextDown(a)));
            o.Mix(FmtD(MathUtils.Ulp(a)));
            o.Mix(MathUtils.GetExponent(a));
            o.Mix(FmtD(MathUtils.ToDegrees(a)));
            o.Mix(FmtD(MathUtils.ToRadians(a)));
            o.Count(6);
            foreach (double b in dEdge)
            {
                o.Mix(FmtD(MathUtils.NextAfter(a, b)));
                o.Count();
            }
        }
        o.DigestLine("doubleEdgeOps");

        float[] fEdge =
        [
            float.NaN, float.NegativeInfinity, float.PositiveInfinity,
            -0.0f, 0.0f, float.Epsilon, -float.Epsilon,
            Float.MinNormal, -Float.MinNormal, 1.0f, -1.0f,
            float.MaxValue, -float.MaxValue
        ];
        int[] scales = [int.MinValue, -300, -1, 0, 1, 300, int.MaxValue];
        foreach (float a in fEdge)
        {
            o.Mix(FmtF(MathUtils.NextUp(a)));
            o.Mix(FmtF(MathUtils.NextDown(a)));
            o.Mix(FmtF(MathUtils.Ulp(a)));
            o.Mix(MathUtils.GetExponent(a));
            o.Count(4);
            foreach (int sc in scales)
            {
                o.Mix(FmtF(MathUtils.Scalb(a, sc)));
                o.Count();
            }
        }
        o.DigestLine("floatEdgeOps");

        double[] l1p =
        [
            double.NaN, double.NegativeInfinity, -2.0, -1.0, -0.9999999999999999,
            -1e-16, -0.0, 0.0, 1e-16, 1e-8, 1.0, 1e16, 1e100, double.MaxValue, double.PositiveInfinity
        ];
        foreach (double v in l1p)
        {
            o.Line("log1p_" + FmtD(v), FmtD(MathUtils.Log1p(v)));
            o.Count();
        }

        double[] hy = [double.NaN, double.NegativeInfinity, double.PositiveInfinity, -0.0, 0.0, 1e200, 1e-200, 3.0, 4.0];
        foreach (double a in hy)
        {
            foreach (double b in hy)
            {
                o.Mix(FmtD(MathUtils.Hypot(a, b)));
                o.Count();
            }
        }
        o.DigestLine("hypotEdge");

        var rng = new Rng(2002);
        for (int i = 0; i < 20000; i++)
        {
            double d = BitConverter.Int64BitsToDouble(rng.NextLong());
            float f = BitConverter.Int32BitsToSingle(rng.NextInt());
            o.Mix(MathUtils.Round(d));
            o.Mix(MathUtils.Round(f));
            o.Mix(FmtD(MathUtils.NextUp(d)));
            o.Mix(FmtD(MathUtils.NextDown(d)));
            o.Mix(FmtF(MathUtils.NextUp(f)));
            o.Mix(FmtF(MathUtils.NextDown(f)));
            o.Mix(FmtD(MathUtils.Ulp(d)));
            o.Mix(FmtF(MathUtils.Ulp(f)));
            o.Count(8);
        }
        o.DigestLine("rand20kMath");
        o.EndSection("MathUtils");
    }

    private static void TestStrictMath(CheckOut o)
    {
        o.Section("StrictMath");
        double[] dVals = [double.NaN, double.NegativeInfinity, -1.0, -0.0, 0.0, 1.0, double.PositiveInfinity];
        foreach (double a in dVals)
        {
            o.Line("absD_" + FmtD(a), FmtD(StrictMath.Abs(a)));
            o.Count();
            foreach (double b in dVals)
            {
                o.Line("maxD_" + FmtD(a) + "_" + FmtD(b), FmtD(StrictMath.Max(a, b)));
                o.Line("minD_" + FmtD(a) + "_" + FmtD(b), FmtD(StrictMath.Min(a, b)));
                o.Count(2);
            }
        }
        float[] fVals = [float.NaN, float.NegativeInfinity, -1.0f, -0.0f, 0.0f, 1.0f, float.PositiveInfinity];
        foreach (float a in fVals)
        {
            o.Line("absF_" + FmtF(a), FmtF(StrictMath.Abs(a)));
            o.Count();
            foreach (float b in fVals)
            {
                o.Line("maxF_" + FmtF(a) + "_" + FmtF(b), FmtF(StrictMath.Max(a, b)));
                o.Line("minF_" + FmtF(a) + "_" + FmtF(b), FmtF(StrictMath.Min(a, b)));
                o.Count(2);
            }
        }
        double[] trig = [-1.0, -0.5, -0.0, 0.0, 0.5, 1.0, Math.PI / 6, Math.PI / 2, 2.0, double.NaN, double.PositiveInfinity];
        foreach (double t in trig)
        {
            o.Line("sin_" + FmtD(t), FmtD(StrictMath.Sin(t)));
            o.Line("cos_" + FmtD(t), FmtD(StrictMath.Cos(t)));
            o.Line("asin_" + FmtD(t), FmtD(StrictMath.Asin(t)));
            o.Line("sqrt_" + FmtD(t), FmtD(StrictMath.Sqrt(t)));
            o.Count(4);
        }
        o.EndSection("StrictMath");
    }

    private static void TestIntegerLong(CheckOut o)
    {
        o.Section("IntegerLong");
        int[] iv = [int.MinValue, int.MinValue + 1, -1, 0, 1, 2, 0x7fffffff, 0x12345678, unchecked((int)0x80000001)];
        int[] rots = [-33, -32, -1, 0, 1, 31, 32, 33];
        foreach (int x in iv)
        {
            o.Mix(Integer.BitCount(x));
            o.Mix(Integer.HighestOneBit(x));
            o.Mix(Integer.NumberOfLeadingZeros(x));
            o.Mix(Integer.NumberOfTrailingZeros(x));
            o.Mix(Integer.ReverseBytes(x));
            o.Mix(Integer.Signum(x));
            o.Mix(Integer.ToBinaryString(x));
            o.Mix(Integer.ToHexString(x));
            o.Count(8);
            foreach (int r in rots)
            {
                o.Mix(Integer.RotateLeft(x, r));
                o.Count();
            }
            foreach (int y in iv)
            {
                o.Mix(Integer.CompareUnsigned(x, y));
                o.Count();
            }
        }
        o.DigestLine("intOps");

        long[] lv = [long.MinValue, long.MinValue + 1, -1L, 0L, 1L, 2L, long.MaxValue, 0x123456789abcdef0L];
        int[] lrots = [-65, -64, -1, 0, 1, 63, 64, 65];
        int[] radices = [-5, 0, 1, 2, 8, 10, 16, 36, 37];
        foreach (long x in lv)
        {
            o.Mix(LongUtils.BitCount(x));
            o.Mix(LongUtils.NumberOfLeadingZeros(x));
            o.Mix(LongUtils.NumberOfTrailingZeros(x));
            o.Mix(LongUtils.ReverseBytes(x));
            o.Mix(LongUtils.ToHexString(x));
            o.Mix(LongUtils.ToUnsignedString(x));
            o.Count(6);
            foreach (int r in lrots)
            {
                o.Mix(LongUtils.RotateLeft(x, r));
                o.Count();
            }
            foreach (long y in lv)
            {
                o.Mix(LongUtils.CompareUnsigned(x, y));
                o.Count();
            }
            foreach (int rad in radices)
            {
                o.Mix(LongUtils.ToString(x, rad));
                o.Count();
            }
        }
        o.DigestLine("longOps");

        o.Line("parseMin10", LongUtils.ToInt64("-9223372036854775808", 10));
        o.Line("parseMax10", LongUtils.ToInt64("9223372036854775807", 10));
        o.Line("parseMin36", LongUtils.ToInt64("-1y2p0ij32e8e8", 36));
        o.Line("parsePlus", LongUtils.ToInt64("+42", 10));
        o.Line("parseOverflow", o.Catch(() => LongUtils.ToInt64("9223372036854775808", 10)) is "OVF" or "IAE" ? "NFE" : "BAD");
        o.Line("parseEmpty", CatchArith(o, () => LongUtils.ToInt64("", 10)));
        o.Line("parseSignOnly", CatchArith(o, () => LongUtils.ToInt64("-", 10)));
        o.Line("parseNull", CatchArith(o, () => LongUtils.ToInt64(null!, 10)));
        o.Line("parseBadRadix1", CatchArith(o, () => LongUtils.ToInt64("1", 1)));
        o.Line("parseBadRadix37", CatchArith(o, () => LongUtils.ToInt64("1", 37)));
        o.Line("longCache", $"{(ReferenceEquals((Long)0L, (Long)0L) ? "true" : "false")},{(ReferenceEquals((Long)(-128L), (Long)(-128L)) ? "true" : "false")},{(ReferenceEquals((Long)127L, (Long)127L) ? "true" : "false")}");
        o.Line("longCmpNull", o.Catch(() => ((Long)1L).CompareTo(null)));
        o.Count(5);
        o.EndSection("IntegerLong");
    }

    private static void TestFloatDoubleShort(CheckOut o)
    {
        o.Section("FloatDoubleShort");
        for (int i = 0; i < 65536; i++)
        {
            o.Mix(FmtF(FloatUtils.Float16ToFloat((short)i)));
            o.Count();
        }
        o.DigestLine("fp16ToFloatAll");

        float[] fe = [BitConverter.Int32BitsToSingle(0x7fc00000), BitConverter.Int32BitsToSingle(unchecked((int)0xffc00000)), float.NegativeInfinity, float.PositiveInfinity, -0.0f, 0.0f, float.Epsilon, 65504.0f, 65519.0f, 65520.0f, 1e-8f, 1.0f, -1.5f];
        foreach (float f in fe)
        {
            o.Mix(FloatUtils.FloatToFloat16(f));
            o.Count();
        }
        var rng = new Rng(2003);
        for (int i = 0; i < 20000; i++)
        {
            float f = BitConverter.Int32BitsToSingle(rng.NextInt());
            o.Mix(FloatUtils.FloatToFloat16(f));
            o.Count();
        }
        o.DigestLine("floatToFp16");

        for (int i = 0; i < 65536; i++)
        {
            short s = (short)i;
            o.Mix(ShortUtils.ReverseBytes(s));
            o.Mix(ShortUtils.ToUnsignedInt(s));
            o.Mix(unchecked((long)ShortUtils.ToUnsignedLong(s)));
            o.Count(3);
        }
        o.DigestLine("shortAll");

        o.Line("fltMinNormal", FmtF(Float.MinNormal));
        o.Line("fltIsFinite", $"{(Float.IsFinite(1.0f) ? "true" : "false")},{(Float.IsFinite(float.PositiveInfinity) ? "true" : "false")},{(Float.IsFinite(float.NaN) ? "true" : "false")}");
        o.Line("fltCmp", $"{FloatUtils.Compare(-0.0f, 0.0f)},{FloatUtils.Compare(float.PositiveInfinity, float.NaN)}");
        o.Line("dblCmp", $"{DoubleUtils.Compare(-0.0, 0.0)},{DoubleUtils.Compare(double.PositiveInfinity, double.NaN)}");
        o.Count(4);
        o.EndSection("FloatDoubleShort");
    }

    private static void TestNumberBigDecimal(CheckOut o)
    {
        o.Section("NumberBigDecimal");

        Number ni = 42;
        Number nl = 0x1_0000_0005L;
        Number nd = 1e30;
        Number nNan = double.NaN;
        Number nInf = double.NegativeInfinity;
        Number nfNan = float.NaN;
        o.Line("numInt", $"{ni.IntValue},{ni.LongValue},{FmtF(ni.FloatValue)},{FmtD(ni.DoubleValue)}");
        o.Line("numLongToInt", nl.IntValue);
        o.Line("numBigDblToInt", $"{nd.IntValue},{nd.LongValue}");
        o.Line("numNanToInt", $"{nNan.IntValue},{nNan.LongValue},{nfNan.IntValue}");
        o.Line("numNegInfToInt", $"{nInf.IntValue},{nInf.LongValue}");
        o.Line("numDblZeroEq", ((Number)(-0.0)).Equals((Number)0.0));
        o.Line("numDblNanEq", ((Number)double.NaN).Equals((Number)double.NaN));
        o.Count(7);

        double[] bdVals = [0.0, -0.0, 0.1, 0.5, 1.25, double.Epsilon, 1e-300, 1e100, double.MaxValue];
        foreach (double d in bdVals)
        {
            var bd = new BigDecimal(d);
            o.Line("bd_" + FmtD(d), bd.ToBigInteger().ToString(CultureInfo.InvariantCulture));
            o.Count();
        }
        o.Line("bdNaN", CatchArith(o, () => _ = new BigDecimal(double.NaN)));
        o.Line("bdInf", CatchArith(o, () => _ = new BigDecimal(double.PositiveInfinity)));
        o.Line("bdExactPosExp", new BigDecimal(new BigInteger(3), 2).ToBigIntegerExact().ToString(CultureInfo.InvariantCulture));
        o.Line("bdExactNegExpOk", new BigDecimal(new BigInteger(300), -2).ToBigIntegerExact().ToString(CultureInfo.InvariantCulture));
        o.Line("bdExactNegExpFail", CatchArith(o, () => _ = new BigDecimal(new BigInteger(305), -2).ToBigIntegerExact()));
        o.Line("bdStr01", new BigDecimal(0.1).ToString());
        o.Line("bdStrPlain", new BigDecimal(new BigInteger(123), -2).ToString());
        o.Line("bdStrSciPos", new BigDecimal(new BigInteger(123), 2).ToString());
        o.Line("bdStrSciNeg", new BigDecimal(new BigInteger(123), -9).ToString());
        o.Line("bdStrZero", new BigDecimal(new BigInteger(0), 0).ToString());
        o.Count(5);

        o.Line("biEmpty", CatchArith(o, () => _ = NumberUtils.CreateBigInteger([])));
        o.Line("biPos", NumberUtils.CreateBigInteger([0x01, 0x02]).ToString(CultureInfo.InvariantCulture));
        o.Line("biNeg", NumberUtils.CreateBigInteger([0xff, 0xfe]).ToString(CultureInfo.InvariantCulture));
        o.Line("biSignNeg", NumberUtils.CreateBigInteger(-1, [0x80, 0x01]).ToString(CultureInfo.InvariantCulture));
        o.Line("biSignPos", NumberUtils.CreateBigInteger(1, [0x80, 0x01]).ToString(CultureInfo.InvariantCulture));
        o.Line("biSignZeroOk", NumberUtils.CreateBigInteger(0, [0, 0]).ToString(CultureInfo.InvariantCulture));
        o.Line("biSignPosZero", NumberUtils.CreateBigInteger(1, [0, 0]).ToString(CultureInfo.InvariantCulture));
        o.Line("biSignZeroBad", CatchArith(o, () => _ = NumberUtils.CreateBigInteger(0, [0, 1])));
        o.Line("biSignBad", CatchArith(o, () => _ = NumberUtils.CreateBigInteger(2, [1])));
        o.Line("biNegBits", o.Catch(() => _ = NumberUtils.CreateBigInteger(-1, new JavaRandom(1))));
        o.Line("biZeroBits", NumberUtils.CreateBigInteger(0, new JavaRandom(1)).ToString(CultureInfo.InvariantCulture));
        BigInteger[] bcVals =
        [
            BigInteger.Zero, BigInteger.One, new(-1),
            new(7), new(-7), new(-8),
            new(long.MinValue), new(long.MaxValue),
            BigInteger.One << 100, -(BigInteger.One << 100)
        ];
        for (int i = 0; i < bcVals.Length; i++)
        {
            o.Line("biBitCount_" + i, bcVals[i].BitCount());
        }
        o.Count(19);
        o.EndSection("NumberBigDecimal");
    }

    private static void TestRandoms(CheckOut o)
    {
        o.Section("Randoms");

        var sr = new SplittableRandom(123456789L);
        for (int i = 0; i < 10000; i++)
        {
            o.Mix(FmtD(sr.NextDouble()));
            o.Count();
        }
        o.DigestLine("srDouble10k");

        int[][] bounds = [[0, 1], [0, 10], [-100, 100], [0, 64], [-2_000_000_000, 2_000_000_000], [int.MinValue, int.MaxValue]];
        foreach (int[] b in bounds)
        {
            for (int i = 0; i < 2000; i++)
            {
                o.Mix(sr.NextInt(b[0], b[1]));
                o.Count();
            }
        }
        o.DigestLine("srNextInt12k");
        o.Line("srBadBound", o.Catch(() => sr.NextInt(5, 5)));
        o.Line("srBadBound2", o.Catch(() => sr.NextInt(6, 5)));

        var r = new JavaRandom(42);
        o.Line("rNextInt0", o.Catch(() => r.NextInt(0)));
        o.Line("rNextIntNeg", o.Catch(() => r.NextInt(-1)));
        o.Line("rNextIntEq", o.Catch(() => r.NextInt(5, 5)));
        o.Line("rNextIntGt", o.Catch(() => r.NextInt(6, 5)));
        o.Line("rNextLong0", o.Catch(() => r.NextLong(0)));
        o.Line("rNextLongEq", o.Catch(() => r.NextLong(5, 5)));
        o.Line("rNextFloat0", o.Catch(() => r.NextFloat(0.0f)));
        o.Line("rNextFloatNeg", o.Catch(() => r.NextFloat(-1.0f)));
        o.Line("rNextFloatNaN", o.Catch(() => r.NextFloat(float.NaN)));
        o.Line("rNextFloatInf", o.Catch(() => r.NextFloat(float.PositiveInfinity)));
        o.Line("rNextFloatEq", o.Catch(() => r.NextFloat(5.0f, 5.0f)));

        // The numbers themselves, method by method
        foreach (long seed in new[] { 0, 1, 42, -1, long.MaxValue, long.MinValue, 0x123456789ABCDEFL })
        {
            var x = new JavaRandom(seed);
            for (int i = 0; i < 300; i++)
            {
                o.Mix(x.NextInt());
                o.Mix(x.NextInt(1 + i * 7));
                o.Mix(x.NextInt(1 << (i % 31)));
                o.Mix(x.NextInt(int.MaxValue - i));
                o.Mix(x.NextInt(-i, i + 1));
                o.Mix(x.NextInt(100, 100 + (1 << (i % 30))));
                o.Mix(x.NextInt(int.MinValue + i, int.MaxValue - i));
                o.Mix(x.NextLong());
                o.Mix(x.NextLong(1 + i * 1_000_000_007L));
                o.Mix(x.NextLong(1L << (i % 63)));
                o.Mix(x.NextLong(long.MaxValue - i));
                o.Mix(x.NextLong(-i, i + 1));
                o.Mix(x.NextLong(long.MinValue + i, long.MaxValue - i));
                o.Mix(x.NextBoolean());
                o.MixFloat(x.NextFloat());
                o.MixFloat(x.NextFloat(0.1f + i));
                o.MixFloat(x.NextFloat(-i, i + 0.5f));
                o.MixFloat(x.NextFloat(-float.MaxValue, float.MaxValue));
                o.MixDouble(x.NextDouble());
                o.Mix((long)(x.NextGaussian() * 1e9)); // its last digits depend on the logarithm of the platform
                byte[] bytes = new byte[i % 11];
                x.NextBytes(bytes);
                foreach (byte b in bytes) o.Mix((sbyte)b);
                o.Count(21);
            }

            foreach (int v in x.Ints(100, -50, 1000).ToArray()) o.Mix(v);
            List<int> list = [.. Enumerable.Range(0, 100)];
            Collections.Shuffle(list, x);
            foreach (int v in list) o.Mix(v);
            o.Count(2);
            o.DigestLine("random " + seed);
        }

        o.EndSection("Randoms");
    }
}
