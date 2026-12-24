using System.Globalization;
using System.Text;
using Lucene.Support;

namespace SupportCheck;

internal static class Group5StreamsOptional
{
    public static void Run(CheckOut @out)
    {
        CheckStreamCore(@out);
        CheckPrimitiveStreams(@out);
        CheckOptionals(@out);
        CheckCollectors(@out);
    }

    private static void MixNormDouble(CheckOut @out, double d) =>
        @out.Mix(double.IsNaN(d) ? 0x7FF8000000000000L : BitConverter.DoubleToInt64Bits(d));

    private static void MixNormFloat(CheckOut @out, float f) =>
        @out.Mix(float.IsNaN(f) ? 0x7FC00000 : BitConverter.SingleToInt32Bits(f));

    private static string FmtList(List<string> list) => "[" + string.Join('|', list) + "]";

    private static string FmtIntArr(int[] arr) => "[" + string.Join('|', arr) + "]";

    private static string FmtLongArr(long[] arr) => "[" + string.Join('|', arr) + "]";

    private static void CheckStreamCore(CheckOut @out)
    {
        @out.Section("StreamCore");

        int fCalls = 0;
        int mCalls = 0;
        Stream<int> lazy = Stream<int>.Of(1, 2, 3, 4, 5)
            .Filter(x => { fCalls++; return x % 2 == 0; })
            .Map(x => { mCalls++; return x * 10; });
        @out.Line("lazy.before", fCalls + ":" + mCalls);
        List<int> lazyRes = lazy.ToList();
        @out.Line("lazy.after", fCalls + ":" + mCalls + ":" + lazyRes.Count);

        int limCalls = 0;
        List<int> limRes = Stream<int>.Of(1, 2, 3, 4, 5, 6)
            .Filter(x => { limCalls++; return x % 2 == 0; })
            .Limit(2)
            .ToList();
        @out.Line("limit.short", limCalls + ":" + limRes[0] + "," + limRes[1]);

        int ffCalls = 0;
        Optional<int> ffRes = Stream<int>.Of(1, 2, 3, 4)
            .Filter(x => { ffCalls++; return x == 2; })
            .FindFirst();
        @out.Line("findFirst.short", ffCalls + ":" + ffRes.OrElseThrow());

        int anyCalls = 0;
        bool anyRes = Stream<int>.Of(1, 2, 3, 4).AnyMatch(x => { anyCalls++; return x == 2; });
        @out.Line("anyMatch.short", anyCalls + ":" + anyRes.ToString().ToLowerInvariant());

        int allCalls = 0;
        bool allRes = Stream<int>.Of(2, 3, 4, 5).AllMatch(x => { allCalls++; return x % 2 == 0; });
        @out.Line("allMatch.short", allCalls + ":" + allRes.ToString().ToLowerInvariant());

        int noneCalls = 0;
        bool noneRes = Stream<int>.Of(1, 2, 3, 4).NoneMatch(x => { noneCalls++; return x == 2; });
        @out.Line("noneMatch.short", noneCalls + ":" + noneRes.ToString().ToLowerInvariant());
        @out.Count(7);

        @out.Line("emptyStr.ff", Stream<string>.Of().FindFirst().IsPresent());
        @out.Line("emptyStr.fa", Stream<string>.Of().FindAny().IsPresent());
        @out.Line("emptyStr.min", Stream<string>.Of().Min(StringComparer.Ordinal).IsPresent());
        @out.Line("emptyStr.max", Stream<string>.Of().Max(StringComparer.Ordinal).IsPresent());
        @out.Line("emptyStr.cnt", Stream<string>.Of().Count());
        @out.Line("emptyStr.all", Stream<string>.Of().AllMatch(_ => false));
        @out.Line("emptyStr.any", Stream<string>.Of().AnyMatch(_ => true));
        @out.Line("emptyStr.none", Stream<string>.Of().NoneMatch(_ => true));
        @out.Line("emptyStr.red", Stream<string>.Of().Reduce("seed", (a, b) => a + b));
        @out.Line("emptyStr.list", Stream<string>.Of().ToList().Count);
        @out.Line("emptyStr.arr", Stream<string>.Of().ToArray().Length);

        @out.Line("emptyInt.ff", Stream<int>.Of().FindFirst().IsPresent());
        @out.Line("emptyInt.fa", Stream<int>.Of().FindAny().IsPresent());
        @out.Line("emptyInt.min", Stream<int>.Of().Min(Comparer<int>.Default).IsPresent());
        @out.Line("emptyInt.max", Stream<int>.Of().Max(Comparer<int>.Default).IsPresent());
        @out.Line("emptyInt.cnt", Stream<int>.Of().Count());
        @out.Line("emptyInt.all", Stream<int>.Of().AllMatch(_ => false));
        @out.Line("emptyInt.any", Stream<int>.Of().AnyMatch(_ => true));
        @out.Line("emptyInt.none", Stream<int>.Of().NoneMatch(_ => true));
        @out.Count(19);

        @out.Line("nullFirst.ff", @out.Catch(() => Stream<string>.Of(null!, "a").FindFirst()));
        @out.Line("nullFirst.fa", @out.Catch(() => Stream<string>.Of(null!, "a").FindAny()));

        @out.Line("skip.neg", @out.Catch(() => Stream<string>.Of("a").Skip(-1)));
        @out.Line("limit.neg", @out.Catch(() => Stream<string>.Of("a").Limit(-1)));
        @out.Line("skip.0", FmtList(Stream<string>.Of("a", "b").Skip(0).ToList()));
        @out.Line("skip.big", FmtList(Stream<string>.Of("a", "b").Skip(10).ToList()));
        @out.Line("limit.0", FmtList(Stream<string>.Of("a", "b").Limit(0).ToList()));
        @out.Line("limit.big", FmtList(Stream<string>.Of("a", "b").Limit(10).ToList()));
        @out.Count(4);

        @out.Line("distinct", FmtList(Stream<string>.Of("b", "a", "b", "c", "a").Distinct().ToList()));
        @out.Line("sorted.str", FmtList(Stream<string>.Of("b", "A", "a", "B").Sorted().ToList()));
        foreach (double d in Stream<double>.Of(double.NaN, 1.0, 0.0, -0.0, -1.0).Sorted().ToList())
        {
            MixNormDouble(@out, d);
            @out.Count();
        }
        @out.DigestLine("sorted.double");
        foreach (float f in Stream<float>.Of(float.NaN, 1.0f, 0.0f, -0.0f, -1.0f).Sorted().ToList())
        {
            MixNormFloat(@out, f);
            @out.Count();
        }
        @out.DigestLine("sorted.float");
        @out.Line("sorted.stable", FmtList(
            Stream<string>.Of("a1", "b1", "a2", "b2", "a3")
                .Sorted(Comparer<string>.Create((a, b) => a[0].CompareTo(b[0])))
                .ToList()));
        @out.Count(3);

        @out.Line("flatMap.null", FmtList(Stream<string>.Of("a", "b", "c")
            .FlatMap(s => s == "b" ? null! : Stream<string>.Of(s, s.ToUpperInvariant()))
            .ToList()));
        @out.Line("flatMapToInt", FmtIntArr(Stream<int>.Of(1, 2, 3)
            .FlatMapToInt(x => x == 2 ? null! : IntStream.Of(x, x + 10))
            .ToArray()));
        @out.Line("flatMapToLong", FmtLongArr(Stream<int>.Of(1, 2)
            .FlatMapToLong(x => x == 2 ? null! : Stream<long>.Of(x, x + 100L))
            .ToArray()));
        double[] fmd = Stream<int>.Of(1, 2)
            .FlatMapToDouble(x => x == 2 ? null! : Stream<double>.Of(x * 0.5, x * 1.5))
            .ToArray();
        foreach (double d in fmd)
        {
            MixNormDouble(@out, d);
            @out.Count();
        }
        @out.DigestLine("flatMapToDouble");
        @out.Line("mapToInt", FmtIntArr(Stream<string>.Of("a", "bbb").MapToInt(s => s.Length).ToArray()));
        @out.Line("mapToLong", FmtLongArr(Stream<string>.Of("a", "bbb").MapToLong(s => s.Length).ToArray()));
        double[] mtd = Stream<int>.Of(1, 2).MapToDouble(x => x * 0.25).ToArray();
        foreach (double d in mtd)
        {
            MixNormDouble(@out, d);
            @out.Count();
        }
        @out.DigestLine("mapToDouble");
        @out.Line("concat", FmtList(Stream<string>.Concat(Stream<string>.Of("a"), Stream<string>.Of("b", "c")).ToList()));
        @out.Line("ofNullable.null", Stream<string>.OfNullable(null!).Count());
        @out.Line("ofNullable.val", Stream<string>.OfNullable("x").FindFirst().OrElseThrow());
        var fe = new StringBuilder();
        Stream<string>.Of("x", "y").ForEach(s => fe.Append(s));
        Stream<string>.Of("z", "w").ForEachOrdered(s => fe.Append(s));
        @out.Line("forEach", fe.ToString());
        @out.Line("streamSupport", FmtList(StreamSupport.Stream(new List<string> { "p", "q" }, false).ToList()));
        @out.Count(10);

        @out.Line("reuse.afterTerm", @out.Catch(() =>
        {
            Stream<string> s = Stream<string>.Of("a");
            s.Count();
            s.Count();
        }));
        @out.Line("reuse.afterInter", @out.Catch(() =>
        {
            Stream<string> s = Stream<string>.Of("a");
            s.Filter(_ => true);
            s.Filter(_ => false);
        }));
        @out.Line("reuse.afterClose", @out.Catch(() =>
        {
            Stream<string> s = Stream<string>.Of("a");
            s.Dispose();
            s.Count();
        }));
        @out.Line("close.twice", @out.Catch(() =>
        {
            Stream<string> s = Stream<string>.Of("a");
            s.Dispose();
            s.Dispose();
        }));

        @out.Line("null.of", @out.Catch(() => Stream<string>.Of(null!)));
        @out.Line("null.filter", @out.Catch(() => Stream<string>.Of().Filter(null!)));
        @out.Line("null.map", @out.Catch(() => Stream<string>.Of().Map<string>(null!)));
        @out.Line("null.flatMap", @out.Catch(() => Stream<string>.Of().FlatMap<string>(null!)));
        @out.Line("null.sorted", @out.Catch(() => Stream<string>.Of().Sorted(null!)));
        @out.Line("null.min", @out.Catch(() => Stream<string>.Of().Min(null!)));
        @out.Line("null.max", @out.Catch(() => Stream<string>.Of().Max(null!)));
        @out.Line("null.forEach", @out.Catch(() => Stream<string>.Of().ForEach(null!)));
        @out.Line("null.anyMatch", @out.Catch(() => Stream<string>.Of().AnyMatch(null!)));
        @out.Line("null.allMatch", @out.Catch(() => Stream<string>.Of().AllMatch(null!)));
        @out.Line("null.noneMatch", @out.Catch(() => Stream<string>.Of().NoneMatch(null!)));
        @out.Line("null.collect", @out.Catch(() => Stream<string>.Of().Collect<List<string>>(null!)));

        @out.EndSection("StreamCore");
    }

    private static void CheckPrimitiveStreams(CheckOut @out)
    {
        @out.Section("PrimitiveStreams");

        @out.Line("int.range", FmtIntArr(IntStream.Range(0, 5).ToArray()));
        @out.Line("int.rangeEmpty", FmtIntArr(IntStream.Range(5, 5).ToArray()));
        @out.Line("int.rangeRev", FmtIntArr(IntStream.Range(5, 2).ToArray()));
        @out.Line("int.rangeNeg", FmtIntArr(IntStream.Range(-3, 2).ToArray()));
        @out.Line("int.concatSort", FmtIntArr(IntStream.Concat(IntStream.Of(3, 1), IntStream.Of(2)).Sorted().ToArray()));
        @out.Line("int.limit", FmtIntArr(IntStream.Range(0, 10).Limit(3).ToArray()));
        @out.Line("int.limitNeg", @out.Catch(() => IntStream.Of(1).Limit(-1)));
        @out.Line("int.boxed", FmtList(IntStream.Of(1, 2).Boxed().Map(i => i.ToString(CultureInfo.InvariantCulture)).ToList()));
        @out.Line("int.mapToObj", FmtList(IntStream.Of(4, 5).MapToObj(i => "n" + i).ToList()));
        @out.Line("int.map", FmtIntArr(IntStream.Of(1, 2, 3).Map(i => i * 2).ToArray()));
        var ife = new StringBuilder();
        IntStream.Of(7, 8).ForEach(i => ife.Append(i));
        @out.Line("int.forEach", ife.ToString());
        @out.Line("int.noneMatch", IntStream.Of(1, 2, 3).NoneMatch(i => i == 9));
        @out.Line("int.faEmpty", IntStream.Of().FindAny()!.IsPresent());
        @out.Line("int.faNonEmpty", IntStream.Of(7, 8).FindAny()!.OrElseThrow());
        @out.Line("int.minEmpty", IntStream.Of().Min().IsPresent());
        @out.Line("int.min", IntStream.Of(5, -2, 9).Min().OrElseThrow());
        @out.Line("int.maxEmpty", IntStream.Of().Max().IsPresent());
        @out.Line("int.max", IntStream.Of(5, -2, 9).Max().OrElseThrow());
        @out.Line("int.sumWrapMax", IntStream.Of(int.MaxValue, 1).Sum());
        @out.Line("int.sumWrapMin", IntStream.Of(int.MinValue, -1).Sum());
        @out.Line("int.reuse", @out.Catch(() =>
        {
            IntStream s = IntStream.Of(1);
            s.Sum();
            s.Sum();
        }));
        @out.Count(19);

        var rng = new Rng(0x5151_0001L);
        for (int i = 0; i < 20; i++)
        {
            int len = rng.NextInt(15);
            int[] arr = new int[len];
            for (int j = 0; j < len; j++) arr[j] = rng.NextInt();
            OptionalInt mn = IntStream.Of(arr).Min();
            Optional<int> mx = IntStream.Of(arr).Max();
            @out.Mix(mn.IsPresent());
            if (mn.IsPresent()) @out.Mix(mn.OrElseThrow());
            @out.Mix(mx.IsPresent());
            if (mx.IsPresent()) @out.Mix(mx.OrElseThrow());
            @out.Mix(IntStream.Of(arr).Sum());
            @out.Count();
        }
        @out.DigestLine("int.rand");

        @out.Line("long.concatSort", FmtLongArr(LongStream.Concat(LongStream.Of(3L, 1L), LongStream.Of(2L)).Filter(x => x > 0).Sorted().ToArray()));
        @out.Line("long.boxed", FmtList(LongStream.Of(1L, 2L).Boxed().Map(l => l.ToString(CultureInfo.InvariantCulture)).ToList()));
        @out.Line("long.mapToObj", FmtList(LongStream.Of(9L).MapToObj(l => "L" + l).ToList()));
        @out.Line("long.cnt", LongStream.Of(1L, 2L, 3L).Count());
        var lfe = new StringBuilder();
        LongStream.Of(4L, 5L).ForEach(l => lfe.Append(l));
        @out.Line("long.forEach", lfe.ToString());
        @out.Line("long.minEmpty", LongStream.Of().Min().IsPresent());
        @out.Line("long.min", LongStream.Of(5L, -2L, 9L).Min().OrElseThrow());
        @out.Line("long.maxEmpty", LongStream.Of().Max().IsPresent());
        @out.Line("long.max", LongStream.Of(5L, -2L, 9L).Max().OrElseThrow());
        @out.Line("long.sumWrap", LongStream.Of(long.MaxValue, 1L).Sum());
        @out.Line("long.statsStr", LongStream.Of(10L, 20L).SummaryStatistics().ToString());
        @out.Line("dbl.statsStr", new DoubleStream([1.5, 2.5]).SummaryStatistics().ToString());
        @out.Count(2);
        var avgEmpty = LongStream.Of().Average();
        @out.Line("long.avgEmpty", avgEmpty.IsPresent());
        @out.Line("long.avgEmptyThrow", @out.Catch(() => LongStream.Of().Average().OrElseThrow()));
        MixNormDouble(@out, LongStream.Of(1L, 2L).Average().OrElseThrow());
        MixNormDouble(@out, LongStream.Of(10L, 20L, 31L).Average().OrElseThrow());
        @out.DigestLine("long.avg");
        LongSummaryStatistics lssEmpty = LongStream.Of().SummaryStatistics();
        @out.Mix(lssEmpty.Count);
        @out.Mix(lssEmpty.Sum);
        @out.Mix(lssEmpty.Min);
        @out.Mix(lssEmpty.Max);
        MixNormDouble(@out, lssEmpty.Average);
        LongSummaryStatistics lss = LongStream.Of(long.MaxValue, 2L).SummaryStatistics();
        @out.Mix(lss.Count);
        @out.Mix(lss.Sum);
        @out.Mix(lss.Min);
        @out.Mix(lss.Max);
        MixNormDouble(@out, lss.Average);
        @out.DigestLine("long.stats");
        @out.Line("long.reuse", @out.Catch(() =>
        {
            LongStream s = LongStream.Of(1L);
            s.Sum();
            s.Count();
        }));
        @out.Count(15);

        @out.Line("dbl.cnt", new DoubleStream([1.0, 2.0, 3.0]).Filter(d => d > 1.0).Map(d => d * 2.0).Count());
        double[] dSums =
        [
            new DoubleStream([]).Sum(),
            new DoubleStream([-0.0]).Sum(),
            new DoubleStream([-0.0, -0.0]).Sum(),
            new DoubleStream([double.NaN, 1.0]).Sum(),
            new DoubleStream([double.PositiveInfinity, 1.0]).Sum(),
            new DoubleStream([double.NegativeInfinity, 1.0]).Sum(),
            new DoubleStream([double.PositiveInfinity, double.NegativeInfinity]).Sum(),
            new DoubleStream([1e16, 1.0, -1e16]).Sum(),
            new DoubleStream([1.0, 1e-16, 1e-16, 1e-16, 1e-16]).Sum(),
        ];
        foreach (double d in dSums)
        {
            MixNormDouble(@out, d);
            @out.Count();
        }
        @out.DigestLine("dbl.sums");

        double[][] dStatInputs =
        [
            [],
            [-0.0],
            [1.0, 2.0, 3.0],
            [double.NaN, 1.0],
            [double.PositiveInfinity, -1.0],
            [1e16, 1.0, -1e16],
        ];
        foreach (double[] arr in dStatInputs)
        {
            DoubleSummaryStatistics dss = new DoubleStream(arr).SummaryStatistics();
            @out.Mix(dss.Count);
            MixNormDouble(@out, dss.Sum);
            MixNormDouble(@out, dss.Min);
            MixNormDouble(@out, dss.Max);
            MixNormDouble(@out, dss.Average);
            @out.Count();
        }
        @out.DigestLine("dbl.stats");
        @out.Line("dbl.reuse", @out.Catch(() =>
        {
            var s = new DoubleStream([1.0]);
            s.Sum();
            s.Count();
        }));
        @out.Count(1);

        @out.EndSection("PrimitiveStreams");
    }

    private static void CheckOptionals(CheckOut @out)
    {
        @out.Section("Optionals");

        Optional<string> emptyStr = Optional<string>.Empty();
        Optional<string> presStr = Optional<string>.Of("hi");
        Optional<int> emptyInt = Optional<int>.Empty();
        Optional<int> presInt = Optional<int>.Of(0);

        @out.Line("opt.ofNull", @out.Catch(() => Optional<string>.Of(null)));
        @out.Line("opt.ofNullableNull", Optional<string>.OfNullable<string>(null!).IsPresent());
        @out.Line("opt.ofNullableVal", Optional<string>.OfNullable("ok").OrElse("no"));
        @out.Line("opt.ofNullableIntNull", Optional<int>.OfNullable<int>((int?)null).IsPresent());
        @out.Line("opt.ofNullableInt0", Optional<int>.OfNullable<int>((int?)0).IsPresent().ToString().ToLowerInvariant() + ":" + Optional<int>.OfNullable<int>((int?)0).OrElse(9));
        @out.Line("opt.emptyFlags", $"{emptyStr.IsPresent()}:{emptyStr.IsEmpty()}:{presStr.IsPresent()}:{presStr.IsEmpty()}".ToLowerInvariant());
        @out.Line("opt.getEmpty", @out.Catch(() => emptyStr.Get()));
        @out.Line("opt.getPres", presStr.Get());
        @out.Line("opt.orElse", emptyStr.OrElse("d") + ":" + presStr.OrElse("d"));
        @out.Line("opt.orElseThrowEmpty", @out.Catch(() => emptyStr.OrElseThrow()));
        int supCalls = 0;
        @out.Line("opt.orElseThrowPresLazy", presStr.OrElseThrow(() => { supCalls++; return new InvalidOperationException(); }) + ":" + supCalls);
        @out.Line("opt.orElseThrowSup", @out.Catch(() => emptyStr.OrElseThrow(() => { supCalls++; return new InvalidOperationException("boom"); })));
        @out.Line("opt.orElseThrowSupCalled", supCalls);
        @out.Line("opt.orElseThrowNullSup", @out.Catch(() => emptyStr.OrElseThrow(null!)));
        @out.Line("opt.filter", $"{presStr.Filter(s => s.Length == 2).IsPresent()}:{presStr.Filter(s => s.Length == 5).IsPresent()}:{emptyStr.Filter(_ => true).IsPresent()}".ToLowerInvariant());
        @out.Line("opt.filterNullEmpty", @out.Catch(() => emptyStr.Filter(null!)));
        @out.Line("opt.map", presStr.Map(s => s + "!").OrElse("x") + ":" + presStr.Map<string>(_ => null!).IsPresent().ToString().ToLowerInvariant() + ":" + emptyStr.Map(s => s).IsPresent().ToString().ToLowerInvariant());
        @out.Line("opt.mapNullEmpty", @out.Catch(() => emptyStr.Map<string>(null!)));
        @out.Line("opt.eq", $"{emptyStr.Equals(Optional<string>.Empty())}:{presStr.Equals(Optional<string>.Of("hi"))}:{presStr.Equals(Optional<string>.Of("lo"))}:{presInt.Equals(emptyInt)}".ToLowerInvariant());
        @out.Line("opt.hash", $"{emptyStr.GetHashCode() == 0}:{presStr.GetHashCode() == "hi".GetHashCode()}:{presInt.GetHashCode() == 0}".ToLowerInvariant());
        @out.Line("opt.str", emptyStr.ToString() + "|" + presStr.ToString() + "|" + presInt.ToString());
        @out.Count(16);

        var oiEmpty = new OptionalInt(null);
        var oiZero = new OptionalInt(0);
        var oiMin = new OptionalInt(int.MinValue);
        OptionalLong olEmpty = OptionalLong.Empty();
        OptionalLong olVal = OptionalLong.Of(42L);
        OptionalLong olOne = OptionalLong.Of(1L);
        var oiOne = new OptionalInt(1);

        @out.Line("oi.flags", $"{oiEmpty.IsPresent()}:{oiEmpty.IsEmpty()}:{oiZero.IsPresent()}:{oiZero.IsEmpty()}".ToLowerInvariant());
        @out.Line("oi.orElse", oiEmpty.OrElse(7) + ":" + oiMin.OrElse(7));
        int oiSup = 0;
        @out.Line("oi.orElseGet", oiZero.OrElseGet(() => { oiSup++; return 5; }) + ":" + oiEmpty.OrElseGet(() => { oiSup++; return 5; }) + ":" + oiSup);
        @out.Line("oi.orElseThrowEmpty", @out.Catch(() => oiEmpty.OrElseThrow()));
        @out.Line("oi.eqHashStr", $"{oiEmpty.Equals(new OptionalInt(null))}:{oiOne.Equals(new OptionalInt(1))}:{oiOne.Equals(olOne)}:{oiEmpty.GetHashCode() == 0}:{oiZero.GetHashCode() == 0}:{oiEmpty}|{oiZero}".Replace("True", "true").Replace("False", "false"));

        @out.Line("ol.flags", $"{olEmpty.IsPresent()}:{olEmpty.IsEmpty()}:{olVal.IsPresent()}:{olVal.IsEmpty()}".ToLowerInvariant());
        @out.Line("ol.get", olVal.GetAsLong() + ":" + @out.Catch(() => olEmpty.GetAsLong()));
        @out.Line("ol.orElse", olEmpty.OrElse(-1L) + ":" + olVal.OrElse(-1L));
        int olSup = 0;
        @out.Line("ol.orElseGet", olVal.OrElseGet(() => { olSup++; return 9L; }) + ":" + olEmpty.OrElseGet(() => { olSup++; return 9L; }) + ":" + olSup);
        @out.Line("ol.orElseThrowEmpty", @out.Catch(() => olEmpty.OrElseThrow()));
        @out.Line("ol.eqHashStr", $"{olEmpty.Equals(OptionalLong.Empty())}:{olVal.Equals(OptionalLong.Of(42L))}:{olEmpty.GetHashCode() == 0}:{olVal.GetHashCode() == 42L.GetHashCode()}:{olEmpty}|{olVal}".Replace("True", "true").Replace("False", "false"));
        @out.Count(9);

        @out.EndSection("Optionals");
    }

    private static void CheckCollectors(CheckOut @out)
    {
        @out.Section("CollectorsSection");

        @out.Line("toList.empty", Stream<string>.Of().Collect(Collectors.ToList<string>()).Count);
        @out.Line("toList.vals", FmtList(Stream<string>.Of("a", "b", "a").Collect(Collectors.ToList<string>())));
        HashSet<string> set = Stream<string>.Of("a", "b", "a").Collect(Collectors.ToSet<string>());
        @out.Line("toSet", $"{set.Count}:{set.Contains("a")}:{set.Contains("b")}".Replace("True", "true").Replace("False", "false"));
        @out.Count(3);

        @out.Line("join.empty", "[" + Stream<string>.Of().Collect(Collectors.Joining()) + "|" + Stream<string>.Of().Collect(Collectors.Joining(",")) + "|" + Stream<string>.Of().Collect(Collectors.Joining(",", "<", ">")) + "]");
        @out.Line("join.one", "[" + Stream<string>.Of("x").Collect(Collectors.Joining()) + "|" + Stream<string>.Of("x").Collect(Collectors.Joining(",")) + "|" + Stream<string>.Of("x").Collect(Collectors.Joining(",", "<", ">")) + "]");
        @out.Line("join.multi", "[" + Stream<string>.Of("a", "b", "c").Collect(Collectors.Joining()) + "|" + Stream<string>.Of("a", "b", "c").Collect(Collectors.Joining(",")) + "|" + Stream<string>.Of("a", "b", "c").Collect(Collectors.Joining(",", "<", ">")) + "]");
        @out.Line("join.nullElem", Stream<string>.Of("a", null!, "b").Collect(Collectors.Joining(",")));
        @out.Line("join.nullSep", @out.Catch(() => Collectors.Joining(null!)));
        @out.Line("join.nullPre", @out.Catch(() => Collectors.Joining(",", null!, ">")));
        @out.Line("join.nullSuf", @out.Catch(() => Collectors.Joining(",", "<", null!)));
        @out.Line("join.nullSepCollect", @out.Catch(() => Stream<string>.Of().Collect(Collectors.Joining(null!))));
        @out.Line("join.nullPreCollect", @out.Catch(() => Stream<string>.Of().Collect(Collectors.Joining(",", null!, ">"))));
        @out.Line("join.nullSufCollect", @out.Catch(() => Stream<string>.Of().Collect(Collectors.Joining(",", "<", null!))));
        @out.Count(4);

        Dictionary<string, int> m2 = Stream<string>.Of("a", "bb", "ccc").Collect(Collectors.ToMap<string, string, int>(s => s, s => s.Length));
        @out.Line("toMap2.ok", m2.Count + ":" + m2["a"] + ":" + m2["bb"] + ":" + m2["ccc"]);
        @out.Line("toMap2.dup", @out.Catch(() => Stream<string>.Of("a", "a").Collect(Collectors.ToMap<string, string, int>(s => s, s => s.Length))));
        @out.Line("toMap2.nullVal", @out.Catch(() => Stream<string>.Of("a").Collect(Collectors.ToMap<string, string, int?>(s => s, _ => null))));
        @out.Line("toMap2.nullK", @out.Catch(() => Collectors.ToMap<string, string, string>(null!, s => s)));
        @out.Line("toMap2.nullV", @out.Catch(() => Collectors.ToMap<string, string, string>(s => s, null!)));
        @out.Line("toMap2.nullKEmpty", @out.Catch(() => Stream<string>.Of().Collect(Collectors.ToMap<string, string, string>(null!, s => s))));
        @out.Line("toMap2.nullKCollect", @out.Catch(() => Stream<string>.Of("a").Collect(Collectors.ToMap<string, string, string>(null!, s => s))));
        @out.Count(1);

        Dictionary<string, int> m3 = Stream<string>.Of("a", "b", "a").Collect(Collectors.ToMap<string, string, int>(s => s, _ => 1, (x, y) => x + y));
        @out.Line("toMap3.merge", m3.Count + ":" + m3["a"] + ":" + m3["b"]);
        Dictionary<string, int?> m3rem = Stream<string>.Of("a", "b", "a").Collect(Collectors.ToMap<string, string, int?>(s => s, _ => 1, (_, _) => null));
        @out.Line("toMap3.mergeNullRem", $"{m3rem.Count}:{m3rem.ContainsKey("a")}:{m3rem.ContainsKey("b")}".Replace("True", "true").Replace("False", "false"));
        @out.Line("toMap3.nullVal", @out.Catch(() => Stream<string>.Of("a").Collect(Collectors.ToMap<string, string, int?>(s => s, _ => null, (x, y) => x + y))));
        @out.Line("toMap3.nullMerge", @out.Catch(() => Collectors.ToMap<string, string, string>(s => s, s => s, null!)));
        @out.Line("toMap3.nullMergeCollect", @out.Catch(() => Stream<string>.Of("a").Collect(Collectors.ToMap<string, string, int>(s => s, _ => 1, null!))));
        @out.Count(2);

        Dictionary<Type, IList<object>> grp = Stream<object>.Of("x", 1, "y", 2, 3)
            .Collect(Collectors.GroupingBy<object>(v => v.GetType()));
        @out.Line("grp.counts", grp[typeof(string)].Count + ":" + grp[typeof(int)].Count);
        @out.Line("grp.order", grp[typeof(string)][0] + "," + grp[typeof(string)][1] + "|" + grp[typeof(int)][0] + "," + grp[typeof(int)][1] + "," + grp[typeof(int)][2]);
        @out.Line("grp.nullCls", @out.Catch(() => Collectors.GroupingBy<object>(null!)));
        @out.Line("grp.nullClsEmpty", @out.Catch(() => Stream<object>.Of().Collect(Collectors.GroupingBy<object>(null!))));
        @out.Line("grp.nullClsCollect", @out.Catch(() => Stream<object>.Of("x").Collect(Collectors.GroupingBy<object>(null!))));
        @out.Line("grp.nullKey", @out.Catch(() => Stream<object>.Of("x").Collect(Collectors.GroupingBy<object>(_ => null!))));
        @out.Count(2);

        @out.EndSection("CollectorsSection");
    }
}
