import java.util.ArrayList;
import java.util.Arrays;
import java.util.Comparator;
import java.util.List;
import java.util.Map;
import java.util.Optional;
import java.util.OptionalDouble;
import java.util.OptionalInt;
import java.util.OptionalLong;
import java.util.Set;
import java.util.DoubleSummaryStatistics;
import java.util.LongSummaryStatistics;
import java.util.stream.Collectors;
import java.util.stream.DoubleStream;
import java.util.stream.IntStream;
import java.util.stream.LongStream;
import java.util.stream.Stream;
import java.util.stream.StreamSupport;

final class Group5StreamsOptional {
    static void run(CheckOut out) {
        checkStreamCore(out);
        checkPrimitiveStreams(out);
        checkOptionals(out);
        checkCollectors(out);
    }

    private static void mixNormDouble(CheckOut out, double d) {
        out.mix(Double.isNaN(d) ? 0x7FF8000000000000L : Double.doubleToRawLongBits(d));
    }

    private static void mixNormFloat(CheckOut out, float f) {
        out.mix(Float.isNaN(f) ? 0x7FC00000 : Float.floatToRawIntBits(f));
    }

    private static String fmtList(List<String> list) {
        return "[" + String.join("|", list) + "]";
    }

    private static String fmtIntArr(int[] arr) {
        StringBuilder sb = new StringBuilder("[");
        for (int i = 0; i < arr.length; i++) {
            if (i > 0) sb.append('|');
            sb.append(arr[i]);
        }
        return sb.append(']').toString();
    }

    private static String fmtLongArr(long[] arr) {
        StringBuilder sb = new StringBuilder("[");
        for (int i = 0; i < arr.length; i++) {
            if (i > 0) sb.append('|');
            sb.append(arr[i]);
        }
        return sb.append(']').toString();
    }

    private static void checkStreamCore(CheckOut out) {
        out.section("StreamCore");

        // Laziness and short-circuiting
        int[] fCalls = { 0 };
        int[] mCalls = { 0 };
        Stream<Integer> lazy = Stream.of(1, 2, 3, 4, 5)
                .filter(x -> { fCalls[0]++; return x % 2 == 0; })
                .map(x -> { mCalls[0]++; return x * 10; });
        out.line("lazy.before", fCalls[0] + ":" + mCalls[0]);
        List<Integer> lazyRes = lazy.toList();
        out.line("lazy.after", fCalls[0] + ":" + mCalls[0] + ":" + lazyRes.size());

        int[] limCalls = { 0 };
        List<Integer> limRes = Stream.of(1, 2, 3, 4, 5, 6)
                .filter(x -> { limCalls[0]++; return x % 2 == 0; })
                .limit(2)
                .toList();
        out.line("limit.short", limCalls[0] + ":" + limRes.get(0) + "," + limRes.get(1));

        int[] ffCalls = { 0 };
        Optional<Integer> ffRes = Stream.of(1, 2, 3, 4)
                .filter(x -> { ffCalls[0]++; return x == 2; })
                .findFirst();
        out.line("findFirst.short", ffCalls[0] + ":" + ffRes.orElseThrow());

        int[] anyCalls = { 0 };
        boolean anyRes = Stream.of(1, 2, 3, 4).anyMatch(x -> { anyCalls[0]++; return x == 2; });
        out.line("anyMatch.short", anyCalls[0] + ":" + anyRes);

        int[] allCalls = { 0 };
        boolean allRes = Stream.of(2, 3, 4, 5).allMatch(x -> { allCalls[0]++; return x % 2 == 0; });
        out.line("allMatch.short", allCalls[0] + ":" + allRes);

        int[] noneCalls = { 0 };
        boolean noneRes = Stream.of(1, 2, 3, 4).noneMatch(x -> { noneCalls[0]++; return x == 2; });
        out.line("noneMatch.short", noneCalls[0] + ":" + noneRes);
        out.count(7);

        // Empty streams for reference and value types
        out.line("emptyStr.ff", Stream.<String>of().findFirst().isPresent());
        out.line("emptyStr.fa", Stream.<String>of().findAny().isPresent());
        out.line("emptyStr.min", Stream.<String>of().min(Comparator.naturalOrder()).isPresent());
        out.line("emptyStr.max", Stream.<String>of().max(Comparator.naturalOrder()).isPresent());
        out.line("emptyStr.cnt", Stream.<String>of().count());
        out.line("emptyStr.all", Stream.<String>of().allMatch(s -> false));
        out.line("emptyStr.any", Stream.<String>of().anyMatch(s -> true));
        out.line("emptyStr.none", Stream.<String>of().noneMatch(s -> true));
        out.line("emptyStr.red", Stream.<String>of().reduce("seed", (a, b) -> a + b));
        out.line("emptyStr.list", Stream.<String>of().toList().size());
        out.line("emptyStr.arr", Stream.<String>of().toArray().length);

        out.line("emptyInt.ff", Stream.<Integer>of().findFirst().isPresent());
        out.line("emptyInt.fa", Stream.<Integer>of().findAny().isPresent());
        out.line("emptyInt.min", Stream.<Integer>of().min(Comparator.naturalOrder()).isPresent());
        out.line("emptyInt.max", Stream.<Integer>of().max(Comparator.naturalOrder()).isPresent());
        out.line("emptyInt.cnt", Stream.<Integer>of().count());
        out.line("emptyInt.all", Stream.<Integer>of().allMatch(x -> false));
        out.line("emptyInt.any", Stream.<Integer>of().anyMatch(x -> true));
        out.line("emptyInt.none", Stream.<Integer>of().noneMatch(x -> true));
        out.count(19);

        // Null first element throws NPE on findFirst/findAny
        out.line("nullFirst.ff", out.catchEx(() -> Stream.of((String)null, "a").findFirst()));
        out.line("nullFirst.fa", out.catchEx(() -> Stream.of((String)null, "a").findAny()));

        // Skip / Limit bounds
        out.line("skip.neg", out.catchEx(() -> Stream.of("a").skip(-1)));
        out.line("limit.neg", out.catchEx(() -> Stream.of("a").limit(-1)));
        out.line("skip.0", fmtList(Stream.of("a", "b").skip(0).toList()));
        out.line("skip.big", fmtList(Stream.of("a", "b").skip(10).toList()));
        out.line("limit.0", fmtList(Stream.of("a", "b").limit(0).toList()));
        out.line("limit.big", fmtList(Stream.of("a", "b").limit(10).toList()));
        out.count(4);

        // Distinct order and Sorted ordinal / IEEE / stability
        out.line("distinct", fmtList(Stream.of("b", "a", "b", "c", "a").distinct().toList()));
        out.line("sorted.str", fmtList(Stream.of("b", "A", "a", "B").sorted().toList()));
        for (double d : Stream.of(Double.NaN, 1.0, 0.0, -0.0, -1.0).sorted().toList()) {
            mixNormDouble(out, d);
            out.count();
        }
        out.digestLine("sorted.double");
        for (float f : Stream.of(Float.NaN, 1.0f, 0.0f, -0.0f, -1.0f).sorted().toList()) {
            mixNormFloat(out, f);
            out.count();
        }
        out.digestLine("sorted.float");
        out.line("sorted.stable", fmtList(
                Stream.of("a1", "b1", "a2", "b2", "a3")
                        .sorted(Comparator.comparingInt(s -> s.charAt(0)))
                        .toList()));
        out.count(3);

        // FlatMap (incl. null return), FlatMapToInt/Long/Double, MapToInt/Long/Double, Concat, OfNullable, ForEach, ForEachOrdered, StreamSupport
        out.line("flatMap.null", fmtList(Stream.of("a", "b", "c")
                .flatMap(s -> s.equals("b") ? null : Stream.of(s, s.toUpperCase(java.util.Locale.ROOT)))
                .toList()));
        out.line("flatMapToInt", fmtIntArr(Stream.of(1, 2, 3)
                .flatMapToInt(x -> x == 2 ? null : IntStream.of(x, x + 10))
                .toArray()));
        out.line("flatMapToLong", fmtLongArr(Stream.of(1, 2)
                .flatMapToLong(x -> x == 2 ? null : LongStream.of(x, x + 100L))
                .toArray()));
        double[] fmd = Stream.of(1, 2)
                .flatMapToDouble(x -> x == 2 ? null : DoubleStream.of(x * 0.5, x * 1.5))
                .toArray();
        for (double d : fmd) {
            mixNormDouble(out, d);
            out.count();
        }
        out.digestLine("flatMapToDouble");
        out.line("mapToInt", fmtIntArr(Stream.of("a", "bbb").mapToInt(String::length).toArray()));
        out.line("mapToLong", fmtLongArr(Stream.of("a", "bbb").mapToLong(String::length).toArray()));
        double[] mtd = Stream.of(1, 2).mapToDouble(x -> x * 0.25).toArray();
        for (double d : mtd) {
            mixNormDouble(out, d);
            out.count();
        }
        out.digestLine("mapToDouble");
        out.line("concat", fmtList(Stream.concat(Stream.of("a"), Stream.of("b", "c")).toList()));
        out.line("ofNullable.null", Stream.ofNullable((String)null).count());
        out.line("ofNullable.val", Stream.ofNullable("x").findFirst().orElseThrow());
        StringBuilder fe = new StringBuilder();
        Stream.of("x", "y").forEach(fe::append);
        Stream.of("z", "w").forEachOrdered(fe::append);
        out.line("forEach", fe.toString());
        out.line("streamSupport", fmtList(StreamSupport.stream(List.of("p", "q").spliterator(), false).toList()));
        out.count(10);

        // Single-use consumption and close idempotence
        out.line("reuse.afterTerm", out.catchEx(() -> {
            Stream<String> s = Stream.of("a");
            s.count();
            s.count();
        }));
        out.line("reuse.afterInter", out.catchEx(() -> {
            Stream<String> s = Stream.of("a");
            s.filter(x -> true);
            s.filter(x -> false);
        }));
        out.line("reuse.afterClose", out.catchEx(() -> {
            Stream<String> s = Stream.of("a");
            s.close();
            s.count();
        }));
        out.line("close.twice", out.catchEx(() -> {
            Stream<String> s = Stream.of("a");
            s.close();
            s.close();
        }));

        // Eager null argument checks
        out.line("null.of", out.catchEx(() -> Stream.of((String[])null)));
        out.line("null.filter", out.catchEx(() -> Stream.<String>of().filter(null)));
        out.line("null.map", out.catchEx(() -> Stream.<String>of().map(null)));
        out.line("null.flatMap", out.catchEx(() -> Stream.<String>of().flatMap(null)));
        out.line("null.sorted", out.catchEx(() -> Stream.<String>of().sorted(null)));
        out.line("null.min", out.catchEx(() -> Stream.<String>of().min(null)));
        out.line("null.max", out.catchEx(() -> Stream.<String>of().max(null)));
        out.line("null.forEach", out.catchEx(() -> Stream.<String>of().forEach(null)));
        out.line("null.anyMatch", out.catchEx(() -> Stream.<String>of().anyMatch(null)));
        out.line("null.allMatch", out.catchEx(() -> Stream.<String>of().allMatch(null)));
        out.line("null.noneMatch", out.catchEx(() -> Stream.<String>of().noneMatch(null)));
        out.line("null.collect", out.catchEx(() -> Stream.<String>of().collect(null)));

        out.endSection("StreamCore");
    }

    private static void checkPrimitiveStreams(CheckOut out) {
        out.section("PrimitiveStreams");

        // IntStream
        out.line("int.range", fmtIntArr(IntStream.range(0, 5).toArray()));
        out.line("int.rangeEmpty", fmtIntArr(IntStream.range(5, 5).toArray()));
        out.line("int.rangeRev", fmtIntArr(IntStream.range(5, 2).toArray()));
        out.line("int.rangeNeg", fmtIntArr(IntStream.range(-3, 2).toArray()));
        out.line("int.concatSort", fmtIntArr(IntStream.concat(IntStream.of(3, 1), IntStream.of(2)).sorted().toArray()));
        out.line("int.limit", fmtIntArr(IntStream.range(0, 10).limit(3).toArray()));
        out.line("int.limitNeg", out.catchEx(() -> IntStream.of(1).limit(-1)));
        out.line("int.boxed", fmtList(IntStream.of(1, 2).boxed().map(Object::toString).toList()));
        out.line("int.mapToObj", fmtList(IntStream.of(4, 5).mapToObj(i -> "n" + i).toList()));
        out.line("int.map", fmtIntArr(IntStream.of(1, 2, 3).map(i -> i * 2).toArray()));
        StringBuilder ife = new StringBuilder();
        IntStream.of(7, 8).forEach(ife::append);
        out.line("int.forEach", ife.toString());
        out.line("int.noneMatch", IntStream.of(1, 2, 3).noneMatch(i -> i == 9));
        out.line("int.faEmpty", IntStream.of().findAny().isPresent());
        out.line("int.faNonEmpty", IntStream.of(7, 8).findAny().orElseThrow());
        out.line("int.minEmpty", IntStream.of().min().isPresent());
        out.line("int.min", IntStream.of(5, -2, 9).min().orElseThrow());
        out.line("int.maxEmpty", IntStream.of().max().isPresent());
        out.line("int.max", IntStream.of(5, -2, 9).max().orElseThrow());
        out.line("int.sumWrapMax", IntStream.of(Integer.MAX_VALUE, 1).sum());
        out.line("int.sumWrapMin", IntStream.of(Integer.MIN_VALUE, -1).sum());
        out.line("int.reuse", out.catchEx(() -> {
            IntStream s = IntStream.of(1);
            s.sum();
            s.sum();
        }));
        out.count(19);

        Rng rng = new Rng(0x5151_0001L);
        for (int i = 0; i < 20; i++) {
            int len = rng.nextInt(15);
            int[] arr = new int[len];
            for (int j = 0; j < len; j++) arr[j] = rng.nextInt();
            OptionalInt mn = IntStream.of(arr).min();
            OptionalInt mx = IntStream.of(arr).max();
            out.mix(mn.isPresent());
            if (mn.isPresent()) out.mix(mn.orElseThrow());
            out.mix(mx.isPresent());
            if (mx.isPresent()) out.mix(mx.orElseThrow());
            out.mix(IntStream.of(arr).sum());
            out.count();
        }
        out.digestLine("int.rand");

        // LongStream
        out.line("long.concatSort", fmtLongArr(LongStream.concat(LongStream.of(3L, 1L), LongStream.of(2L)).filter(x -> x > 0).sorted().toArray()));
        out.line("long.boxed", fmtList(LongStream.of(1L, 2L).boxed().map(Object::toString).toList()));
        out.line("long.mapToObj", fmtList(LongStream.of(9L).mapToObj(l -> "L" + l).toList()));
        out.line("long.cnt", LongStream.of(1L, 2L, 3L).count());
        StringBuilder lfe = new StringBuilder();
        LongStream.of(4L, 5L).forEach(lfe::append);
        out.line("long.forEach", lfe.toString());
        out.line("long.minEmpty", LongStream.of().min().isPresent());
        out.line("long.min", LongStream.of(5L, -2L, 9L).min().orElseThrow());
        out.line("long.maxEmpty", LongStream.of().max().isPresent());
        out.line("long.max", LongStream.of(5L, -2L, 9L).max().orElseThrow());
        out.line("long.sumWrap", LongStream.of(Long.MAX_VALUE, 1L).sum());
        out.line("long.statsStr", LongStream.of(10L, 20L).summaryStatistics().toString());
        out.line("dbl.statsStr", DoubleStream.of(1.5, 2.5).summaryStatistics().toString());
        out.count(2);
        OptionalDouble avgEmpty = LongStream.of().average();
        out.line("long.avgEmpty", avgEmpty.isPresent());
        out.line("long.avgEmptyThrow", out.catchEx(() -> LongStream.of().average().orElseThrow()));
        mixNormDouble(out, LongStream.of(1L, 2L).average().orElseThrow());
        mixNormDouble(out, LongStream.of(10L, 20L, 31L).average().orElseThrow());
        out.digestLine("long.avg");
        LongSummaryStatistics lssEmpty = LongStream.of().summaryStatistics();
        out.mix(lssEmpty.getCount());
        out.mix(lssEmpty.getSum());
        out.mix(lssEmpty.getMin());
        out.mix(lssEmpty.getMax());
        mixNormDouble(out, lssEmpty.getAverage());
        LongSummaryStatistics lss = LongStream.of(Long.MAX_VALUE, 2L).summaryStatistics();
        out.mix(lss.getCount());
        out.mix(lss.getSum());
        out.mix(lss.getMin());
        out.mix(lss.getMax());
        mixNormDouble(out, lss.getAverage());
        out.digestLine("long.stats");
        out.line("long.reuse", out.catchEx(() -> {
            LongStream s = LongStream.of(1L);
            s.sum();
            s.count();
        }));
        out.count(15);

        // DoubleStream
        out.line("dbl.cnt", DoubleStream.of(1.0, 2.0, 3.0).filter(d -> d > 1.0).map(d -> d * 2.0).count());
        double[] dSums = {
            DoubleStream.of().sum(),
            DoubleStream.of(-0.0).sum(),
            DoubleStream.of(-0.0, -0.0).sum(),
            DoubleStream.of(Double.NaN, 1.0).sum(),
            DoubleStream.of(Double.POSITIVE_INFINITY, 1.0).sum(),
            DoubleStream.of(Double.NEGATIVE_INFINITY, 1.0).sum(),
            DoubleStream.of(Double.POSITIVE_INFINITY, Double.NEGATIVE_INFINITY).sum(),
            DoubleStream.of(1e16, 1.0, -1e16).sum(),
            DoubleStream.of(1.0, 1e-16, 1e-16, 1e-16, 1e-16).sum(),
        };
        for (double d : dSums) {
            mixNormDouble(out, d);
            out.count();
        }
        out.digestLine("dbl.sums");

        double[][] dStatInputs = {
            {},
            { -0.0 },
            { 1.0, 2.0, 3.0 },
            { Double.NaN, 1.0 },
            { Double.POSITIVE_INFINITY, -1.0 },
            { 1e16, 1.0, -1e16 },
        };
        for (double[] arr : dStatInputs) {
            DoubleSummaryStatistics dss = DoubleStream.of(arr).summaryStatistics();
            out.mix(dss.getCount());
            mixNormDouble(out, dss.getSum());
            mixNormDouble(out, dss.getMin());
            mixNormDouble(out, dss.getMax());
            mixNormDouble(out, dss.getAverage());
            out.count();
        }
        out.digestLine("dbl.stats");
        out.line("dbl.reuse", out.catchEx(() -> {
            DoubleStream s = DoubleStream.of(1.0);
            s.sum();
            s.count();
        }));
        out.count(1);

        out.endSection("PrimitiveStreams");
    }

    private static void checkOptionals(CheckOut out) {
        out.section("Optionals");

        Optional<String> emptyStr = Optional.empty();
        Optional<String> presStr = Optional.of("hi");
        Optional<Integer> emptyInt = Optional.empty();
        Optional<Integer> presInt = Optional.of(0);

        out.line("opt.ofNull", out.catchEx(() -> Optional.of((String)null)));
        out.line("opt.ofNullableNull", Optional.ofNullable((String)null).isPresent());
        out.line("opt.ofNullableVal", Optional.ofNullable("ok").orElse("no"));
        out.line("opt.ofNullableIntNull", Optional.ofNullable((Integer)null).isPresent());
        out.line("opt.ofNullableInt0", Optional.ofNullable(Integer.valueOf(0)).isPresent() + ":" + Optional.ofNullable(Integer.valueOf(0)).orElse(9));
        out.line("opt.emptyFlags", emptyStr.isPresent() + ":" + emptyStr.isEmpty() + ":" + presStr.isPresent() + ":" + presStr.isEmpty());
        out.line("opt.getEmpty", out.catchEx(emptyStr::get));
        out.line("opt.getPres", presStr.get());
        out.line("opt.orElse", emptyStr.orElse("d") + ":" + presStr.orElse("d"));
        out.line("opt.orElseThrowEmpty", out.catchEx(emptyStr::orElseThrow));
        int[] supCalls = { 0 };
        out.line("opt.orElseThrowPresLazy", presStr.orElseThrow(() -> { supCalls[0]++; return new IllegalStateException(); }) + ":" + supCalls[0]);
        out.line("opt.orElseThrowSup", out.catchEx(() -> emptyStr.orElseThrow(() -> { supCalls[0]++; return new IllegalStateException("boom"); })));
        out.line("opt.orElseThrowSupCalled", supCalls[0]);
        out.line("opt.orElseThrowNullSup", out.catchEx(() -> emptyStr.orElseThrow(null)));
        out.line("opt.filter", presStr.filter(s -> s.length() == 2).isPresent() + ":" + presStr.filter(s -> s.length() == 5).isPresent() + ":" + emptyStr.filter(s -> true).isPresent());
        out.line("opt.filterNullEmpty", out.catchEx(() -> emptyStr.filter(null)));
        out.line("opt.map", presStr.map(s -> s + "!").orElse("x") + ":" + presStr.map(s -> (String)null).isPresent() + ":" + emptyStr.map(s -> s).isPresent());
        out.line("opt.mapNullEmpty", out.catchEx(() -> emptyStr.map(null)));
        out.line("opt.eq", emptyStr.equals(Optional.empty()) + ":" + presStr.equals(Optional.of("hi")) + ":" + presStr.equals(Optional.of("lo")) + ":" + presInt.equals(emptyInt));
        out.line("opt.hash", (emptyStr.hashCode() == 0) + ":" + (presStr.hashCode() == "hi".hashCode()) + ":" + (presInt.hashCode() == 0));
        out.line("opt.str", emptyStr.toString() + "|" + presStr.toString() + "|" + presInt.toString());
        out.count(16);

        OptionalInt oiEmpty = OptionalInt.empty();
        OptionalInt oiZero = OptionalInt.of(0);
        OptionalInt oiMin = OptionalInt.of(Integer.MIN_VALUE);
        OptionalLong olEmpty = OptionalLong.empty();
        OptionalLong olVal = OptionalLong.of(42L);
        OptionalLong olOne = OptionalLong.of(1L);
        OptionalInt oiOne = OptionalInt.of(1);

        out.line("oi.flags", oiEmpty.isPresent() + ":" + oiEmpty.isEmpty() + ":" + oiZero.isPresent() + ":" + oiZero.isEmpty());
        out.line("oi.orElse", oiEmpty.orElse(7) + ":" + oiMin.orElse(7));
        int[] oiSup = { 0 };
        out.line("oi.orElseGet", oiZero.orElseGet(() -> { oiSup[0]++; return 5; }) + ":" + oiEmpty.orElseGet(() -> { oiSup[0]++; return 5; }) + ":" + oiSup[0]);
        out.line("oi.orElseThrowEmpty", out.catchEx(oiEmpty::orElseThrow));
        out.line("oi.eqHashStr", oiEmpty.equals(OptionalInt.empty()) + ":" + oiOne.equals(OptionalInt.of(1)) + ":" + oiOne.equals(olOne) + ":" + (oiEmpty.hashCode() == 0) + ":" + (oiZero.hashCode() == 0) + ":" + oiEmpty + "|" + oiZero);

        out.line("ol.flags", olEmpty.isPresent() + ":" + olEmpty.isEmpty() + ":" + olVal.isPresent() + ":" + olVal.isEmpty());
        out.line("ol.get", olVal.getAsLong() + ":" + out.catchEx(olEmpty::getAsLong));
        out.line("ol.orElse", olEmpty.orElse(-1L) + ":" + olVal.orElse(-1L));
        int[] olSup = { 0 };
        out.line("ol.orElseGet", olVal.orElseGet(() -> { olSup[0]++; return 9L; }) + ":" + olEmpty.orElseGet(() -> { olSup[0]++; return 9L; }) + ":" + olSup[0]);
        out.line("ol.orElseThrowEmpty", out.catchEx(olEmpty::orElseThrow));
        out.line("ol.eqHashStr", olEmpty.equals(OptionalLong.empty()) + ":" + olVal.equals(OptionalLong.of(42L)) + ":" + (olEmpty.hashCode() == 0) + ":" + (olVal.hashCode() == Long.hashCode(42L)) + ":" + olEmpty + "|" + olVal);
        out.count(9);

        out.endSection("Optionals");
    }

    private static void checkCollectors(CheckOut out) {
        out.section("CollectorsSection");

        out.line("toList.empty", Stream.<String>of().collect(Collectors.toList()).size());
        out.line("toList.vals", fmtList(Stream.of("a", "b", "a").collect(Collectors.toList())));
        Set<String> set = Stream.of("a", "b", "a").collect(Collectors.toSet());
        out.line("toSet", set.size() + ":" + set.contains("a") + ":" + set.contains("b"));
        out.count(3);

        // Joining
        out.line("join.empty", "[" + Stream.<String>of().collect(Collectors.joining()) + "|" + Stream.<String>of().collect(Collectors.joining(",")) + "|" + Stream.<String>of().collect(Collectors.joining(",", "<", ">")) + "]");
        out.line("join.one", "[" + Stream.of("x").collect(Collectors.joining()) + "|" + Stream.of("x").collect(Collectors.joining(",")) + "|" + Stream.of("x").collect(Collectors.joining(",", "<", ">")) + "]");
        out.line("join.multi", "[" + Stream.of("a", "b", "c").collect(Collectors.joining()) + "|" + Stream.of("a", "b", "c").collect(Collectors.joining(",")) + "|" + Stream.of("a", "b", "c").collect(Collectors.joining(",", "<", ">")) + "]");
        out.line("join.nullElem", Stream.of("a", null, "b").collect(Collectors.joining(",")));
        out.line("join.nullSep", out.catchEx(() -> Collectors.joining(null)));
        out.line("join.nullPre", out.catchEx(() -> Collectors.joining(",", null, ">")));
        out.line("join.nullSuf", out.catchEx(() -> Collectors.joining(",", "<", null)));
        out.line("join.nullSepCollect", out.catchEx(() -> Stream.<String>of().collect(Collectors.joining(null))));
        out.line("join.nullPreCollect", out.catchEx(() -> Stream.<String>of().collect(Collectors.joining(",", null, ">"))));
        out.line("join.nullSufCollect", out.catchEx(() -> Stream.<String>of().collect(Collectors.joining(",", "<", null))));
        out.count(4);

        // ToMap 2-arg
        Map<String, Integer> m2 = Stream.of("a", "bb", "ccc").collect(Collectors.toMap(s -> s, String::length));
        out.line("toMap2.ok", m2.size() + ":" + m2.get("a") + ":" + m2.get("bb") + ":" + m2.get("ccc"));
        out.line("toMap2.dup", out.catchEx(() -> Stream.of("a", "a").collect(Collectors.toMap(s -> s, String::length))));
        out.line("toMap2.nullVal", out.catchEx(() -> Stream.of("a").collect(Collectors.toMap(s -> s, s -> (Integer)null))));
        out.line("toMap2.nullK", out.catchEx(() -> Collectors.toMap(null, s -> s)));
        out.line("toMap2.nullV", out.catchEx(() -> Collectors.toMap(s -> s, null)));
        out.line("toMap2.nullKEmpty", out.catchEx(() -> Stream.<String>of().collect(Collectors.toMap(null, s -> s))));
        out.line("toMap2.nullKCollect", out.catchEx(() -> Stream.of("a").collect(Collectors.toMap(null, s -> s))));
        out.count(1);

        // ToMap 3-arg
        Map<String, Integer> m3 = Stream.of("a", "b", "a").collect(Collectors.toMap(s -> s, s -> 1, Integer::sum));
        out.line("toMap3.merge", m3.size() + ":" + m3.get("a") + ":" + m3.get("b"));
        Map<String, Integer> m3rem = Stream.of("a", "b", "a").collect(Collectors.toMap(s -> s, s -> 1, (x, y) -> null));
        out.line("toMap3.mergeNullRem", m3rem.size() + ":" + m3rem.containsKey("a") + ":" + m3rem.containsKey("b"));
        out.line("toMap3.nullVal", out.catchEx(() -> Stream.of("a").collect(Collectors.toMap(s -> s, s -> (Integer)null, Integer::sum))));
        out.line("toMap3.nullMerge", out.catchEx(() -> Collectors.toMap(s -> s, s -> s, null)));
        out.line("toMap3.nullMergeCollect", out.catchEx(() -> Stream.of("a").collect(Collectors.toMap(s -> s, s -> 1, null))));
        out.count(2);

        // GroupingBy
        Map<Class<?>, List<Object>> grp = Stream.<Object>of("x", 1, "y", 2, 3)
                .collect(Collectors.groupingBy(Object::getClass));
        out.line("grp.counts", grp.get(String.class).size() + ":" + grp.get(Integer.class).size());
        out.line("grp.order", grp.get(String.class).get(0) + "," + grp.get(String.class).get(1) + "|" + grp.get(Integer.class).get(0) + "," + grp.get(Integer.class).get(1) + "," + grp.get(Integer.class).get(2));
        out.line("grp.nullCls", out.catchEx(() -> Collectors.groupingBy(null)));
        out.line("grp.nullClsEmpty", out.catchEx(() -> Stream.<Object>of().collect(Collectors.groupingBy(null))));
        out.line("grp.nullClsCollect", out.catchEx(() -> Stream.<Object>of("x").collect(Collectors.groupingBy(null))));
        out.line("grp.nullKey", out.catchEx(() -> Stream.<Object>of("x").collect(Collectors.groupingBy(o -> null))));
        out.count(2);

        out.endSection("CollectorsSection");
    }
}
