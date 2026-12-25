import java.math.BigDecimal;
import java.math.BigInteger;
import java.util.*;
import java.util.stream.Collectors;

final class Group2Numbers {
    static final class Pair implements Comparable<Pair> {
        final int key;
        final int id;
        Pair(int key, int id) { this.key = key; this.id = id; }
        @Override public int compareTo(Pair o) { return Integer.compare(this.key, o.key); }
        @Override public String toString() { return key + ":" + id; }
    }

    static void run(CheckOut out) {
        testArrays(out);
        testObjects(out);
        testMathUtils(out);
        testStrictMath(out);
        testIntegerLong(out);
        testFloatDoubleShort(out);
        testNumberBigDecimal(out);
        testRandoms(out);
    }

    private static String fmtD(double d) {
        long bits = Double.isNaN(d) ? 0x7ff8000000000000L : Double.doubleToRawLongBits(d);
        return String.format("%016x", bits);
    }

    private static String fmtF(float f) {
        int bits = Float.isNaN(f) ? 0x7fc00000 : Float.floatToRawIntBits(f);
        return String.format("%08x", bits);
    }

    private static String fmtArr(int[] a) {
        StringBuilder sb = new StringBuilder("[");
        for (int i = 0; i < a.length; i++) {
            if (i > 0) sb.append(",");
            sb.append(a[i]);
        }
        return sb.append("]").toString();
    }

    private static void testArrays(CheckOut out) {
        out.section("Arrays");

        // Equals float[] / double[] across lengths, -0.0/+0.0, NaN payloads
        int[] lens = {0, 1, 2, 7, 8, 15, 16, 33};
        for (int len : lens) {
            float[] fa = new float[len];
            float[] fb = new float[len];
            double[] da = new double[len];
            double[] db = new double[len];
            for (int i = 0; i < len; i++) {
                fa[i] = i * 1.5f;
                fb[i] = i * 1.5f;
                da[i] = i * 1.5;
                db[i] = i * 1.5;
            }
            out.mix(Arrays.equals(fa, fb));
            out.mix(Arrays.equals(da, db));
            out.count(2);
            if (len > 0) {
                fa[0] = 0.0f; fb[0] = -0.0f;
                out.mix(Arrays.equals(fa, fb));
                fa[0] = Float.intBitsToFloat(0x7fc00001);
                fb[0] = Float.intBitsToFloat(0xffc00000);
                out.mix(Arrays.equals(fa, fb));
                fa[0] = 0.0f; fb[0] = 0.0f;
                fa[len - 1] = 99.0f;
                out.mix(Arrays.equals(fa, fb));

                da[0] = 0.0; db[0] = -0.0;
                out.mix(Arrays.equals(da, db));
                da[0] = Double.longBitsToDouble(0x7ff8000000000001L);
                db[0] = Double.longBitsToDouble(0xfff8000000000000L);
                out.mix(Arrays.equals(da, db));
                da[0] = 0.0; db[0] = 0.0;
                da[len - 1] = 99.0;
                out.mix(Arrays.equals(da, db));
                out.count(6);
            }
        }
        out.line("fpEqNull", Arrays.equals((float[]) null, new float[0]) + "," + Arrays.equals((float[]) null, (float[]) null));
        out.digestLine("fpEqMatrix");
        out.count(2);

        // Object/string arrays with differing lengths and nulls
        String[] sa1 = {"a", null, "b"};
        String[] sa2 = {"a", null, "b"};
        String[] sa3 = {"a", null};
        out.line("strEqSame", Arrays.equals(sa1, sa2));
        out.line("strEqDiffLen", Arrays.equals(sa1, sa3));
        out.line("strMismatchNull", Arrays.mismatch(sa1, new String[]{"a", "x", "b"}));
        out.line("objEqDiffLen", Arrays.equals(new Object[]{"a", "b"}, new Object[]{"a"}));
        out.line("objEqNullElem", Arrays.equals(new Object[]{"a", null}, new Object[]{"a", null}));
        out.count(5);

        // Compare & CompareUnsigned
        out.line("cmpDblZero", Arrays.compare(new double[]{-0.0}, 0, 1, new double[]{0.0}, 0, 1));
        out.line("cmpDblNaN", Arrays.compare(new double[]{Double.NaN}, 0, 1, new double[]{Double.POSITIVE_INFINITY}, 0, 1));
        out.line("cmpIntSub", Arrays.compare(new int[]{9, 1, 2, 3}, 1, 3, new int[]{1, 2, 5}, 0, 2));
        out.line("cmpByteUnsigned", Arrays.compareUnsigned(new byte[]{0x7f}, 0, 1, new byte[]{(byte) 0x80}, 0, 1));
        out.line("cmpByteUnsigned2", Arrays.compareUnsigned(new byte[]{(byte) 0xff}, 0, 1, new byte[]{0x00}, 0, 1));
        out.line("cmpByteLen", Arrays.compareUnsigned(new byte[]{1, 2}, 0, 2, new byte[]{1, 2, 3}, 0, 3));
        out.count(6);

        // Mismatch float/double/byte/int
        out.line("mmFltZero", Arrays.mismatch(new float[]{1.0f, -0.0f}, 0, 2, new float[]{1.0f, 0.0f}, 0, 2));
        out.line("mmFltNaN", Arrays.mismatch(new float[]{Float.intBitsToFloat(0x7fc00001)}, 0, 1, new float[]{Float.intBitsToFloat(0xffc00000)}, 0, 1));
        out.line("mmDblZero", Arrays.mismatch(new double[]{-0.0}, 0, 1, new double[]{0.0}, 0, 1));
        out.line("mmDblNaN", Arrays.mismatch(new double[]{Double.longBitsToDouble(0x7ff8000000000001L)}, 0, 1, new double[]{Double.longBitsToDouble(0xfff8000000000000L)}, 0, 1));
        out.line("mmByteEq", Arrays.mismatch(new byte[]{1, 2, 3}, new byte[]{1, 2, 3}));
        out.line("mmBytePre", Arrays.mismatch(new byte[]{1, 2}, new byte[]{1, 2, 3}));
        out.line("mmByteNull", out.catchEx(() -> Arrays.mismatch((byte[]) null, new byte[]{1})));
        out.line("mmBadRange", out.catchEx(() -> Arrays.mismatch(new byte[]{1, 2}, 2, 1, new byte[]{1, 2}, 0, 1)));
        out.count(6);

        // Sort stability, null comparator, bad bounds
        Pair[] pairs = {new Pair(2, 1), new Pair(1, 1), new Pair(2, 2), new Pair(1, 2), new Pair(0, 1), new Pair(2, 3), new Pair(1, 3), new Pair(2, 4)};
        Arrays.sort(pairs, 0, pairs.length, null);
        out.line("sortStableNullCmp", Arrays.toString(pairs));
        double[] dSort = {Double.NaN, 1.0, 0.0, -0.0, -1.0};
        Arrays.sort(dSort);
        StringBuilder ds = new StringBuilder();
        for (int i = 0; i < dSort.length; i++) { if (i > 0) ds.append(","); ds.append(fmtD(dSort[i])); }
        out.line("sortDoubles", ds.toString());
        out.line("sortBadFromTo", out.catchEx(() -> Arrays.sort(new int[]{1, 2, 3}, 2, 1)));
        out.line("sortNegFrom", out.catchEx(() -> Arrays.sort(new int[]{1, 2, 3}, -1, 2)));
        out.line("fillBadFromTo", out.catchEx(() -> Arrays.fill(new int[]{1, 2, 3}, 2, 1, 9)));
        out.line("bsBadFromTo", out.catchEx(() -> Arrays.binarySearch(new int[]{1, 2, 3}, 2, 1, 2)));
        out.line("copyOfNeg", out.catchEx(() -> Arrays.copyOf(new int[]{1, 2}, -1)).equals("NASE") ? "NEG_EX" : "BAD");
        out.count(2);

        // Stream slice [start, end)
        int[] si = {10, 20, 30, 40, 50, 60, 70, 80, 90, 100};
        long[] sl = {10, 20, 30, 40, 50, 60, 70, 80, 90, 100};
        out.line("streamIntSlice", Arrays.stream(si, 2, 5).mapToObj(Integer::toString).collect(Collectors.joining(",")));
        out.line("streamLongSlice", Arrays.stream(sl, 3, 6).mapToObj(Long::toString).collect(Collectors.joining(",")));
        out.line("streamIntBad", out.catchEx(() -> Arrays.stream(si, 5, 3)));
        out.line("streamIntOver", out.catchEx(() -> Arrays.stream(si, 0, 20)));
        out.count(2);

        // Hash codes (exact JDK 21 formula)
        out.line("hcNull", Arrays.hashCode((int[]) null));
        out.line("hcInt", Arrays.hashCode(new int[]{1, 2, 3}));
        out.line("hcLong", Arrays.hashCode(new long[]{1L, -1L, 0x123456789abcdef0L}));
        out.line("hcBool", Arrays.hashCode(new boolean[]{true, false, true}));
        out.line("hcFloat", Arrays.hashCode(new float[]{0.0f, -0.0f, Float.intBitsToFloat(0x7fc00001)}));
        out.line("hcDouble", Arrays.hashCode(new double[]{0.0, -0.0, Double.longBitsToDouble(0x7ff8000000000001L)}));
        out.line("toStrNull", Arrays.toString((int[]) null));
        out.line("toStrBool", Arrays.toString(new boolean[]{true, false}));
        out.line("toStrDbl", Arrays.toString(new double[]{3.0, -0.0, Double.NaN}));
        float[][] f2a = {{1.0f, -0.0f}, {Float.NaN}};
        float[][] f2b = {{1.0f, 0.0f}, {Float.NaN}};
        float[][] f2c = {{1.0f, -0.0f}, {Float.intBitsToFloat(0x7fc00005)}};
        out.line("deepEqZero", Arrays.deepEquals(f2a, f2b));
        out.line("deepEqNaN", Arrays.deepEquals(f2a, f2c));
        out.line("deepHc", Arrays.deepHashCode(f2a));
        out.line("deepHcNaN", Arrays.deepHashCode(f2a) == Arrays.deepHashCode(f2c));
        out.line("deepToStr", Arrays.deepToString(f2a));
        out.count(14);

        // Randomized 20k FP equals & mismatch
        Rng rng = new Rng(2001);
        for (int i = 0; i < 20000; i++) {
            int n = rng.nextInt(25);
            float[] a = new float[n];
            float[] b = new float[n];
            for (int j = 0; j < n; j++) {
                int kind = rng.nextInt(10);
                float v = switch (kind) {
                    case 0 -> 0.0f;
                    case 1 -> -0.0f;
                    case 2 -> Float.intBitsToFloat(0x7fc00000 | rng.nextInt(16));
                    case 3 -> Float.intBitsToFloat(0xffc00000 | rng.nextInt(16));
                    default -> rng.nextFloat();
                };
                a[j] = v;
                b[j] = rng.nextInt(12) == 0 ? (rng.nextBoolean() ? -v : Float.intBitsToFloat(0x7fc00007)) : v;
            }
            out.mix(Arrays.equals(a, b));
            out.mix(Arrays.mismatch(a, b));
            out.mix(Arrays.hashCode(a));
            out.count(3);
        }
        out.digestLine("rand20kFp");
        out.endSection("Arrays");
    }

    private static void testObjects(CheckOut out) {
        out.section("Objects");
        int[] iv = {Integer.MIN_VALUE, -1, 0, 1, 5, Integer.MAX_VALUE - 1, Integer.MAX_VALUE};
        for (int i : iv) {
            for (int len : iv) {
                out.mix(out.catchVal(() -> Objects.checkIndex(i, len), Object::toString));
            }
        }
        for (int a : iv) {
            for (int b : iv) {
                for (int len : new int[]{-1, 0, 5, Integer.MAX_VALUE}) {
                    out.mix(out.catchVal(() -> Objects.checkFromToIndex(a, b, len), Object::toString));
                    out.mix(out.catchVal(() -> Objects.checkFromIndexSize(a, b, len), Object::toString));
                }
            }
        }
        out.digestLine("checkIntMatrix");

        long[] lv = {Long.MIN_VALUE, -1L, 0L, 1L, 5L, Long.MAX_VALUE - 1, Long.MAX_VALUE};
        for (long a : lv) {
            for (long len : lv) {
                out.mix(out.catchVal(() -> Objects.checkIndex(a, len), Object::toString));
            }
        }
        for (long a : lv) {
            for (long b : lv) {
                for (long len : new long[]{-1L, 0L, 5L, Long.MAX_VALUE}) {
                    out.mix(out.catchVal(() -> Objects.checkFromIndexSize(a, b, len), Object::toString));
                }
            }
        }
        out.digestLine("checkLongMatrix");

        out.line("reqElseGetOk", Objects.requireNonNullElseGet(null, () -> "x"));
        out.line("reqElseGetRetNull", out.catchEx(() -> Objects.requireNonNullElseGet(null, () -> null)));
        out.line("reqElseGetNullSup", out.catchEx(() -> Objects.requireNonNullElseGet(null, null)));
        out.line("reqElseGetNonNull", Objects.requireNonNullElseGet("a", null));
        out.line("toStrNull", Objects.toString(null));
        out.line("toStrDbl", Objects.toString(3.0));
        out.line("toStrBool", Objects.toString(true));
        out.line("toStrStr", Objects.toString("hi"));
        out.count(6);
        out.endSection("Objects");
    }

    private static void testMathUtils(CheckOut out) {
        out.section("MathUtils");

        long[] la = {Long.MIN_VALUE, Long.MIN_VALUE + 1, -7L, -2L, -1L, 0L, 1L, 2L, 7L, Long.MAX_VALUE};
        for (long x : la) {
            out.mix(Math.abs(x));
            out.count();
        }
        out.digestLine("absLong");

        long[] ie = {Long.MIN_VALUE, Integer.MIN_VALUE - 1L, Integer.MIN_VALUE, 0L, Integer.MAX_VALUE, Integer.MAX_VALUE + 1L, Long.MAX_VALUE};
        for (long x : ie) {
            out.line("toIntExact_" + x, out.catchVal(() -> Math.toIntExact(x), Object::toString));
        }

        int[] ia = {Integer.MIN_VALUE, Integer.MIN_VALUE + 1, -7, -2, -1, 0, 1, 2, 7, Integer.MAX_VALUE};
        for (int x : ia) {
            for (int y : ia) {
                out.mix(out.catchVal(() -> Math.ceilDiv(x, y), Object::toString));
            }
        }
        out.digestLine("ceilDivInt");

        for (long x : la) {
            for (long y : la) {
                out.mix(out.catchVal(() -> Math.ceilDiv(x, y), Object::toString));
                out.mix(out.catchVal(() -> Math.floorDiv(x, y), Object::toString));
                out.mix(out.catchVal(() -> Math.floorMod(x, y), Object::toString));
            }
        }
        out.digestLine("divModLong");

        double[] rd = {
                Double.NaN, Double.NEGATIVE_INFINITY, Double.POSITIVE_INFINITY,
                0.0, -0.0, 0.49999999999999994, -0.49999999999999994,
                0.5, -0.5, 0.5000000000000001, -0.5000000000000001,
                1.5, -1.5, 2.5, -2.5,
                4503599627370495.5, -4503599627370495.5,
                4503599627370496.0, -4503599627370496.0,
                4503599627370497.0, -4503599627370497.0,
                9223372036854775808.0, -9223372036854775808.0,
                Double.MAX_VALUE, -Double.MAX_VALUE, Double.MIN_VALUE, -Double.MIN_VALUE
        };
        for (double d : rd) {
            out.line("roundD_" + fmtD(d), Math.round(d));
            out.count();
        }

        float[] rf = {
                Float.NaN, Float.NEGATIVE_INFINITY, Float.POSITIVE_INFINITY,
                0.0f, -0.0f, 0.49999997f, -0.49999997f,
                0.5f, -0.5f, 0.50000006f, -0.50000006f,
                1.5f, -1.5f, 2.5f, -2.5f,
                8388607.5f, -8388607.5f, 8388608.0f, -8388608.0f,
                2147483648.0f, -2147483648.0f,
                Float.MAX_VALUE, -Float.MAX_VALUE, Float.MIN_VALUE, -Float.MIN_VALUE
        };
        for (float f : rf) {
            out.line("roundF_" + fmtF(f), Math.round(f));
            out.count();
        }

        double[] dEdge = {
                Double.NaN, Double.NEGATIVE_INFINITY, Double.POSITIVE_INFINITY,
                -0.0, 0.0, Double.MIN_VALUE, -Double.MIN_VALUE,
                Double.MIN_NORMAL, -Double.MIN_NORMAL, 1.0, -1.0,
                Double.MAX_VALUE, -Double.MAX_VALUE
        };
        for (double a : dEdge) {
            out.mix(fmtD(Math.nextUp(a)));
            out.mix(fmtD(Math.nextDown(a)));
            out.mix(fmtD(Math.ulp(a)));
            out.mix(Math.getExponent(a));
            out.mix(fmtD(Math.toDegrees(a)));
            out.mix(fmtD(Math.toRadians(a)));
            out.count(6);
            for (double b : dEdge) {
                out.mix(fmtD(Math.nextAfter(a, b)));
                out.count();
            }
        }
        out.digestLine("doubleEdgeOps");

        float[] fEdge = {
                Float.NaN, Float.NEGATIVE_INFINITY, Float.POSITIVE_INFINITY,
                -0.0f, 0.0f, Float.MIN_VALUE, -Float.MIN_VALUE,
                Float.MIN_NORMAL, -Float.MIN_NORMAL, 1.0f, -1.0f,
                Float.MAX_VALUE, -Float.MAX_VALUE
        };
        int[] scales = {Integer.MIN_VALUE, -300, -1, 0, 1, 300, Integer.MAX_VALUE};
        for (float a : fEdge) {
            out.mix(fmtF(Math.nextUp(a)));
            out.mix(fmtF(Math.nextDown(a)));
            out.mix(fmtF(Math.ulp(a)));
            out.mix(Math.getExponent(a));
            out.count(4);
            for (int sc : scales) {
                out.mix(fmtF(Math.scalb(a, sc)));
                out.count();
            }
        }
        out.digestLine("floatEdgeOps");

        double[] l1p = {
                Double.NaN, Double.NEGATIVE_INFINITY, -2.0, -1.0, -0.9999999999999999,
                -1e-16, -0.0, 0.0, 1e-16, 1e-8, 1.0, 1e16, 1e100, Double.MAX_VALUE, Double.POSITIVE_INFINITY
        };
        for (double v : l1p) {
            out.line("log1p_" + fmtD(v), fmtD(Math.log1p(v)));
            out.count();
        }

        double[] hy = {Double.NaN, Double.NEGATIVE_INFINITY, Double.POSITIVE_INFINITY, -0.0, 0.0, 1e200, 1e-200, 3.0, 4.0};
        for (double a : hy) {
            for (double b : hy) {
                out.mix(fmtD(Math.hypot(a, b)));
                out.count();
            }
        }
        out.digestLine("hypotEdge");

        Rng rng = new Rng(2002);
        for (int i = 0; i < 20000; i++) {
            double d = Double.longBitsToDouble(rng.nextLong());
            float f = Float.intBitsToFloat(rng.nextInt());
            out.mix(Math.round(d));
            out.mix(Math.round(f));
            out.mix(fmtD(Math.nextUp(d)));
            out.mix(fmtD(Math.nextDown(d)));
            out.mix(fmtF(Math.nextUp(f)));
            out.mix(fmtF(Math.nextDown(f)));
            out.mix(fmtD(Math.ulp(d)));
            out.mix(fmtF(Math.ulp(f)));
            out.count(8);
        }
        out.digestLine("rand20kMath");
        out.endSection("MathUtils");
    }

    private static void testStrictMath(CheckOut out) {
        out.section("StrictMath");
        double[] dVals = {Double.NaN, Double.NEGATIVE_INFINITY, -1.0, -0.0, 0.0, 1.0, Double.POSITIVE_INFINITY};
        for (double a : dVals) {
            out.line("absD_" + fmtD(a), fmtD(StrictMath.abs(a)));
            out.count();
            for (double b : dVals) {
                out.line("maxD_" + fmtD(a) + "_" + fmtD(b), fmtD(StrictMath.max(a, b)));
                out.line("minD_" + fmtD(a) + "_" + fmtD(b), fmtD(StrictMath.min(a, b)));
                out.count(2);
            }
        }
        float[] fVals = {Float.NaN, Float.NEGATIVE_INFINITY, -1.0f, -0.0f, 0.0f, 1.0f, Float.POSITIVE_INFINITY};
        for (float a : fVals) {
            out.line("absF_" + fmtF(a), fmtF(StrictMath.abs(a)));
            out.count();
            for (float b : fVals) {
                out.line("maxF_" + fmtF(a) + "_" + fmtF(b), fmtF(StrictMath.max(a, b)));
                out.line("minF_" + fmtF(a) + "_" + fmtF(b), fmtF(StrictMath.min(a, b)));
                out.count(2);
            }
        }
        double[] trig = {-1.0, -0.5, -0.0, 0.0, 0.5, 1.0, Math.PI / 6, Math.PI / 2, 2.0, Double.NaN, Double.POSITIVE_INFINITY};
        for (double t : trig) {
            out.line("sin_" + fmtD(t), fmtD(StrictMath.sin(t)));
            out.line("cos_" + fmtD(t), fmtD(StrictMath.cos(t)));
            out.line("asin_" + fmtD(t), fmtD(StrictMath.asin(t)));
            out.line("sqrt_" + fmtD(t), fmtD(StrictMath.sqrt(t)));
            out.count(4);
        }
        out.endSection("StrictMath");
    }

    private static void testIntegerLong(CheckOut out) {
        out.section("IntegerLong");
        int[] iv = {Integer.MIN_VALUE, Integer.MIN_VALUE + 1, -1, 0, 1, 2, 0x7fffffff, 0x12345678, 0x80000001};
        int[] rots = {-33, -32, -1, 0, 1, 31, 32, 33};
        for (int x : iv) {
            out.mix(Integer.bitCount(x));
            out.mix(Integer.highestOneBit(x));
            out.mix(Integer.numberOfLeadingZeros(x));
            out.mix(Integer.numberOfTrailingZeros(x));
            out.mix(Integer.reverseBytes(x));
            out.mix(Integer.signum(x));
            out.mix(Integer.toBinaryString(x));
            out.mix(Integer.toHexString(x));
            out.count(8);
            for (int r : rots) {
                out.mix(Integer.rotateLeft(x, r));
                out.count();
            }
            for (int y : iv) {
                out.mix(Integer.compareUnsigned(x, y));
                out.count();
            }
        }
        out.digestLine("intOps");

        long[] lv = {Long.MIN_VALUE, Long.MIN_VALUE + 1, -1L, 0L, 1L, 2L, Long.MAX_VALUE, 0x123456789abcdef0L};
        int[] lrots = {-65, -64, -1, 0, 1, 63, 64, 65};
        int[] radices = {-5, 0, 1, 2, 8, 10, 16, 36, 37};
        for (long x : lv) {
            out.mix(Long.bitCount(x));
            out.mix(Long.numberOfLeadingZeros(x));
            out.mix(Long.numberOfTrailingZeros(x));
            out.mix(Long.reverseBytes(x));
            out.mix(Long.toHexString(x));
            out.mix(Long.toUnsignedString(x));
            out.count(6);
            for (int r : lrots) {
                out.mix(Long.rotateLeft(x, r));
                out.count();
            }
            for (long y : lv) {
                out.mix(Long.compareUnsigned(x, y));
                out.count();
            }
            for (int rad : radices) {
                out.mix(Long.toString(x, rad));
                out.count();
            }
        }
        out.digestLine("longOps");

        out.line("parseMin10", Long.parseLong("-9223372036854775808", 10));
        out.line("parseMax10", Long.parseLong("9223372036854775807", 10));
        out.line("parseMin36", Long.parseLong("-1y2p0ij32e8e8", 36));
        out.line("parsePlus", Long.parseLong("+42", 10));
        out.line("parseOverflow", out.catchEx(() -> Long.parseLong("9223372036854775808", 10)).equals("IAE") ? "NFE" : "BAD");
        out.line("parseEmpty", out.catchEx(() -> Long.parseLong("", 10)));
        out.line("parseSignOnly", out.catchEx(() -> Long.parseLong("-", 10)));
        out.line("parseNull", out.catchEx(() -> Long.parseLong(null, 10)));
        out.line("parseBadRadix1", out.catchEx(() -> Long.parseLong("1", 1)));
        out.line("parseBadRadix37", out.catchEx(() -> Long.parseLong("1", 37)));
        out.line("longCache", (Long.valueOf(0) == Long.valueOf(0)) + "," + (Long.valueOf(-128) == Long.valueOf(-128)) + "," + (Long.valueOf(127) == Long.valueOf(127)));
        out.line("longCmpNull", out.catchEx(() -> Long.valueOf(1).compareTo(null)));
        out.count(5);
        out.endSection("IntegerLong");
    }

    private static void testFloatDoubleShort(CheckOut out) {
        out.section("FloatDoubleShort");
        // All 65536 IEEE 754 binary16 values -> float
        for (int i = 0; i < 65536; i++) {
            out.mix(fmtF(Float.float16ToFloat((short) i)));
            out.count();
        }
        out.digestLine("fp16ToFloatAll");

        float[] fe = {Float.intBitsToFloat(0x7fc00000), Float.intBitsToFloat(0xffc00000), Float.NEGATIVE_INFINITY, Float.POSITIVE_INFINITY, -0.0f, 0.0f, Float.MIN_VALUE, 65504.0f, 65519.0f, 65520.0f, 1e-8f, 1.0f, -1.5f};
        for (float f : fe) {
            out.mix(Float.floatToFloat16(f));
            out.count();
        }
        Rng rng = new Rng(2003);
        for (int i = 0; i < 20000; i++) {
            float f = Float.intBitsToFloat(rng.nextInt());
            out.mix(Float.floatToFloat16(f));
            out.count();
        }
        out.digestLine("floatToFp16");

        // ShortUtils across all 65536 shorts
        for (int i = 0; i < 65536; i++) {
            short s = (short) i;
            out.mix(Short.reverseBytes(s));
            out.mix(Short.toUnsignedInt(s));
            out.mix(Short.toUnsignedLong(s));
            out.count(3);
        }
        out.digestLine("shortAll");

        out.line("fltMinNormal", fmtF(Float.MIN_NORMAL));
        out.line("fltIsFinite", Float.isFinite(1.0f) + "," + Float.isFinite(Float.POSITIVE_INFINITY) + "," + Float.isFinite(Float.NaN));
        out.line("fltCmp", Float.compare(-0.0f, 0.0f) + "," + Float.compare(Float.POSITIVE_INFINITY, Float.NaN));
        out.line("dblCmp", Double.compare(-0.0, 0.0) + "," + Double.compare(Double.POSITIVE_INFINITY, Double.NaN));
        out.count(4);
        out.endSection("FloatDoubleShort");
    }

    private static void testNumberBigDecimal(CheckOut out) {
        out.section("NumberBigDecimal");

        // Number conversions
        Number ni = 42;
        Number nl = 0x1_0000_0005L;
        Number nd = 1e30;
        Number nNan = Double.NaN;
        Number nInf = Double.NEGATIVE_INFINITY;
        Number nfNan = Float.NaN;
        out.line("numInt", ni.intValue() + "," + ni.longValue() + "," + fmtF(ni.floatValue()) + "," + fmtD(ni.doubleValue()));
        out.line("numLongToInt", nl.intValue());
        out.line("numBigDblToInt", nd.intValue() + "," + nd.longValue());
        out.line("numNanToInt", nNan.intValue() + "," + nNan.longValue() + "," + nfNan.intValue());
        out.line("numNegInfToInt", nInf.intValue() + "," + nInf.longValue());
        out.line("numDblZeroEq", Double.valueOf(-0.0).equals(Double.valueOf(0.0)));
        out.line("numDblNanEq", Double.valueOf(Double.NaN).equals(Double.valueOf(Double.NaN)));
        out.count(7);

        // BigDecimal(double) & ToBigIntegerExact
        double[] bdVals = {0.0, -0.0, 0.1, 0.5, 1.25, Double.MIN_VALUE, 1e-300, 1e100, Double.MAX_VALUE};
        for (double d : bdVals) {
            BigDecimal bd = new BigDecimal(d);
            out.line("bd_" + fmtD(d), bd.toBigInteger().toString());
            out.count();
        }
        out.line("bdNaN", out.catchEx(() -> new BigDecimal(Double.NaN)));
        out.line("bdInf", out.catchEx(() -> new BigDecimal(Double.POSITIVE_INFINITY)));
        out.line("bdExactPosExp", new BigDecimal(BigInteger.valueOf(3)).movePointRight(2).toBigIntegerExact().toString());
        out.line("bdExactNegExpOk", new BigDecimal(BigInteger.valueOf(300)).movePointLeft(2).toBigIntegerExact().toString());
        out.line("bdExactNegExpFail", out.catchEx(() -> new BigDecimal(BigInteger.valueOf(305)).movePointLeft(2).toBigIntegerExact()));
        out.line("bdStr01", new BigDecimal(0.1).toString());
        out.line("bdStrPlain", new BigDecimal(BigInteger.valueOf(123), 2).toString());
        out.line("bdStrSciPos", new BigDecimal(BigInteger.valueOf(123), -2).toString());
        out.line("bdStrSciNeg", new BigDecimal(BigInteger.valueOf(123), 9).toString());
        out.line("bdStrZero", BigDecimal.ZERO.toString());
        out.count(7);

        // NumberUtils.CreateBigInteger
        out.line("biEmpty", out.catchEx(() -> new BigInteger(new byte[0])));
        out.line("biPos", new BigInteger(new byte[]{0x01, 0x02}).toString());
        out.line("biNeg", new BigInteger(new byte[]{(byte) 0xff, (byte) 0xfe}).toString());
        out.line("biSignNeg", new BigInteger(-1, new byte[]{(byte) 0x80, 0x01}).toString());
        out.line("biSignPos", new BigInteger(1, new byte[]{(byte) 0x80, 0x01}).toString());
        out.line("biSignZeroOk", new BigInteger(0, new byte[]{0, 0}).toString());
        out.line("biSignPosZero", new BigInteger(1, new byte[]{0, 0}).toString());
        out.line("biSignZeroBad", out.catchEx(() -> new BigInteger(0, new byte[]{0, 1})));
        out.line("biSignBad", out.catchEx(() -> new BigInteger(2, new byte[]{1})));
        out.line("biNegBits", out.catchEx(() -> new BigInteger(-1, new Random(1))));
        out.line("biZeroBits", new BigInteger(0, new Random(1)).toString());
        BigInteger[] bcVals = {
                BigInteger.ZERO, BigInteger.ONE, BigInteger.valueOf(-1),
                BigInteger.valueOf(7), BigInteger.valueOf(-7), BigInteger.valueOf(-8),
                BigInteger.valueOf(Long.MIN_VALUE), BigInteger.valueOf(Long.MAX_VALUE),
                BigInteger.ONE.shiftLeft(100), BigInteger.ONE.shiftLeft(100).negate()
        };
        for (int i = 0; i < bcVals.length; i++) {
            out.line("biBitCount_" + i, bcVals[i].bitCount());
        }
        out.count(17);
        out.endSection("NumberBigDecimal");
    }

    private static void testRandoms(CheckOut out) {
        out.section("Randoms");

        // Exact bit-for-bit SplittableRandom comparison with JDK 21
        SplittableRandom sr = new SplittableRandom(123456789L);
        for (int i = 0; i < 10000; i++) {
            out.mix(fmtD(sr.nextDouble()));
            out.count();
        }
        out.digestLine("srDouble10k");

        int[][] bounds = {{0, 1}, {0, 10}, {-100, 100}, {0, 64}, {-2_000_000_000, 2_000_000_000}, {Integer.MIN_VALUE, Integer.MAX_VALUE}};
        for (int[] b : bounds) {
            for (int i = 0; i < 2000; i++) {
                out.mix(sr.nextInt(b[0], b[1]));
                out.count();
            }
        }
        out.digestLine("srNextInt12k");
        out.line("srBadBound", out.catchEx(() -> sr.nextInt(5, 5)));
        out.line("srBadBound2", out.catchEx(() -> sr.nextInt(6, 5)));

        Random r = new Random(42);
        out.line("rNextInt0", out.catchEx(() -> r.nextInt(0)));
        out.line("rNextIntNeg", out.catchEx(() -> r.nextInt(-1)));
        out.line("rNextIntEq", out.catchEx(() -> r.nextInt(5, 5)));
        out.line("rNextIntGt", out.catchEx(() -> r.nextInt(6, 5)));
        out.line("rNextLong0", out.catchEx(() -> r.nextLong(0)));
        out.line("rNextLongEq", out.catchEx(() -> r.nextLong(5, 5)));
        out.line("rNextFloat0", out.catchEx(() -> r.nextFloat(0.0f)));
        out.line("rNextFloatNeg", out.catchEx(() -> r.nextFloat(-1.0f)));
        out.line("rNextFloatNaN", out.catchEx(() -> r.nextFloat(Float.NaN)));
        out.line("rNextFloatInf", out.catchEx(() -> r.nextFloat(Float.POSITIVE_INFINITY)));
        out.line("rNextFloatEq", out.catchEx(() -> r.nextFloat(5.0f, 5.0f)));

        // The numbers themselves, method by method
        for (long seed : new long[] { 0, 1, 42, -1, Long.MAX_VALUE, Long.MIN_VALUE, 0x123456789ABCDEFL }) {
            Random x = new Random(seed);
            for (int i = 0; i < 300; i++) {
                out.mix(x.nextInt());
                out.mix(x.nextInt(1 + i * 7));
                out.mix(x.nextInt(1 << (i % 31)));
                out.mix(x.nextInt(Integer.MAX_VALUE - i));
                out.mix(x.nextInt(-i, i + 1));
                out.mix(x.nextInt(100, 100 + (1 << (i % 30))));
                out.mix(x.nextInt(Integer.MIN_VALUE + i, Integer.MAX_VALUE - i));
                out.mix(x.nextLong());
                out.mix(x.nextLong(1 + i * 1_000_000_007L));
                out.mix(x.nextLong(1L << (i % 63)));
                out.mix(x.nextLong(Long.MAX_VALUE - i));
                out.mix(x.nextLong(-i, i + 1));
                out.mix(x.nextLong(Long.MIN_VALUE + i, Long.MAX_VALUE - i));
                out.mix(x.nextBoolean());
                out.mixFloat(x.nextFloat());
                out.mixFloat(x.nextFloat(0.1f + i));
                out.mixFloat(x.nextFloat(-i, i + 0.5f));
                out.mixFloat(x.nextFloat(-Float.MAX_VALUE, Float.MAX_VALUE));
                out.mixDouble(x.nextDouble());
                out.mix((long) (x.nextGaussian() * 1e9)); // its last digits depend on the logarithm of the platform
                byte[] bytes = new byte[i % 11];
                x.nextBytes(bytes);
                for (byte b : bytes) out.mix((long) b);
                out.count(21);
            }

            for (int v : x.ints(100, -50, 1000).toArray()) out.mix(v);
            java.util.List<Integer> list = new java.util.ArrayList<>();
            for (int v = 0; v < 100; v++) list.add(v);
            java.util.Collections.shuffle(list, x);
            for (int v : list) out.mix(v);
            out.count(2);
            out.digestLine("random " + seed);
        }

        out.endSection("Randoms");
    }
}
