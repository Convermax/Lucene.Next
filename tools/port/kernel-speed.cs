#!/usr/bin/env dotnet
#:project ../../Lucene/Lucene.csproj

// Measures each vector method against its scalar twin, and checks that both give the same.
//
// usage: dotnet tools/port/kernel-speed.cs [--only <regex>] [--out <file.tsv>] [--check-only]
//        dotnet tools/port/kernel-speed.cs compare <before.tsv,...> <after.tsv,...>

using System.Diagnostics;
using System.Numerics;
using System.Reflection;
using System.Runtime.Intrinsics.Arm;
using System.Runtime.Intrinsics.X86;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Lucene.Index;
using Lucene.Internal.Vectorization;
using Lucene.Util;

if (args is ["compare", var before, var after]) Kernels.Compare(before, after);
else Kernels.Run(args);

internal static class Kernels
{
    private static readonly int[] Dims = [8, 32, 96, 384, 768, 1024];
    private const int Ring = 16;

    public static void Run(string[] args)
    {
        if (OperatingSystem.IsWindows()) Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.High;
        Thread.CurrentThread.Priority = ThreadPriority.Highest;

        string? Option(string name) => Array.IndexOf(args, name) is var i and >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        var only = new Regex(Option("--only") ?? "");
        string? outFile = Option("--out");
        bool checkOnly = args.Contains("--check-only");

        Console.WriteLine($"Lucene {typeof(IndexWriter).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion} on .NET {Environment.Version}, {RuntimeInformation.OSDescription} ({RuntimeInformation.ProcessArchitecture}), process {Environment.ProcessId}");
        Console.WriteLine($"SIMD: hw={Vector.IsHardwareAccelerated}, byteWidth={Vector<byte>.Count}, Ssse3={Ssse3.IsSupported}, Sse41={Sse41.IsSupported}, Avx2={Avx2.IsSupported}, AvxVnni={AvxVnni.IsSupported}, Avx512F={Avx512F.IsSupported}, Popcnt={Popcnt.IsSupported}, AdvSimd={AdvSimd.IsSupported}");

        Assembly lucene = typeof(VectorUtil).Assembly;
        var defaultVec = (IVectorUtilSupport)Activator.CreateInstance(lucene.GetType("Lucene.Internal.Vectorization.DefaultVectorUtilSupport", true)!, nonPublic: true)!;
        var simdVec = (IVectorUtilSupport)Activator.CreateInstance(lucene.GetType("Lucene.Internal.Vectorization.SimdVectorUtilSupport", true)!, nonPublic: true)!;
        var simdProvider = (VectorizationProvider)Activator.CreateInstance(lucene.GetType("Lucene.Internal.Vectorization.SimdVectorizationProvider", true)!, nonPublic: true)!;
        var defaultRange = (IDocValuesRangeSupport)lucene.GetType("Lucene.Internal.Vectorization.DefaultDocValuesRangeSupport", true)!
            .GetField("INSTANCE", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!.GetValue(null)!;
        var simdRange = simdProvider.GetDocValuesRangeSupport();
        var defaultBulk = (IDocValuesBulkDecodeSupport)lucene.GetType("Lucene.Internal.Vectorization.DefaultDocValuesBulkDecodeSupport", true)!
            .GetField("INSTANCE", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!.GetValue(null)!;
        var simdBulk = simdProvider.GetDocValuesBulkDecodeSupport();
        var xorIntSimd = typeof(VectorUtil).GetMethod("XorBitCountInt", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!
            .CreateDelegate<Func<byte[], byte[], int>>();
        var xorLongSimd = typeof(VectorUtil).GetMethod("XorBitCountLong", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!
            .CreateDelegate<Func<byte[], byte[], int>>();

        Console.WriteLine($"Providers: range={simdRange.GetType().Name}, bulkDecode={simdBulk.GetType().Name}");
        Console.WriteLine($"{"kernel",-34}{"dim",6}{"scalar",11}{"simd",11}{"speedup",10}");

        var rows = new List<string>();
        int failures = 0;

        void Record(string name, int dim, double scalarNs, double simdNs)
        {
            double speedup = simdNs > 0 ? scalarNs / simdNs : 0;
            rows.Add($"{name}\t{dim}\t{scalarNs:f3}\t{simdNs:f3}");
            Console.WriteLine($"{name,-34}{dim,6}{scalarNs,9:n1}ns{simdNs,9:n1}ns{speedup,9:n2}x");
        }

        void Bench(string name, int dim, Func<bool> verify, Func<long> scalarOp, Func<long> simdOp)
        {
            if (!only.IsMatch(name)) return;
            if (!verify())
            {
                Console.Error.WriteLine($"FAIL: {name} dim={dim}");
                failures++;
                return;
            }
            if (checkOnly) return;
            double scalarNs = TimeOp(scalarOp);
            double simdNs = TimeOp(simdOp);
            Record(name, dim, scalarNs, simdNs);
        }

        void BenchPool(string name, int dim, Func<bool> verify, Func<int, Action, double> timeWithPool, Action scalarBatch, Action simdBatch, int poolSize)
        {
            if (!only.IsMatch(name)) return;
            if (!verify())
            {
                Console.Error.WriteLine($"FAIL: {name} dim={dim}");
                failures++;
                return;
            }
            if (checkOnly) return;
            double scalarNs = timeWithPool(poolSize, scalarBatch);
            double simdNs = timeWithPool(poolSize, simdBatch);
            Record(name, dim, scalarNs, simdNs);
        }

        var rng = new Random(42);

        // Verify extended boundaries once per kernel family (covers sizes up to 4098).
        failures += VerifyBoundaries(defaultVec, simdVec, xorIntSimd, xorLongSimd, defaultRange, simdRange, defaultBulk, simdBulk, only);

        foreach (int dim in Dims)
        {
            // Part 1: byte vectors
            var ba = MakeRing(Ring, () => RandomBytes(rng, dim));
            var bb = MakeRing(Ring, () => RandomBytes(rng, dim));
            int rIdx = 0;

            Bench("DotProduct(byte)", dim,
                () => CheckAll(Ring, i => defaultVec.DotProduct(ba[i], bb[i]) == simdVec.DotProduct(ba[i], bb[i])),
                () => { int i = rIdx++ & (Ring - 1); return defaultVec.DotProduct(ba[i], bb[i]); },
                () => { int i = rIdx++ & (Ring - 1); return simdVec.DotProduct(ba[i], bb[i]); });

            Bench("Uint8DotProduct", dim,
                () => CheckAll(Ring, i => defaultVec.Uint8DotProduct(ba[i], bb[i]) == simdVec.Uint8DotProduct(ba[i], bb[i])),
                () => { int i = rIdx++ & (Ring - 1); return defaultVec.Uint8DotProduct(ba[i], bb[i]); },
                () => { int i = rIdx++ & (Ring - 1); return simdVec.Uint8DotProduct(ba[i], bb[i]); });

            Bench("SquareDistance(byte)", dim,
                () => CheckAll(Ring, i => defaultVec.SquareDistance(ba[i], bb[i]) == simdVec.SquareDistance(ba[i], bb[i])),
                () => { int i = rIdx++ & (Ring - 1); return defaultVec.SquareDistance(ba[i], bb[i]); },
                () => { int i = rIdx++ & (Ring - 1); return simdVec.SquareDistance(ba[i], bb[i]); });

            Bench("Uint8SquareDistance", dim,
                () => CheckAll(Ring, i => defaultVec.Uint8SquareDistance(ba[i], bb[i]) == simdVec.Uint8SquareDistance(ba[i], bb[i])),
                () => { int i = rIdx++ & (Ring - 1); return defaultVec.Uint8SquareDistance(ba[i], bb[i]); },
                () => { int i = rIdx++ & (Ring - 1); return simdVec.Uint8SquareDistance(ba[i], bb[i]); });

            Bench("Cosine(byte)", dim,
                () => CheckAll(Ring, i => FloatClose(defaultVec.Cosine(ba[i], bb[i]), simdVec.Cosine(ba[i], bb[i]), dim)),
                () => { int i = rIdx++ & (Ring - 1); return BitConverter.SingleToInt32Bits(defaultVec.Cosine(ba[i], bb[i])); },
                () => { int i = rIdx++ & (Ring - 1); return BitConverter.SingleToInt32Bits(simdVec.Cosine(ba[i], bb[i])); });

            // Part 2: Int4 + Int4Unpack
            var i4a = MakeRing(Ring, () => RandomInt4Bytes(rng, dim));
            var i4b = MakeRing(Ring, () => RandomInt4Bytes(rng, dim));
            var i4pa = i4a.Select(Pack).ToArray();
            var i4pb = i4b.Select(Pack).ToArray();
            var unpackOutA = new byte[dim];
            var unpackOutB = new byte[dim];

            Bench("Int4DotProduct", dim,
                () => CheckAll(Ring, i => defaultVec.Int4DotProduct(i4a[i], i4b[i]) == simdVec.Int4DotProduct(i4a[i], i4b[i])),
                () => { int i = rIdx++ & (Ring - 1); return defaultVec.Int4DotProduct(i4a[i], i4b[i]); },
                () => { int i = rIdx++ & (Ring - 1); return simdVec.Int4DotProduct(i4a[i], i4b[i]); });

            Bench("Int4DotProductSinglePacked", dim,
                () => CheckAll(Ring, i => defaultVec.Int4DotProductSinglePacked(i4a[i], i4pb[i]) == simdVec.Int4DotProductSinglePacked(i4a[i], i4pb[i])),
                () => { int i = rIdx++ & (Ring - 1); return defaultVec.Int4DotProductSinglePacked(i4a[i], i4pb[i]); },
                () => { int i = rIdx++ & (Ring - 1); return simdVec.Int4DotProductSinglePacked(i4a[i], i4pb[i]); });

            Bench("Int4DotProductBothPacked", dim,
                () => CheckAll(Ring, i => defaultVec.Int4DotProductBothPacked(i4pa[i], i4pb[i]) == simdVec.Int4DotProductBothPacked(i4pa[i], i4pb[i])),
                () => { int i = rIdx++ & (Ring - 1); return defaultVec.Int4DotProductBothPacked(i4pa[i], i4pb[i]); },
                () => { int i = rIdx++ & (Ring - 1); return simdVec.Int4DotProductBothPacked(i4pa[i], i4pb[i]); });

            Bench("Int4SquareDistance", dim,
                () => CheckAll(Ring, i => defaultVec.Int4SquareDistance(i4a[i], i4b[i]) == simdVec.Int4SquareDistance(i4a[i], i4b[i])),
                () => { int i = rIdx++ & (Ring - 1); return defaultVec.Int4SquareDistance(i4a[i], i4b[i]); },
                () => { int i = rIdx++ & (Ring - 1); return simdVec.Int4SquareDistance(i4a[i], i4b[i]); });

            Bench("Int4SquareDistanceSinglePacked", dim,
                () => CheckAll(Ring, i => defaultVec.Int4SquareDistanceSinglePacked(i4a[i], i4pb[i]) == simdVec.Int4SquareDistanceSinglePacked(i4a[i], i4pb[i])),
                () => { int i = rIdx++ & (Ring - 1); return defaultVec.Int4SquareDistanceSinglePacked(i4a[i], i4pb[i]); },
                () => { int i = rIdx++ & (Ring - 1); return simdVec.Int4SquareDistanceSinglePacked(i4a[i], i4pb[i]); });

            Bench("Int4SquareDistanceBothPacked", dim,
                () => CheckAll(Ring, i => defaultVec.Int4SquareDistanceBothPacked(i4pa[i], i4pb[i]) == simdVec.Int4SquareDistanceBothPacked(i4pa[i], i4pb[i])),
                () => { int i = rIdx++ & (Ring - 1); return defaultVec.Int4SquareDistanceBothPacked(i4pa[i], i4pb[i]); },
                () => { int i = rIdx++ & (Ring - 1); return simdVec.Int4SquareDistanceBothPacked(i4pa[i], i4pb[i]); });

            Bench("Int4Unpack", dim,
                () => CheckAll(Ring, i =>
                {
                    defaultVec.Int4Unpack(i4pa[i], unpackOutA);
                    simdVec.Int4Unpack(i4pa[i], unpackOutB);
                    return unpackOutA.AsSpan().SequenceEqual(unpackOutB);
                }),
                () => { int i = rIdx++ & (Ring - 1); defaultVec.Int4Unpack(i4pa[i], unpackOutA); return unpackOutA[0]; },
                () => { int i = rIdx++ & (Ring - 1); simdVec.Int4Unpack(i4pa[i], unpackOutB); return unpackOutB[0]; });

            // Part 3: bit popcount kernels
            int bitDocLen = dim / 8;
            int dibitDocLen = dim / 4;
            int qLen = dim / 2;
            var bitD = MakeRing(Ring, () => RandomBytes(rng, bitDocLen));
            var bitQ = MakeRing(Ring, () => RandomBytes(rng, qLen));
            var dibitD = MakeRing(Ring, () => RandomBytes(rng, dibitDocLen));

            Bench("Int4BitDotProduct", dim,
                () => CheckAll(Ring, i => defaultVec.Int4BitDotProduct(bitQ[i], bitD[i]) == simdVec.Int4BitDotProduct(bitQ[i], bitD[i])),
                () => { int i = rIdx++ & (Ring - 1); return defaultVec.Int4BitDotProduct(bitQ[i], bitD[i]); },
                () => { int i = rIdx++ & (Ring - 1); return simdVec.Int4BitDotProduct(bitQ[i], bitD[i]); });

            Bench("Int4DibitDotProduct", dim,
                () => CheckAll(Ring, i => defaultVec.Int4DibitDotProduct(bitQ[i], dibitD[i]) == simdVec.Int4DibitDotProduct(bitQ[i], dibitD[i])),
                () => { int i = rIdx++ & (Ring - 1); return defaultVec.Int4DibitDotProduct(bitQ[i], dibitD[i]); },
                () => { int i = rIdx++ & (Ring - 1); return simdVec.Int4DibitDotProduct(bitQ[i], dibitD[i]); });

            Bench("XorBitCountInt", dim,
                () => CheckAll(Ring, i => ScalarXorBitCountInt(ba[i], bb[i]) == xorIntSimd(ba[i], bb[i])),
                () => { int i = rIdx++ & (Ring - 1); return ScalarXorBitCountInt(ba[i], bb[i]); },
                () => { int i = rIdx++ & (Ring - 1); return xorIntSimd(ba[i], bb[i]); });

            Bench("XorBitCountLong", dim,
                () => CheckAll(Ring, i => ScalarXorBitCountLong(ba[i], bb[i]) == xorLongSimd(ba[i], bb[i])),
                () => { int i = rIdx++ & (Ring - 1); return ScalarXorBitCountLong(ba[i], bb[i]); },
                () => { int i = rIdx++ & (Ring - 1); return xorLongSimd(ba[i], bb[i]); });

            // Part 4: FilterByScore + scalar quantization
            foreach (int pct in new[] { 10, 50, 90 })
            {
                string fname = $"FilterByScore({pct}%)";
                if (only.IsMatch(fname))
                {
                    int poolSize = Math.Clamp(1_048_576 / Math.Max(1, dim * 12), 64, 4096);
                    double minScore = 1.0 - pct / 100.0;
                    var tmplDocs = new int[dim];
                    var tmplScores = new double[dim];
                    for (int k = 0; k < dim; k++)
                    {
                        tmplDocs[k] = k * 3 + 1;
                        tmplScores[k] = rng.NextDouble();
                    }
                    var poolDocs = Enumerable.Range(0, poolSize).Select(_ => new int[dim]).ToArray();
                    var poolScores = Enumerable.Range(0, poolSize).Select(_ => new double[dim]).ToArray();
                    void ResetPool()
                    {
                        for (int p = 0; p < poolSize; p++)
                        {
                            tmplDocs.AsSpan().CopyTo(poolDocs[p]);
                            tmplScores.AsSpan().CopyTo(poolScores[p]);
                        }
                    }

                    long sink = 0;
                    BenchPool(fname, dim,
                        () =>
                        {
                            var d1 = (int[])tmplDocs.Clone();
                            var s1 = (double[])tmplScores.Clone();
                            var d2 = (int[])tmplDocs.Clone();
                            var s2 = (double[])tmplScores.Clone();
                            int n1 = defaultVec.FilterByScore(d1, s1, minScore, dim);
                            int n2 = simdVec.FilterByScore(d2, s2, minScore, dim);
                            return n1 == n2
                                && d1.AsSpan(0, n1).SequenceEqual(d2.AsSpan(0, n2))
                                && s1.AsSpan(0, n1).SequenceEqual(s2.AsSpan(0, n2));
                        },
                        (ps, batch) => TimeFilterPool(ps, ResetPool, batch),
                        () => { for (int p = 0; p < poolSize; p++) sink += defaultVec.FilterByScore(poolDocs[p], poolScores[p], minScore, dim); },
                        () => { for (int p = 0; p < poolSize; p++) sink += simdVec.FilterByScore(poolDocs[p], poolScores[p], minScore, dim); },
                        poolSize);
                    if (sink == long.MinValue) Console.WriteLine();
                }
            }

            float minQ = -0.73f, maxQ = 0.89f;
            float divisor = 255f;
            float scale = divisor / (maxQ - minQ);
            float alpha = (maxQ - minQ) / divisor;
            float newMinQ = minQ / 2f, newMaxQ = maxQ * 2f;
            float newScale = divisor / (newMaxQ - newMinQ);
            float newAlpha = (newMaxQ - newMinQ) / divisor;
            var fa = MakeRing(Ring, () => RandomFloats(rng, dim, minQ - 0.1f, maxQ + 0.1f));
            var qDestA = new byte[dim];
            var qDestB = new byte[dim];
            var qInputs = MakeRing(Ring, () =>
            {
                var src = RandomFloats(rng, dim, minQ, maxQ);
                var dst = new byte[dim];
                defaultVec.MinMaxScalarQuantize(src, dst, scale, alpha, minQ, maxQ);
                return dst;
            });

            Bench("MinMaxScalarQuantize", dim,
                () => CheckAll(Ring, i =>
                {
                    float c1 = defaultVec.MinMaxScalarQuantize(fa[i], qDestA, scale, alpha, minQ, maxQ);
                    float c2 = simdVec.MinMaxScalarQuantize(fa[i], qDestB, scale, alpha, minQ, maxQ);
                    return qDestA.AsSpan().SequenceEqual(qDestB) && FloatClose(c1, c2, dim);
                }),
                () => { int i = rIdx++ & (Ring - 1); return BitConverter.SingleToInt32Bits(defaultVec.MinMaxScalarQuantize(fa[i], qDestA, scale, alpha, minQ, maxQ)); },
                () => { int i = rIdx++ & (Ring - 1); return BitConverter.SingleToInt32Bits(simdVec.MinMaxScalarQuantize(fa[i], qDestB, scale, alpha, minQ, maxQ)); });

            Bench("RecalculateScalarQuantOffset", dim,
                () => CheckAll(Ring, i =>
                {
                    float c1 = defaultVec.RecalculateScalarQuantizationOffset(qInputs[i], alpha, minQ, newScale, newAlpha, newMinQ, newMaxQ);
                    float c2 = simdVec.RecalculateScalarQuantizationOffset(qInputs[i], alpha, minQ, newScale, newAlpha, newMinQ, newMaxQ);
                    return FloatClose(c1, c2, dim);
                }),
                () => { int i = rIdx++ & (Ring - 1); return BitConverter.SingleToInt32Bits(defaultVec.RecalculateScalarQuantizationOffset(qInputs[i], alpha, minQ, newScale, newAlpha, newMinQ, newMaxQ)); },
                () => { int i = rIdx++ & (Ring - 1); return BitConverter.SingleToInt32Bits(simdVec.RecalculateScalarQuantizationOffset(qInputs[i], alpha, minQ, newScale, newAlpha, newMinQ, newMaxQ)); });

            // Part 5: DocValuesRangeSupport
            var dvArr = new long[dim];
            for (int k = 0; k < dim; k++) dvArr[k] = rng.NextInt64(0, 1000);
            var dvVals = new ArrayLongValues(dvArr);
            var bsA = new FixedBitSet(dim);
            var bsB = new FixedBitSet(dim);

            foreach (int pct in new[] { 10, 50 })
            {
                long lo = 100;
                long hi = lo + pct * 10 - 1;
                Bench($"RangeIntoBitSet({pct}%)", dim,
                    () =>
                    {
                        bsA.Clear();
                        bsB.Clear();
                        defaultRange.RangeIntoBitSet(dvVals, 0, dim, lo, hi, bsA, 0);
                        simdRange.RangeIntoBitSet(dvVals, 0, dim, lo, hi, bsB, 0);
                        return bsA.GetBits().AsSpan().SequenceEqual(bsB.GetBits());
                    },
                    () => { bsA.Clear(); defaultRange.RangeIntoBitSet(dvVals, 0, dim, lo, hi, bsA, 0); return bsA.GetBits()[0]; },
                    () => { bsB.Clear(); simdRange.RangeIntoBitSet(dvVals, 0, dim, lo, hi, bsB, 0); return bsB.GetBits()[0]; });
            }

            foreach (int card in new[] { 2, 4 })
            {
                var snArr = new long[dim * card];
                var tmp = new long[card];
                for (int d = 0; d < dim; d++)
                {
                    for (int c = 0; c < card; c++) tmp[c] = rng.NextInt64(0, 1000);
                    Array.Sort(tmp);
                    tmp.CopyTo(snArr, d * card);
                }
                var snVals = new ArrayLongValues(snArr);
                long lo = 300;
                long hi = 500;
                Bench($"SortedNumericRange(c={card})", dim,
                    () =>
                    {
                        bsA.Clear();
                        bsB.Clear();
                        defaultRange.SortedNumericRangeIntoBitSet(snVals, 0, dim, card, lo, hi, bsA, 0);
                        simdRange.SortedNumericRangeIntoBitSet(snVals, 0, dim, card, lo, hi, bsB, 0);
                        return bsA.GetBits().AsSpan().SequenceEqual(bsB.GetBits());
                    },
                    () => { bsA.Clear(); defaultRange.SortedNumericRangeIntoBitSet(snVals, 0, dim, card, lo, hi, bsA, 0); return bsA.GetBits()[0]; },
                    () => { bsB.Clear(); simdRange.SortedNumericRangeIntoBitSet(snVals, 0, dim, card, lo, hi, bsB, 0); return bsB.GetBits()[0]; });
            }

            // Part 5: DocValuesBulkDecodeSupport
            foreach (int bpv in new[] { 8, 16, 24, 32, 40, 48, 56, 64 })
            {
                int bytesPerVal = bpv / 8;
                int pad = bpv == 24 ? 1 : (bpv is 40 or 48 or 56 ? 8 - bytesPerVal : 0);
                var raw = RandomBytes(rng, dim * bytesPerVal + pad);
                var outA = new long[dim];
                var outB = new long[dim];
                Bench($"BulkDecode({bpv}b)", dim,
                    () =>
                    {
                        defaultBulk.DecodeByteAligned(raw, 0, bpv, outA, 0, dim);
                        simdBulk.DecodeByteAligned(raw, 0, bpv, outB, 0, dim);
                        return outA.AsSpan().SequenceEqual(outB);
                    },
                    () => { defaultBulk.DecodeByteAligned(raw, 0, bpv, outA, 0, dim); return outA[0]; },
                    () => { simdBulk.DecodeByteAligned(raw, 0, bpv, outB, 0, dim); return outB[0]; });
            }
        }

        if (outFile != null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outFile))!);
            File.WriteAllLines(outFile, rows);
        }

        if (failures > 0)
        {
            Console.Error.WriteLine($"FAILED: {failures} kernel verification failure(s)");
            Environment.Exit(1);
        }
    }

    public static void Compare(string beforePath, string afterPath)
    {
        static Dictionary<(string Name, int Dim), (double Scalar, double Simd)> Load(string files) =>
            files.Split(',')
                .SelectMany(File.ReadLines)
                .Where(l => !string.IsNullOrWhiteSpace(l))
                .Select(l => l.Split('\t'))
                .GroupBy(r => (r[0], int.Parse(r[1])))
                .ToDictionary(
                    g => g.Key,
                    g => (
                        g.Min(r => double.Parse(r[2])),
                        g.Min(r => double.Parse(r[3]))));

        var before = Load(beforePath);
        var after = Load(afterPath);
        Console.WriteLine($"{"kernel",-34}{"dim",6}{"scalar",11}{"before",11}{"after",11}{"aft/bef",9}{"scl/aft",9}");
        foreach (var (key, now) in after)
        {
            if (!before.TryGetValue(key, out var was)) continue;
            double aftOverBef = was.Simd > 0 ? now.Simd / was.Simd : 0;
            double sclOverAft = now.Simd > 0 ? now.Scalar / now.Simd : 0;
            Console.WriteLine($"{key.Name,-34}{key.Dim,6}{now.Scalar,9:n1}ns{was.Simd,9:n1}ns{now.Simd,9:n1}ns{aftOverBef,8:n2}x{sclOverAft,8:n2}x");
        }
    }

    private static int VerifyBoundaries(
        IVectorUtilSupport def,
        IVectorUtilSupport simd,
        Func<byte[], byte[], int> xorIntSimd,
        Func<byte[], byte[], int> xorLongSimd,
        IDocValuesRangeSupport defRange,
        IDocValuesRangeSupport simdRange,
        IDocValuesBulkDecodeSupport defBulk,
        IDocValuesBulkDecodeSupport simdBulk,
        Regex only)
    {
        int failures = 0;
        void Check(string name, bool ok)
        {
            if (!only.IsMatch(name) || ok) return;
            Console.Error.WriteLine($"BOUNDARY FAIL: {name}");
            failures++;
        }

        int[] sizes = [0, 1, 2, 7, 15, 16, 17, 31, 32, 33, 63, 64, 65, 1024, 1536, 4096, 4098];
        var rng = new Random(12345);
        foreach (int n in sizes)
        {
            var a = new byte[n];
            var b = new byte[n];
            Array.Fill(a, unchecked((byte)sbyte.MinValue));
            Array.Fill(b, unchecked((byte)sbyte.MinValue));
            Check($"DotProduct(byte)/min-min/{n}", def.DotProduct(a, b) == simd.DotProduct(a, b));
            Check($"SquareDistance(byte)/min-min/{n}", def.SquareDistance(a, b) == simd.SquareDistance(a, b));
            Check($"Cosine(byte)/min-min/{n}", n == 0 || FloatClose(def.Cosine(a, b), simd.Cosine(a, b), n));
            Check($"Uint8DotProduct/128-128/{n}", def.Uint8DotProduct(a, b) == simd.Uint8DotProduct(a, b));
            Check($"Uint8SquareDistance/128-128/{n}", def.Uint8SquareDistance(a, b) == simd.Uint8SquareDistance(a, b));

            Array.Fill(b, (byte)sbyte.MaxValue);
            Check($"DotProduct(byte)/min-max/{n}", def.DotProduct(a, b) == simd.DotProduct(a, b));
            Check($"SquareDistance(byte)/min-max/{n}", def.SquareDistance(a, b) == simd.SquareDistance(a, b));
            Check($"Cosine(byte)/min-max/{n}", n == 0 || FloatClose(def.Cosine(a, b), simd.Cosine(a, b), n));

            Array.Fill(a, (byte)255);
            Array.Fill(b, (byte)255);
            Check($"Uint8DotProduct/255-255/{n}", def.Uint8DotProduct(a, b) == simd.Uint8DotProduct(a, b));
            Check($"Uint8SquareDistance/255-255/{n}", def.Uint8SquareDistance(a, b) == simd.Uint8SquareDistance(a, b));
            Array.Fill(b, (byte)0);
            Check($"Uint8SquareDistance/255-0/{n}", def.Uint8SquareDistance(a, b) == simd.Uint8SquareDistance(a, b));

            if (n > 0 && n % 2 == 0)
            {
                Array.Fill(a, (byte)15);
                Array.Fill(b, (byte)15);
                var pa = Pack(a);
                var pb = Pack(b);
                Check($"Int4DotProduct/15-15/{n}", def.Int4DotProduct(a, b) == simd.Int4DotProduct(a, b));
                Check($"Int4DotProductSinglePacked/15-15/{n}", def.Int4DotProductSinglePacked(a, pb) == simd.Int4DotProductSinglePacked(a, pb));
                Check($"Int4DotProductBothPacked/15-15/{n}", def.Int4DotProductBothPacked(pa, pb) == simd.Int4DotProductBothPacked(pa, pb));
                Array.Fill(b, (byte)0);
                pb = Pack(b);
                Check($"Int4SquareDistance/15-0/{n}", def.Int4SquareDistance(a, b) == simd.Int4SquareDistance(a, b));
                Check($"Int4SquareDistanceSinglePacked/15-0/{n}", def.Int4SquareDistanceSinglePacked(a, pb) == simd.Int4SquareDistanceSinglePacked(a, pb));
                Check($"Int4SquareDistanceBothPacked/15-0/{n}", def.Int4SquareDistanceBothPacked(pa, pb) == simd.Int4SquareDistanceBothPacked(pa, pb));

                var u1 = new byte[n];
                var u2 = new byte[n];
                def.Int4Unpack(pa, u1);
                simd.Int4Unpack(pa, u2);
                Check($"Int4Unpack/15/{n}", u1.AsSpan().SequenceEqual(u2));
            }

            if (n > 0)
            {
                var d = new byte[n];
                var q = new byte[n * 4];
                Array.Fill(d, (byte)0xFF);
                Array.Fill(q, (byte)0xFF);
                Check($"Int4BitDotProduct/FF/{n}", def.Int4BitDotProduct(q, d) == simd.Int4BitDotProduct(q, d));
                if (n % 2 == 0)
                {
                    var qd = new byte[n * 2];
                    Array.Fill(qd, (byte)0xFF);
                    Check($"Int4DibitDotProduct/FF/{n}", def.Int4DibitDotProduct(qd, d) == simd.Int4DibitDotProduct(qd, d));
                }

                var xa = RandomBytes(rng, n);
                var xb = RandomBytes(rng, n);
                Check($"XorBitCountInt/{n}", ScalarXorBitCountInt(xa, xb) == xorIntSimd(xa, xb));
                Check($"XorBitCountLong/{n}", ScalarXorBitCountLong(xa, xb) == xorLongSimd(xa, xb));
            }

            // Borderline float rounding check for MinMaxScalarQuantize (0.49999997f + 0.5f == 1.0f in float32!)
            if (n > 0 && only.IsMatch("MinMaxScalarQuantize"))
            {
                var v = new float[n];
                for (int i = 0; i < n; i++)
                    v[i] = (i & 3) switch { 0 => 0.49999997f, 1 => 0.5f, 2 => 1.5f, _ => 2.5f };
                var d1 = new byte[n];
                var d2 = new byte[n];
                float c1 = def.MinMaxScalarQuantize(v, d1, 1f, 1f, 0f, 127f);
                float c2 = simd.MinMaxScalarQuantize(v, d2, 1f, 1f, 0f, 127f);
                Check($"MinMaxScalarQuantize/half-edge/{n}", d1.AsSpan().SequenceEqual(d2) && FloatClose(c1, c2, n));
            }
        }

        // DocValues boundary checks (extremes + non-zero offsets)
        long[] ext = [long.MinValue, long.MinValue + 1, -1, 0, 1, 50, 100, long.MaxValue - 1, long.MaxValue, -100, 100, 0, -5, 5, 42, 42];
        var extVals = new ArrayLongValues(ext);
        var bs1 = new FixedBitSet(32);
        var bs2 = new FixedBitSet(32);
        defRange.RangeIntoBitSet(extVals, 2, 15, long.MinValue, long.MaxValue, bs1, 2);
        simdRange.RangeIntoBitSet(extVals, 2, 15, long.MinValue, long.MaxValue, bs2, 2);
        Check("RangeIntoBitSet/extremes", bs1.GetBits().AsSpan().SequenceEqual(bs2.GetBits()));

        foreach (int bpv in new[] { 8, 16, 24, 32, 40, 48, 56, 64 })
        {
            int b = bpv / 8;
            int pad = bpv == 24 ? 1 : (bpv is 40 or 48 or 56 ? 8 - b : 0);
            var raw = RandomBytes(rng, 3 + 37 * b + pad);
            var o1 = new long[42];
            var o2 = new long[42];
            defBulk.DecodeByteAligned(raw, 3, bpv, o1, 5, 37);
            simdBulk.DecodeByteAligned(raw, 3, bpv, o2, 5, 37);
            Check($"BulkDecode({bpv}b)/offset-37", o1.AsSpan().SequenceEqual(o2));
        }

        return failures;
    }

    private static double TimeOp(Func<long> op)
    {
        var clock = Stopwatch.StartNew();
        int calls = 0;
        long sink = 0;
        while (clock.Elapsed.TotalMilliseconds < 150 || calls < 2000)
        {
            sink += op();
            calls++;
        }

        clock.Restart();
        int probe = 256;
        for (int i = 0; i < probe; i++) sink += op();
        double estSec = clock.Elapsed.TotalSeconds / probe;
        int inner = Math.Clamp((int)(0.008 / Math.Max(estSec, 1e-10)), 16, 2_000_000);

        var rounds = new double[15];
        for (int r = 0; r < rounds.Length; r++)
        {
            clock.Restart();
            for (int i = 0; i < inner; i++) sink += op();
            rounds[r] = clock.Elapsed.TotalNanoseconds / inner;
        }

        if (sink == long.MinValue) Console.WriteLine();
        return rounds.Min();
    }

    private static double TimeFilterPool(int poolSize, Action reset, Action batch)
    {
        var clock = Stopwatch.StartNew();
        int calls = 0;
        while (clock.Elapsed.TotalMilliseconds < 150 || calls < 2000)
        {
            reset();
            batch();
            calls += poolSize;
        }

        var rounds = new double[15];
        for (int r = 0; r < rounds.Length; r++)
        {
            reset();
            clock.Restart();
            batch();
            rounds[r] = clock.Elapsed.TotalNanoseconds / poolSize;
        }

        return rounds.Min();
    }

    private static int ScalarXorBitCountInt(byte[] a, byte[] b)
    {
        int distance = 0, i = 0;
        for (int upperBound = a.Length & -sizeof(int); i < upperBound; i += sizeof(int))
            distance += BitOperations.PopCount((uint)((int)BitUtil.VH_NATIVE_INT.Get(a, i) ^ (int)BitUtil.VH_NATIVE_INT.Get(b, i)));
        for (; i < a.Length; i++)
            distance += BitOperations.PopCount((uint)((a[i] ^ b[i]) & 0xFF));
        return distance;
    }

    private static int ScalarXorBitCountLong(byte[] a, byte[] b)
    {
        int distance = 0, i = 0;
        for (int upperBound = a.Length & -sizeof(long); i < upperBound; i += sizeof(long))
            distance += BitOperations.PopCount((ulong)((long)BitUtil.VH_NATIVE_LONG.Get(a, i) ^ (long)BitUtil.VH_NATIVE_LONG.Get(b, i)));
        for (; i < a.Length; i++)
            distance += BitOperations.PopCount((uint)((a[i] ^ b[i]) & 0xFF));
        return distance;
    }

    private static bool FloatClose(float expected, float actual, int dim)
    {
        double tol = 1E-5 * dim;
        tol = Math.Max(tol, tol * Math.Max(Math.Abs(expected), Math.Abs(actual)));
        return Math.Abs((double)expected - actual) <= tol;
    }

    private static bool CheckAll(int count, Func<int, bool> pred)
    {
        for (int i = 0; i < count; i++)
            if (!pred(i)) return false;
        return true;
    }

    private static T[] MakeRing<T>(int count, Func<T> make)
    {
        var arr = new T[count];
        for (int i = 0; i < count; i++) arr[i] = make();
        return arr;
    }

    private static byte[] RandomBytes(Random rng, int len)
    {
        var buf = new byte[len];
        rng.NextBytes(buf);
        return buf;
    }

    private static byte[] RandomInt4Bytes(Random rng, int len)
    {
        var buf = new byte[len];
        for (int i = 0; i < len; i++) buf[i] = (byte)rng.Next(16);
        return buf;
    }

    private static float[] RandomFloats(Random rng, int len, float min, float max)
    {
        var buf = new float[len];
        for (int i = 0; i < len; i++) buf[i] = rng.NextSingle() * (max - min) + min;
        return buf;
    }

    private static byte[] Pack(byte[] unpacked)
    {
        int len = (unpacked.Length + 1) / 2;
        var packed = new byte[len];
        for (int i = 0; i < len; i++)
            packed[i] = (byte)((unpacked[i] << 4) | unpacked[len + i]);
        return packed;
    }

    private sealed class ArrayLongValues(long[] values) : LongValues
    {
        public override long Get(long index) => values[index];
    }
}
