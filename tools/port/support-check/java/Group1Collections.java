import java.util.*;
import java.util.concurrent.*;
import java.util.stream.Collectors;

final class Group1Collections {
    enum SampleEnum {
        ALPHA, BETA, GAMMA, DELTA
    }

    static final class Pair implements Comparable<Pair> {
        final int key;
        final int id;
        Pair(int key, int id) { this.key = key; this.id = id; }
        @Override public int compareTo(Pair o) { return Integer.compare(this.key, o.key); }
        @Override public String toString() { return key + ":" + id; }
    }

    static void run(CheckOut out) {
        testTreeMap(out);
        testTreeSet(out);
        testLinkedDictionary(out);
        testArrayDeque(out);
        testPriorityQueue(out);
        testBitSet(out);
        testIdentityHashMap(out);
        testWeakHashMap(out);
        testCopyOnWrite(out);
        testEnumCollections(out);
        testCollectionsUtils(out);
        testCollectionUtilsAndViews(out);
        testEqualityAndHash(out);
    }

    private static String fmtMapEntries(Iterable<? extends Map.Entry<?, ?>> entries) {
        StringBuilder sb = new StringBuilder("[");
        boolean first = true;
        for (Map.Entry<?, ?> e : entries) {
            if (!first) sb.append(",");
            first = false;
            sb.append(CheckOut.fmtNullable(e.getKey())).append("=").append(CheckOut.fmtNullable(e.getValue()));
        }
        return sb.append("]").toString();
    }

    private static String fmtIter(Iterable<?> items) {
        StringBuilder sb = new StringBuilder("[");
        boolean first = true;
        for (Object x : items) {
            if (!first) sb.append(",");
            first = false;
            sb.append(CheckOut.fmtNullable(x));
        }
        return sb.append("]").toString();
    }

    private static void testTreeMap(CheckOut out) {
        out.section("TreeMap");

        // String natural order (UTF-16 code units, not culture)
        TreeMap<String, Integer> sm = new TreeMap<>();
        String[] strs = {"a", "B", "_", "~", "\u00e9", "e\u0301", "\ud83d\ude00", "\ue000", ""};
        for (int i = 0; i < strs.length; i++) {
            sm.put(strs[i], i);
            out.count();
        }
        out.line("strOrder", fmtMapEntries(sm.entrySet()));

        // Double natural order (-Inf, -1, -0.0, +0.0, 1, +Inf, NaN)
        TreeMap<Double, Integer> dm = new TreeMap<>();
        double[] dvals = {Double.NaN, Double.POSITIVE_INFINITY, 1.0, 0.0, -0.0, -1.0, Double.NEGATIVE_INFINITY};
        for (int i = 0; i < dvals.length; i++) {
            dm.put(dvals[i], i);
            out.count();
        }
        out.line("dblCount", dm.size());
        out.line("dblOrder", fmtMapEntries(dm.entrySet()));

        // Float natural order
        TreeMap<Float, Integer> fm = new TreeMap<>();
        float[] fvals = {Float.NaN, Float.POSITIVE_INFINITY, 1.0f, 0.0f, -0.0f, -1.0f, Float.NEGATIVE_INFINITY};
        for (int i = 0; i < fvals.length; i++) {
            fm.put(fvals[i], i);
            out.count();
        }
        out.line("fltCount", fm.size());
        out.line("fltOrder", fmtMapEntries(fm.entrySet()));

        // Dict constructor + comparator
        Map<String, Integer> seed = new HashMap<>();
        seed.put("b", 2);
        seed.put("A", 1);
        seed.put("c", 3);
        TreeMap<String, Integer> fromDict = new TreeMap<>(seed);
        out.line("fromDict", fmtMapEntries(fromDict.entrySet()));

        TreeMap<Integer, String> rev = new TreeMap<>(Collections.reverseOrder());
        rev.put(1, "one");
        rev.put(3, "three");
        rev.put(2, "two");
        out.line("revOrder", fmtMapEntries(rev.entrySet()));
        out.line("revLower2", CheckOut.fmtNullable(rev.lowerEntry(2)));
        out.line("revTail2T", fmtMapEntries(rev.tailMap(2, true).entrySet()));
        out.line("revTail2F", fmtMapEntries(rev.tailMap(2, false).entrySet()));

        // Empty exceptions
        TreeMap<Integer, String> empty = new TreeMap<>();
        out.line("emptyFirst", out.catchVal(empty::firstKey, Object::toString));
        out.line("emptyLast", out.catchVal(empty::lastKey, Object::toString));
        out.line("emptyLower", CheckOut.fmtNullable(empty.lowerEntry(5)));

        // ComputeIfAbsent edge cases: fn returning null, existing key mapped to null
        TreeMap<String, String> cia = new TreeMap<>();
        String r1 = cia.computeIfAbsent("k1", k -> null);
        out.count();
        out.line("ciaNullRet", CheckOut.fmtNullable(r1) + ",has=" + cia.containsKey("k1") + ",sz=" + cia.size());
        cia.put("k2", null);
        String r2 = cia.computeIfAbsent("k2", k -> "computed");
        out.count();
        out.line("ciaNullVal", r2 + ",val=" + cia.get("k2") + ",sz=" + cia.size());
        String r3 = cia.computeIfAbsent("k2", k -> "other");
        out.count();
        out.line("ciaPresent", r3 + ",sz=" + cia.size());

        // TailMap returns a detached copy in C# because callers hold SortedDictionary (see docs/java-to-csharp.md).
        TreeMap<Integer, String> tmLive = new TreeMap<>();
        tmLive.put(1, "a"); tmLive.put(2, "b"); tmLive.put(3, "c");
        NavigableMap<Integer, String> tail = tmLive.tailMap(2, true);
        out.line("tailCopy", fmtMapEntries(tail.entrySet()));
        out.count();

        // Randomized 30k ops
        Rng rng = new Rng(101);
        TreeMap<Integer, Integer> m = new TreeMap<>();
        for (int i = 0; i < 30000; i++) {
            int op = rng.nextInt(8);
            int k = rng.nextInt(200) - 50;
            out.count();
            if (op == 0 || op == 1) {
                int v = rng.nextInt(1000);
                Integer prev = m.put(k, v);
                out.mix(prev == null ? -1 : prev);
            } else if (op == 2) {
                Integer prev = m.remove(k);
                out.mix(prev == null ? -1 : prev);
            } else if (op == 3) {
                Integer v = m.get(k);
                out.mix(v == null ? -1 : v);
            } else if (op == 4) {
                Map.Entry<Integer, Integer> le = m.lowerEntry(k);
                out.mix(le == null ? -999 : le.getKey() * 10000L + le.getValue());
            } else if (op == 5) {
                out.mix(m.isEmpty() ? -999 : m.firstKey());
            } else if (op == 6) {
                out.mix(m.isEmpty() ? -999 : m.lastKey());
            } else {
                SortedMap<Integer, Integer> t = m.tailMap(k, (i & 1) == 0);
                out.mix(t.size());
                int cnt = 0;
                for (Map.Entry<Integer, Integer> e : t.entrySet()) {
                    out.mix(e.getKey() * 31 + e.getValue());
                    if (++cnt == 3) break;
                }
            }
            if ((i & 1023) == 1023) {
                out.mix(m.size());
                for (Map.Entry<Integer, Integer> e : m.entrySet()) {
                    out.mix(e.getKey() * 17 + e.getValue());
                }
            }
        }
        out.digestLine("rand30k");
        out.endSection("TreeMap");
    }

    private static void testTreeSet(CheckOut out) {
        out.section("TreeSet");

        TreeSet<String> ss = new TreeSet<>(Arrays.asList("a", "B", "_", "~", "\u00e9", "e\u0301", "\ud83d\ude00", "\ue000", ""));
        out.count(ss.size());
        out.line("strOrder", fmtIter(ss));

        TreeSet<Double> ds = new TreeSet<>(Arrays.asList(Double.NaN, Double.POSITIVE_INFINITY, 1.0, 0.0, -0.0, -1.0, Double.NEGATIVE_INFINITY));
        out.count(ds.size());
        out.line("dblOrder", fmtIter(ds));

        TreeSet<Float> fs = new TreeSet<>(Arrays.asList(Float.NaN, Float.POSITIVE_INFINITY, 1.0f, 0.0f, -0.0f, -1.0f, Float.NEGATIVE_INFINITY));
        out.count(fs.size());
        out.line("fltOrder", fmtIter(fs));

        // Copy constructor preserves comparator
        TreeSet<Integer> rev = new TreeSet<>(Collections.reverseOrder());
        rev.add(1); rev.add(5); rev.add(3);
        TreeSet<Integer> copy = new TreeSet<>(rev);
        out.line("copyRev", fmtIter(copy));
        out.line("revCeil4", CheckOut.fmtNullable(rev.ceiling(4)));
        out.line("revHead3T", fmtIter(rev.headSet(3, true)));
        out.line("revHead3F", fmtIter(rev.headSet(3, false)));

        // Empty set
        TreeSet<String> empty = new TreeSet<>();
        out.line("emptyPollFirst", CheckOut.fmtNullable(empty.pollFirst()));
        out.line("emptyPollLast", CheckOut.fmtNullable(empty.pollLast()));
        out.line("emptyLast", out.catchVal(empty::last, Object::toString));
        out.line("emptyCeil", CheckOut.fmtNullable(empty.ceiling("a")));
        out.line("emptyIsEmpty", empty.isEmpty());
        out.count(4);

        // HeadSet live view check
        TreeSet<Integer> hsBase = new TreeSet<>(Arrays.asList(1, 2, 3, 4, 5));
        NavigableSet<Integer> hs = hsBase.headSet(4, false);
        hsBase.add(0);
        out.line("headSetLive", fmtIter(hs));
        out.count();

        // Randomized 30k ops
        Rng rng = new Rng(202);
        TreeSet<Integer> s = new TreeSet<>();
        for (int i = 0; i < 30000; i++) {
            int op = rng.nextInt(8);
            int k = rng.nextInt(200) - 50;
            out.count();
            if (op <= 2) {
                out.mix(s.add(k));
            } else if (op == 3) {
                out.mix(s.remove(k));
            } else if (op == 4) {
                Integer c = s.ceiling(k);
                out.mix(c == null ? -999 : c);
            } else if (op == 5) {
                Integer pf = s.pollFirst();
                out.mix(pf == null ? -999 : pf);
            } else if (op == 6) {
                Integer pl = s.pollLast();
                out.mix(pl == null ? -999 : pl);
            } else {
                NavigableSet<Integer> h = s.headSet(k, (i & 1) == 0);
                out.mix(h.size());
                int cnt = 0;
                for (Integer x : h) {
                    out.mix(x);
                    if (++cnt == 3) break;
                }
            }
            if ((i & 1023) == 1023) {
                out.mix(s.size());
                out.mix(s.isEmpty() ? -999 : s.last());
                for (Integer x : s) out.mix(x);
            }
        }
        out.digestLine("rand30k");
        out.endSection("TreeSet");
    }

    private static void testLinkedDictionary(CheckOut out) {
        out.section("LinkedDictionary");
        LinkedHashMap<String, Integer> m = new LinkedHashMap<>();
        m.put("c", 1); m.put("a", 2); m.put("b", 3);
        m.put("a", 20); // overwrite must keep position
        out.line("afterOverwrite", fmtMapEntries(m.entrySet()));
        m.remove("c");
        m.put("c", 10); // re-insert moves to end
        out.line("afterReinsert", fmtMapEntries(m.entrySet()));
        out.line("keys", fmtIter(m.keySet()));
        out.line("values", fmtIter(m.values()));

        // Live keySet view check
        Set<String> ks = m.keySet();
        m.put("d", 4);
        out.line("liveKeySet", fmtIter(ks));
        out.count(6);

        Rng rng = new Rng(303);
        LinkedHashMap<Integer, Integer> lm = new LinkedHashMap<>();
        for (int i = 0; i < 20000; i++) {
            int op = rng.nextInt(5);
            int k = rng.nextInt(120);
            out.count();
            if (op <= 1) {
                lm.put(k, rng.nextInt(1000));
            } else if (op == 2) {
                out.mix(lm.remove(k) != null);
            } else if (op == 3) {
                Integer v = lm.get(k);
                out.mix(v == null ? -1 : v);
            } else if (op == 4 && i % 500 == 0) {
                lm.clear();
            }
            if ((i & 511) == 511) {
                out.mix(lm.size());
                for (Map.Entry<Integer, Integer> e : lm.entrySet()) {
                    out.mix(e.getKey() * 31 + e.getValue());
                }
            }
        }
        out.digestLine("rand20k");
        out.endSection("LinkedDictionary");
    }

    private static void testArrayDeque(CheckOut out) {
        out.section("ArrayDeque");
        ArrayDeque<String> dq = new ArrayDeque<>();
        out.line("emptyPeek", CheckOut.fmtNullable(dq.peek()));
        out.line("emptyPollFirst", CheckOut.fmtNullable(dq.pollFirst()));
        out.line("emptyPop", out.catchEx(dq::pop));
        out.line("emptyRemove", out.catchEx(() -> dq.remove()));
        out.line("emptyGetFirst", out.catchEx(dq::getFirst));
        out.line("emptyGetLast", out.catchEx(dq::getLast));
        out.line("emptyRemoveFirst", out.catchEx(dq::removeFirst));
        out.line("emptyRemoveLast", out.catchEx(dq::removeLast));
        out.line("nullLast", out.catchEx(() -> dq.addLast(null)));
        out.line("nullPush", out.catchEx(() -> dq.push(null)));
        out.line("emptyText", dq.toString());
        dq.add("b");
        dq.add("c");
        dq.push("a");
        out.line("text", dq.toString());
        out.line("removeB", dq.remove("b"));
        out.line("removeX", dq.remove("x"));
        out.line("rest", fmtIter(dq));

        Rng rng = new Rng(808);
        ArrayDeque<Integer> d = new ArrayDeque<>(3);
        for (int i = 0; i < 30000; i++) {
            // runs that grow and runs that shrink, so that the ring wraps at many sizes
            int op = rng.nextInt(12);
            if (i / 700 % 2 == 1 && op > 2 && op < 7) op += 4;
            int v = rng.nextInt(100);
            out.count();
            if (op < 4) {
                d.addLast(v);
            } else if (op < 7) {
                d.push(v);
            } else if (op == 7) {
                Integer first = d.pollFirst();
                out.mix(first == null ? -1 : first);
            } else if (op == 8 && !d.isEmpty()) {
                out.mix(d.removeLast());
            } else if (op == 9 && !d.isEmpty()) {
                out.mix(d.pop());
            } else if (op == 10) {
                out.mix(d.remove((Object) v));
            } else if (op == 11 && !d.isEmpty()) {
                out.mix(d.contains(v));
                out.mix(d.getFirst());
                out.mix(d.getLast());
                out.mix(d.peek());
            }

            if (i % 9973 == 0) d.clear();
            if ((i & 127) != 127) continue;
            out.mix(d.size());
            for (int x : d) out.mix(x);
            for (Iterator<Integer> it = d.descendingIterator(); it.hasNext(); ) out.mix(it.next());
            out.mix(0);
            for (Object x : d.toArray()) out.mix((Integer) x);
        }

        out.digestLine("rand30k");
        out.line("randText", d.toString());
        out.endSection("ArrayDeque");
    }

    private static void testPriorityQueue(CheckOut out) {
        out.section("JavaPriorityQueue");

        PriorityQueue<String> spq = new PriorityQueue<>();
        for (String s : new String[]{"a", "B", "_", "~", "\u00e9", "e\u0301", "\ud83d\ude00", "\ue000", ""}) {
            spq.offer(s);
        }
        List<String> sOut = new ArrayList<>();
        while (!spq.isEmpty()) sOut.add(spq.poll());
        out.count(sOut.size());
        out.line("strOrder", fmtIter(sOut));

        PriorityQueue<Double> dpq = new PriorityQueue<>();
        for (double d : new double[]{Double.NaN, Double.POSITIVE_INFINITY, 1.0, 0.0, -0.0, -1.0, Double.NEGATIVE_INFINITY}) {
            dpq.offer(d);
        }
        List<Double> dOut = new ArrayList<>();
        while (!dpq.isEmpty()) dOut.add(dpq.poll());
        out.count(dOut.size());
        out.line("dblOrder", fmtIter(dOut));

        PriorityQueue<Float> fpq = new PriorityQueue<>();
        for (float f : new float[]{Float.NaN, Float.POSITIVE_INFINITY, 1.0f, 0.0f, -0.0f, -1.0f, Float.NEGATIVE_INFINITY}) {
            fpq.offer(f);
        }
        List<Float> fOut = new ArrayList<>();
        while (!fpq.isEmpty()) fOut.add(fpq.poll());
        out.count(fOut.size());
        out.line("fltOrder", fmtIter(fOut));

        PriorityQueue<String> empty = new PriorityQueue<>();
        out.line("emptyPeek", CheckOut.fmtNullable(empty.peek()));
        out.line("emptyPoll", CheckOut.fmtNullable(empty.poll()));
        out.line("offerNull", out.catchEx(() -> empty.offer(null)));
        out.count(2);

        PriorityQueue<Integer> rev = new PriorityQueue<>(Collections.reverseOrder());
        rev.offer(3); rev.offer(1); rev.offer(5); rev.offer(3);
        out.line("revPeek", rev.peek());
        Object[] arr = rev.toArray();
        Arrays.sort(arr);
        out.line("revToArraySorted", fmtIter(Arrays.asList(arr)));
        List<Integer> drained = new ArrayList<>();
        while (!rev.isEmpty()) drained.add(rev.poll());
        out.line("revDrain", fmtIter(drained));
        out.count(4);

        Rng rng = new Rng(404);
        PriorityQueue<Integer> pq = new PriorityQueue<>();
        for (int i = 0; i < 30000; i++) {
            int op = rng.nextInt(5);
            out.count();
            if (op <= 2) {
                pq.offer(rng.nextInt(500) - 250);
            } else if (op == 3) {
                Integer v = pq.peek();
                out.mix(v == null ? -999 : v);
            } else {
                Integer v = pq.poll();
                out.mix(v == null ? -999 : v);
            }
            out.mix(pq.size());
        }
        out.digestLine("rand30k");

        // elements that are equal for the comparer and can be told apart: the order they come out in, and that of the array
        PriorityQueue<int[]> ties = new PriorityQueue<>((a, b) -> Integer.compare(a[0], b[0]));
        for (int i = 0; i < 30000; i++) {
            out.count();
            if (rng.nextInt(5) <= 2) {
                ties.offer(new int[]{rng.nextInt(6), i});
            } else if (!ties.isEmpty()) {
                out.mix(ties.poll()[1]);
            }
            if (i % 1000 == 0) {
                for (int[] tie : ties.toArray(new int[0][])) out.mix(tie[1]);
            }
        }
        while (!ties.isEmpty()) out.mix(ties.poll()[1]);
        out.digestLine("ties30k");
        out.endSection("JavaPriorityQueue");
    }

    private static void testBitSet(CheckOut out) {
        out.section("JavaBitSet");

        // Constructor sizes
        for (int n : new int[]{0, 1, 63, 64, 65, 128}) {
            BitSet bs = new BitSet(n);
            out.line("size_" + n, bs.size());
            out.count();
        }
        out.line("ctorNeg", out.catchEx(() -> new BitSet(-1)).equals("NASE") ? "NEG_EX" : "BAD");

        // Negative / bad-range bounds checks
        BitSet b = new BitSet(64);
        out.line("getNeg", out.catchEx(() -> b.get(-1)));
        out.line("setNeg", out.catchEx(() -> b.set(-1)));
        out.line("clearNeg", out.catchEx(() -> b.clear(-1)));
        out.line("flipNeg", out.catchEx(() -> b.flip(-1)));
        out.line("nextSetNeg", out.catchEx(() -> b.nextSetBit(-1)));
        out.line("nextClearNeg", out.catchEx(() -> b.nextClearBit(-1)));
        out.line("prevSetM1", out.catchVal(() -> b.previousSetBit(-1), Object::toString));
        out.line("prevSetM2", out.catchEx(() -> b.previousSetBit(-2)));
        out.line("setBadRange1", out.catchEx(() -> b.set(-1, 3)));
        out.line("setBadRange2", out.catchEx(() -> b.set(5, 3)));
        out.line("clearBadRange1", out.catchEx(() -> b.clear(-1, 3)));
        out.line("clearBadRange2", out.catchEx(() -> b.clear(5, 3)));
        out.line("flipBadRange1", out.catchEx(() -> b.flip(-1, 3)));
        out.line("flipBadRange2", out.catchEx(() -> b.flip(5, 3)));

        // High indices and trailing words
        BitSet b1 = new BitSet(0);
        b1.set(0);
        b1.set(63);
        b1.set(64);
        b1.set(200);
        out.line("b1Card", b1.cardinality());
        out.line("b1Next64", b1.nextSetBit(64));
        out.line("b1Next65", b1.nextSetBit(65));
        out.line("b1Next201", b1.nextSetBit(201));
        out.line("b1NextClear0", b1.nextClearBit(0));
        out.line("b1NextClear63", b1.nextClearBit(63));
        out.line("b1NextClear500", b1.nextClearBit(500));
        out.line("b1Prev199", b1.previousSetBit(199));
        out.line("b1Prev500", b1.previousSetBit(500));
        out.line("b1Hash", b1.hashCode());
        out.count(9);

        // Self-aliasing
        BitSet sa = new BitSet(128);
        sa.set(10, 80);
        sa.and(sa);
        out.line("selfAnd", sa.cardinality());
        sa.or(sa);
        out.line("selfOr", sa.cardinality());
        sa.xor(sa);
        out.line("selfXor", sa.cardinality() + "," + sa.isEmpty());
        sa.set(5, 70);
        sa.andNot(sa);
        out.line("selfAndNot", sa.cardinality() + "," + sa.isEmpty());
        out.count(4);

        // Randomized 50k ops on two BitSets
        Rng rng = new Rng(505);
        BitSet x = new BitSet(0);
        BitSet y = new BitSet(64);
        for (int i = 0; i < 50000; i++) {
            int op = rng.nextInt(15);
            int idx = rng.nextInt(320);
            int idx2 = rng.nextInt(320);
            int lo = Math.min(idx, idx2);
            int hi = Math.max(idx, idx2);
            out.count();
            switch (op) {
                case 0 -> x.set(idx);
                case 1 -> x.set(idx, rng.nextBoolean());
                case 2 -> x.set(lo, hi);
                case 3 -> x.clear(idx);
                case 4 -> x.clear(lo, hi);
                case 5 -> x.flip(idx);
                case 6 -> x.flip(lo, hi);
                case 7 -> out.mix(x.get(idx));
                case 8 -> out.mix(x.nextSetBit(idx));
                case 9 -> out.mix(x.nextClearBit(idx));
                case 10 -> out.mix(x.previousSetBit(idx));
                case 11 -> {
                    if (i % 17 == 0) x.and(y);
                    else y.set(lo, hi);
                }
                case 12 -> {
                    if (i % 19 == 0) x.or(y);
                    else if (i % 19 == 1) x.xor(y);
                    else if (i % 19 == 2) x.andNot(y);
                    else y.flip(idx);
                }
                case 13 -> {
                    BitSet cl = (BitSet) x.clone();
                    out.mix(cl.equals(x));
                    out.mix(cl.hashCode() == x.hashCode());
                }
                case 14 -> {
                    if (i % 200 == 0) x.clear();
                    out.mix(x.cardinality());
                    out.mix(x.isEmpty());
                    out.mix(x.equals(y));
                    out.mix(x.hashCode());
                }
            }
            if ((i & 1023) == 1023) {
                out.mix(x.cardinality());
                out.mix(x.hashCode());
                out.mix(x.equals(y));
                out.mix(x.nextSetBit(0));
                out.mix(x.previousSetBit(350));
            }
        }
        out.digestLine("rand50k");
        out.endSection("JavaBitSet");
    }

    private static void testIdentityHashMap(CheckOut out) {
        out.section("IdentityHashMap");
        IdentityHashMap<String, Integer> m = new IdentityHashMap<>();
        String a1 = new String(new char[]{'a', 'b', 'c'});
        String a2 = new String(new char[]{'a', 'b', 'c'});
        m.put(a1, 1);
        m.put(a2, 2);
        out.line("distinctSize", m.size());
        out.line("getA1", m.get(a1));
        out.line("getA2", m.get(a2));
        out.line("containsLiteral", m.containsKey("abc"));
        // IdentityHashMap inherits Dictionary in C# and rejects null keys (see docs/java-to-csharp.md).
        out.line("nullKey", "SKIPPED_DICT_NO_NULL_KEY");
        out.line("removeNull", "SKIPPED_DICT_NO_NULL_KEY");
        out.count(5);

        // Equality uses reference identity for keys and values
        Object k1 = new Object();
        Object v1 = new String(new char[]{'x'});
        Object v2 = new String(new char[]{'x'});
        IdentityHashMap<Object, Object> e1 = new IdentityHashMap<>();
        IdentityHashMap<Object, Object> e2 = new IdentityHashMap<>();
        e1.put(k1, v1);
        e2.put(k1, v2);
        out.line("eqDiffValRef", e1.equals(e2));
        e2.put(k1, v1);
        out.line("eqSameRef", e1.equals(e2));
        out.count(2);

        // Randomized ops using small pool of object keys
        Object[] pool = new Object[40];
        for (int i = 0; i < pool.length; i++) pool[i] = i;
        Rng rng = new Rng(606);
        IdentityHashMap<Object, Integer> im = new IdentityHashMap<>();
        for (int i = 0; i < 10000; i++) {
            int op = rng.nextInt(4);
            Object k = pool[rng.nextInt(pool.length)];
            out.count();
            if (op <= 1) {
                im.put(k, rng.nextInt(100));
            } else if (op == 2) {
                out.mix(im.remove(k) != null);
            } else {
                Integer v = im.get(k);
                out.mix(v == null ? -1 : v);
            }
            out.mix(im.size());
        }
        out.digestLine("rand10k");
        out.endSection("IdentityHashMap");
    }

    private static void allocateWeakEntries(WeakHashMap<Object, String> map, int count) {
        for (int i = 0; i < count; i++) {
            map.put(new Object(), "v" + i);
        }
    }

    private static void testWeakHashMap(CheckOut out) {
        out.section("WeakHashMap");
        WeakHashMap<Object, String> wm = new WeakHashMap<>();
        Object kept = new Object();
        wm.put(kept, "alive");
        out.line("nullKey", out.catchVal(() -> { wm.put(null, "nil"); return wm.get(null); }, Object::toString));
        wm.remove(null);
        allocateWeakEntries(wm, 200);
        for (int i = 0; i < 5 && wm.size() > 1; i++) {
            System.gc();
            try { Thread.sleep(20); } catch (InterruptedException ignored) {}
            wm.size();
        }
        out.line("keptStillPresent", wm.get(kept));
        out.line("reclaimedDead", wm.size() == 1);
        out.count(3);
        out.endSection("WeakHashMap");
    }

    private static void testCopyOnWrite(CheckOut out) {
        out.section("CopyOnWrite");
        CopyOnWriteArrayList<String> list = new CopyOnWriteArrayList<>();
        list.add("a"); list.add("b"); list.add("c");
        List<String> seen = new ArrayList<>();
        for (String s : list) {
            seen.add(s);
            if (s.equals("a")) {
                list.add("d");
                list.remove("b");
            }
        }
        out.line("cowListSnapshot", fmtIter(seen));
        out.line("cowListAfter", fmtIter(list));
        out.count(2);

        CopyOnWriteArraySet<String> set = new CopyOnWriteArraySet<>();
        out.line("cowSetAdd1", set.add("x"));
        out.line("cowSetAddDup", set.add("x"));
        set.add("y");
        List<String> setSeen = new ArrayList<>();
        for (String s : set) {
            setSeen.add(s);
            if (s.equals("x")) set.add("z");
        }
        out.line("cowSetSnapshot", fmtIter(setSeen));
        out.line("cowSetAfter", fmtIter(set));
        out.count(4);

        Rng rng = new Rng(707);
        CopyOnWriteArrayList<Integer> rl = new CopyOnWriteArrayList<>();
        for (int i = 0; i < 10000; i++) {
            int op = rng.nextInt(6);
            out.count();
            if (op == 0) rl.add(rng.nextInt(50));
            else if (op == 1) rl.add(rl.isEmpty() ? 0 : rng.nextInt(rl.size() + 1), rng.nextInt(50));
            else if (op == 2 && !rl.isEmpty()) rl.remove(rng.nextInt(rl.size()));
            else if (op == 3) out.mix(rl.remove(Integer.valueOf(rng.nextInt(50))));
            else if (op == 4 && !rl.isEmpty()) rl.set(rng.nextInt(rl.size()), rng.nextInt(50));
            else out.mix(rl.indexOf(rng.nextInt(50)));
            if ((i & 511) == 511) {
                out.mix(rl.size());
                for (Integer x : rl) out.mix(x);
            }
        }
        out.digestLine("cowListRand10k");
        out.endSection("CopyOnWrite");
    }

    private static void testEnumCollections(CheckOut out) {
        out.section("EnumCollections");
        EnumSet<SampleEnum> es = EnumSet.of(SampleEnum.GAMMA, SampleEnum.ALPHA, SampleEnum.DELTA);
        out.line("enumSetOrder", fmtIter(es));
        out.line("enumSetAll", fmtIter(EnumSet.allOf(SampleEnum.class)));
        out.line("enumSetNone", fmtIter(EnumSet.noneOf(SampleEnum.class)));
        out.line("enumSetComp", fmtIter(EnumSet.complementOf(es)));

        // EnumMap inherits Dictionary in C# and preserves insertion order (see docs/java-to-csharp.md).
        EnumMap<SampleEnum, Integer> em = new EnumMap<>(SampleEnum.class);
        em.put(SampleEnum.ALPHA, 1);
        em.put(SampleEnum.BETA, 2);
        em.put(SampleEnum.GAMMA, 3);
        out.line("enumMapOrder", fmtMapEntries(em.entrySet()));
        out.line("enumMapMissing", CheckOut.fmtNullable(em.get(SampleEnum.DELTA)));
        out.count(6);
        out.endSection("EnumCollections");
    }

    private static void testCollectionsUtils(CheckOut out) {
        out.section("Collections");

        // Empty collections immutability
        List<String> el = Collections.emptyList();
        Map<String, String> em = Collections.emptyMap();
        Set<String> es = Collections.emptySet();
        out.line("emptyListAdd", out.catchEx(() -> el.add("x")));
        out.line("emptyListClear", out.catchEx(el::clear));
        out.line("emptyMapPut", out.catchEx(() -> em.put("a", "b")));
        out.line("emptyMapClear", out.catchEx(em::clear));
        out.line("emptyMapRem", out.catchEx(() -> em.remove("a")));
        out.line("emptySetAdd", out.catchEx(() -> es.add("x")));

        // SingletonList returns mutable List in C# because callers declare List<T> (see docs/java-to-csharp.md).
        List<String> sl = Collections.singletonList("a");
        Map<String, String> sm = Collections.singletonMap(null, "v");
        Set<String> ss = Collections.singleton(null);
        out.line("singleListSize", sl.size());
        out.line("singleMapNullKey", sm.get(null));
        out.line("singleMapPut", out.catchEx(() -> sm.put("a", "b")));
        out.line("singleSetNull", ss.contains(null));
        out.line("singleSetAdd", out.catchEx(() -> ss.add("x")));
        out.count(4);

        // ReverseOrder(null)
        Comparator<String> roNull = Collections.reverseOrder(null);
        List<String> roList = new ArrayList<>(Arrays.asList("a", "B", "c"));
        roList.sort(roNull);
        out.line("revOrderNull", fmtIter(roList));
        out.count();

        // Sort stability + string/double natural order
        List<Pair> pairs = new ArrayList<>(Arrays.asList(
                new Pair(2, 1), new Pair(1, 1), new Pair(2, 2), new Pair(1, 2), new Pair(2, 3), new Pair(0, 1)));
        Collections.sort(pairs);
        out.line("sortStable", fmtIter(pairs));
        List<Double> dblSort = new ArrayList<>(Arrays.asList(Double.NaN, 1.0, 0.0, -0.0, -1.0));
        Collections.sort(dblSort);
        out.line("sortDoubles", fmtIter(dblSort));
        List<String> strSort = new ArrayList<>(Arrays.asList("a", "B", "_", "~"));
        Collections.sort(strSort);
        out.line("sortStrings", fmtIter(strSort));
        out.count(3);

        // Unmodifiable views (live + keys/values immutability + null arg)
        Map<String, Integer> backingMap = new LinkedHashMap<>();
        backingMap.put("a", 1);
        Map<String, Integer> unmodMap = Collections.unmodifiableMap(backingMap);
        backingMap.put("b", 2);
        out.line("unmodMapLive", fmtMapEntries(unmodMap.entrySet()));
        out.line("unmodMapPut", out.catchEx(() -> unmodMap.put("c", 3)));
        out.line("unmodMapKeysClear", out.catchEx(() -> unmodMap.keySet().clear()));
        out.line("unmodMapValsClear", out.catchEx(() -> unmodMap.values().clear()));
        out.line("unmodMapNull", out.catchEx(() -> Collections.unmodifiableMap(null)));

        List<String> backingList = new ArrayList<>(Arrays.asList("x", "y"));
        List<String> unmodList = Collections.unmodifiableList(backingList);
        backingList.add("z");
        out.line("unmodListLive", fmtIter(unmodList));
        out.line("unmodListAdd", out.catchEx(() -> unmodList.add("w")));
        out.line("unmodListNull", out.catchEx(() -> Collections.unmodifiableList(null)));
        out.line("unmodSetNull", out.catchEx(() -> Collections.unmodifiableSet(null)));
        out.line("unmodCollNull", out.catchEx(() -> Collections.unmodifiableCollection(null)));
        out.count(2);

        // NewSetFromMap(IdentityHashMap)
        Set<String> idSet = Collections.newSetFromMap(new IdentityHashMap<>());
        String s1 = new String(new char[]{'a', 'b'});
        String s2 = new String(new char[]{'a', 'b'});
        idSet.add(s1);
        idSet.add(s2);
        out.line("newSetFromIdMap", idSet.size() + "," + idSet.contains("ab"));
        out.count();

        // BinarySearch, Reverse, Swap, NCopies
        List<Integer> bsList = new ArrayList<>(Arrays.asList(1, 3, 5, 7, 9));
        out.line("bsFound", Collections.binarySearch(bsList, 5));
        out.line("bsMiss", Collections.binarySearch(bsList, 4));
        Collections.reverse(bsList);
        out.line("reverse", fmtIter(bsList));
        Collections.swap(bsList, 0, 4);
        out.line("swap", fmtIter(bsList));
        out.line("nCopies0", fmtIter(Collections.nCopies(0, "x")));
        out.line("nCopies3", fmtIter(Collections.nCopies(3, "x")));
        out.line("nCopiesNeg", out.catchEx(() -> Collections.nCopies(-1, "x")));
        out.count(6);

        out.endSection("Collections");
    }

    private static void testCollectionUtilsAndViews(CheckOut out) {
        out.section("CollectionUtils");

        // MapToString
        Map<String, Integer> ms = new LinkedHashMap<>();
        ms.put("a", 1); ms.put("b", 2);
        out.line("mapToString", ms.toString());

        // ComputeIfAbsent / Compute / Merge / PutIfAbsent with nulls
        Map<String, String> m = new HashMap<>();
        out.line("ciaNullFn", CheckOut.fmtNullable(m.computeIfAbsent("a", k -> null)) + "," + m.containsKey("a"));
        m.put("b", null);
        out.line("ciaNullExisting", m.computeIfAbsent("b", k -> "v") + "," + m.get("b"));

        m.put("c", null);
        out.line("computeNullExistingRetNull", CheckOut.fmtNullable(m.compute("c", (k, v) -> null)) + "," + m.containsKey("c"));
        m.put("d", "x");
        out.line("computeExistingRetNull", CheckOut.fmtNullable(m.compute("d", (k, v) -> null)) + "," + m.containsKey("d"));

        m.put("e", null);
        m.merge("e", "new", (a, b) -> a + b);
        out.line("mergeNullExisting", m.get("e"));
        m.merge("e", "z", (a, b) -> null);
        out.line("mergeRetNull", "has=" + m.containsKey("e"));
        out.line("mergeNullVal", out.catchEx(() -> m.merge("f", null, (a, b) -> a + b)));

        m.put("g", null);
        out.line("putIfAbsentNull", CheckOut.fmtNullable(m.putIfAbsent("g", "val")) + "," + m.get("g"));
        out.line("putIfAbsentPresent", m.putIfAbsent("g", "val2") + "," + m.get("g"));
        out.count(10);

        // ConcurrentHashMap variants
        ConcurrentHashMap<String, String> cm = new ConcurrentHashMap<>();
        out.line("cmCiaNullFn", CheckOut.fmtNullable(cm.computeIfAbsent("a", k -> null)) + "," + cm.containsKey("a"));
        cm.merge("b", "x", (a, b) -> a + b);
        cm.merge("b", "y", (a, b) -> null);
        out.line("cmMergeRetNull", "has=" + cm.containsKey("b"));
        out.line("cmMergeNullVal", out.catchEx(() -> cm.merge("c", null, (a, b) -> a + b)));
        out.count(2);

        // KeySetView
        Map<String, Integer> ksm = new HashMap<>();
        ksm.put(null, 0); ksm.put("a", 1); ksm.put("b", 2);
        Set<String> ks = ksm.keySet();
        out.line("keySetHashWithNull", out.catchVal(() -> ks.hashCode() == ("a".hashCode() + "b".hashCode()), b -> b ? "true" : "false"));
        Set<String> unmodKs = Collections.unmodifiableMap(ksm).keySet();
        out.line("unmodKeySetRem", out.catchEx(() -> unmodKs.remove("a")));

        LinkedList<String> ll = new LinkedList<>();
        out.line("llEmptyRemFirst", out.catchEx(ll::removeFirst));

        // Sublist bounds & live view
        List<Integer> base = new ArrayList<>(Arrays.asList(10, 20, 30, 40, 50));
        out.line("subNeg", out.catchEx(() -> base.subList(-1, 2)));
        out.line("subOver", out.catchEx(() -> base.subList(0, 10)));
        out.line("subSwap", out.catchEx(() -> base.subList(3, 2)));
        List<Integer> sub = base.subList(1, 4);
        sub.add(99);
        out.line("subLiveAdd", fmtIter(base));
        sub.clear();
        out.line("subLiveClear", fmtIter(base));
        out.count(2);

        // ListIterator backward walk & errors
        List<String> liList = new ArrayList<>(Arrays.asList("a", "b", "c"));
        ListIterator<String> lit = liList.listIterator(liList.size());
        out.line("litPrevIdx", lit.previousIndex());
        out.line("litPrev1", lit.previous());
        lit.remove();
        out.line("litAfterRem", fmtIter(liList));
        out.line("litDoubleRem", out.catchEx(lit::remove));
        ListIterator<String> lit0 = liList.listIterator(0);
        out.line("litStartPrev", out.catchEx(lit0::previous));
        out.count(3);

        // Iterator NoSuchElementException
        Iterator<String> emptyIt = Collections.emptyIterator();
        out.line("emptyItNext", out.catchEx(emptyIt::next));

        // RemoveIf / RemoveAll / RetainAll
        List<Integer> ri = new ArrayList<>(Arrays.asList(1, 2, 3, 4, 5));
        out.line("removeIf", ri.removeIf(x -> (x & 1) == 0) + "," + fmtIter(ri));
        Set<Integer> rs = new TreeSet<>(Arrays.asList(1, 2, 3, 4, 5));
        out.line("removeIfSet", rs.removeIf(x -> x > 3) + "," + fmtIter(rs));
        List<Integer> ra = new ArrayList<>(Arrays.asList(1, 2, 2, 3, 4));
        out.line("removeAllList", ra.removeAll(Arrays.asList(2, 4)) + "," + fmtIter(ra));
        out.count(3);

        // ListUtils.Of / CopyOf / Map.Of / Set.Of
        out.line("listOf", fmtIter(List.of(1, 2, 3)));
        out.line("listCopyOf", fmtIter(List.copyOf(Arrays.asList(4, 5))));
        out.line("mapOfCount", Map.of("a", 1, "b", 2).size());
        out.line("setOfCount", Set.of("a", "b").size());
        out.line("listBsStr", Collections.binarySearch(Arrays.asList("B", "_", "a", "~"), "a"));
        out.line("listBsDbl", Collections.binarySearch(Arrays.asList(-1.0, -0.0, 0.0, 1.0, Double.NaN), Double.NaN));
        out.count(6);

        // Comparator chaining with doubles/strings
        List<Pair> cp = new ArrayList<>(Arrays.asList(new Pair(1, 3), new Pair(1, 1), new Pair(0, 2)));
        cp.sort(Comparator.comparingInt((Pair p) -> p.key).thenComparingInt(p -> p.id));
        out.line("cmpChain", fmtIter(cp));
        out.count();

        out.endSection("CollectionUtils");
    }

    private static void testEqualityAndHash(CheckOut out) {
        out.section("EqualityHash");

        List<Integer> l1 = new ArrayList<>(Arrays.asList(1, 2, 3));
        List<Integer> l2 = new ArrayList<>(Arrays.asList(1, 2, 3));
        List<Integer> l3 = new ArrayList<>(Arrays.asList(1, 3, 2));
        out.line("listEq", Objects.equals(l1, l2));
        out.line("listNeq", Objects.equals(l1, l3));
        out.line("listObjEq", Objects.equals((Object) l1, (Object) l2));
        out.line("listHashEq", Objects.hash(l1) == Objects.hash(l2));

        // Sublist, unmodifiable, synchronized, copy-on-write vs List
        List<Integer> big = new ArrayList<>(Arrays.asList(0, 1, 2, 3, 4));
        out.line("subEqList", Objects.equals((Object) big.subList(1, 4), (Object) l1));
        out.line("unmodEqList", Objects.equals((Object) Collections.unmodifiableList(l1), (Object) l2));
        out.line("syncEqList", Objects.equals((Object) Collections.synchronizedList(l1), (Object) l2));
        out.line("cowEqList", Objects.equals((Object) new CopyOnWriteArrayList<>(l1), (Object) l2));
        out.line("singleEqList", Objects.equals((Object) Collections.singletonList(1), (Object) Arrays.asList(1)));
        out.line("emptyEqList", Objects.equals((Object) Collections.emptyList(), (Object) new ArrayList<>()));

        // Nested lists
        List<List<Integer>> nl1 = Arrays.asList(Arrays.asList(1, 2), Arrays.asList(3));
        List<List<Integer>> nl2 = Arrays.asList(new ArrayList<>(Arrays.asList(1, 2)), new ArrayList<>(Arrays.asList(3)));
        out.line("nestedListEq", Objects.equals((Object) nl1, (Object) nl2));
        out.line("nestedListHashEq", Objects.hash(nl1) == Objects.hash(nl2));

        // Sets vs Lists and Set implementations
        Set<Integer> s1 = new HashSet<>(Arrays.asList(100, 1, 2));
        Set<Integer> s2 = new TreeSet<>(Arrays.asList(1, 2, 100));
        out.line("setEqTreeSet", Objects.equals((Object) s1, (Object) s2));
        out.line("setHashEqTreeSet", Objects.hash(s1) == Objects.hash(s2));
        out.line("setNeqList", Objects.equals((Object) s1, (Object) l1));
        out.line("unmodSetEq", Objects.equals((Object) Collections.unmodifiableSet(s1), (Object) s2));
        out.line("syncSetEq", Objects.equals((Object) Collections.synchronizedSet(s1), (Object) s2));
        out.line("emptySetEq", Objects.equals((Object) Collections.emptySet(), (Object) new HashSet<>()));
        out.line("singleSetEq", Objects.equals((Object) Collections.singleton(1), (Object) new HashSet<>(Arrays.asList(1))));

        // Exact integer Set.hashCode formula via KeySetView
        Map<Integer, String> intMap = new HashMap<>();
        intMap.put(10, "a"); intMap.put(20, "b"); intMap.put(-5, "c");
        out.line("intKeySetHash", intMap.keySet().hashCode());

        // Maps across implementations & nested values
        Map<String, List<Integer>> m1 = new HashMap<>();
        m1.put("a", new ArrayList<>(Arrays.asList(1, 2)));
        Map<String, List<Integer>> m2 = new LinkedHashMap<>();
        m2.put("a", new ArrayList<>(Arrays.asList(1, 2)));
        Map<String, List<Integer>> m3 = new TreeMap<>();
        m3.put("a", new ArrayList<>(Arrays.asList(1, 2)));
        out.line("mapNestedEq", Objects.equals((Object) m1, (Object) m2));
        out.line("mapNestedTreeEq", Objects.equals((Object) m1, (Object) m3));
        out.line("mapNestedHashEq", Objects.hash(m1) == Objects.hash(m3));
        out.line("unmodMapEq", Objects.equals((Object) Collections.unmodifiableMap(m1), (Object) m2));
        out.line("syncMapEq", Objects.equals((Object) Collections.synchronizedMap(m1), (Object) m2));
        out.line("emptyMapEq", Objects.equals((Object) Collections.emptyMap(), (Object) new HashMap<>()));
        out.line("singleMapEq", Objects.equals((Object) Collections.singletonMap("a", 1), (Object) Map.of("a", 1)));

        // Direct Equals on stand-in types
        TreeSet<Integer> ts1 = new TreeSet<>(Arrays.asList(1, 2, 100));
        out.line("treeSetDirectEqHashSet", ts1.equals(s1));
        TreeMap<String, Integer> tm1 = new TreeMap<>();
        tm1.put("a", 1);
        Map<String, Integer> hm1 = new HashMap<>();
        hm1.put("a", 1);
        out.line("treeMapDirectEqHashMap", tm1.equals(hm1));
        LinkedHashMap<String, Integer> lhm1 = new LinkedHashMap<>();
        lhm1.put("a", 1);
        out.line("linkedDictDirectEqMap", lhm1.equals(hm1));
        EnumSet<SampleEnum> es1 = EnumSet.of(SampleEnum.ALPHA);
        Set<SampleEnum> hsEnum = new HashSet<>(Arrays.asList(SampleEnum.ALPHA));
        out.line("enumSetDirectEqHashSet", es1.equals(hsEnum));
        EnumMap<SampleEnum, Integer> em1 = new EnumMap<>(SampleEnum.class);
        em1.put(SampleEnum.ALPHA, 1);
        Map<SampleEnum, Integer> hmEnum = new HashMap<>();
        hmEnum.put(SampleEnum.ALPHA, 1);
        out.line("enumMapDirectEqMap", em1.equals(hmEnum));

        // Direct Equals on CopyOnWriteArrayList / CopyOnWriteArraySet
        out.line("cowListDirectEqList", new CopyOnWriteArrayList<>(l1).equals(l1));
        out.line("cowSetDirectEqSet", new CopyOnWriteArraySet<>(s1).equals(s1));

        // Direct Equals on FrozenView / Synchronized / Empty
        out.line("unmodListDirectEqList", Collections.unmodifiableList(l1).equals(l2));
        out.line("syncListDirectEqList", Collections.synchronizedList(l1).equals(l2));
        out.line("unmodSetDirectEqSet", Collections.unmodifiableSet(s1).equals(s2));
        out.line("syncSetDirectEqSet", Collections.synchronizedSet(s1).equals(s2));
        out.line("unmodMapDirectEqMap", Collections.unmodifiableMap(hm1).equals(tm1));
        out.line("syncMapDirectEqMap", Collections.synchronizedMap(hm1).equals(tm1));
        out.line("emptyMapDirectEqMap", Collections.emptyMap().equals(new HashMap<>()));
        out.line("emptyListDirectEqList", Collections.emptyList().equals(new ArrayList<>()));
        out.line("emptySetDirectEqSet", Collections.emptySet().equals(new HashSet<>()));
        out.line("singleSetDirectEqSet", Collections.singleton(1).equals(new HashSet<>(Arrays.asList(1))));
        out.line("singleMapDirectEqMap", Collections.singletonMap("a", 1).equals(Map.of("a", 1)));
        Object ik = new Object();
        Object iv1 = new String(new char[]{'z'});
        Object iv2 = new String(new char[]{'z'});
        IdentityHashMap<Object, Object> im1 = new IdentityHashMap<>();
        IdentityHashMap<Object, Object> im2 = new IdentityHashMap<>();
        im1.put(ik, iv1);
        im2.put(ik, iv2);
        out.line("idMapObjNeqDiffValRef", Objects.equals((Object) im1, (Object) im2));
        im2.put(ik, iv1);
        out.line("idMapObjEqSameValRef", Objects.equals((Object) im1, (Object) im2));

        BitSet bsStr = new BitSet();
        out.line("bs.strEmpty", bsStr.toString());
        bsStr.set(1);
        bsStr.set(5);
        bsStr.set(65);
        out.line("bs.str", bsStr.toString());
        TreeMap<String, Integer> tmStr = new TreeMap<>();
        tmStr.put("b", 2);
        tmStr.put("a", 1);
        out.line("tm.str", tmStr.toString());
        TreeSet<Integer> tsStr = new TreeSet<>(Arrays.asList(3, 1, 2));
        out.line("ts.str", tsStr.toString());
        out.line("sl.str", Collections.singletonList("x").toString());
        out.line("ss.str", Collections.singleton("y").toString());
        out.line("sm.str", Collections.singletonMap("k", 7).toString());
        out.line("em.str", Collections.emptyMap().toString());
        out.line("el.str", Collections.emptyList().toString());
        out.line("es.str", Collections.emptySet().toString());
        CopyOnWriteArrayList<Integer> cowLStr = new CopyOnWriteArrayList<>(Arrays.asList(4, 5));
        out.line("cowL.str", cowLStr.toString());
        CopyOnWriteArraySet<Integer> cowSStr = new CopyOnWriteArraySet<>();
        cowSStr.add(8);
        out.line("cowS.str", cowSStr.toString());

        out.count(56);
        out.endSection("EqualityHash");
    }
}
