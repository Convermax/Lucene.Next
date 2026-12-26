using System.Collections.Concurrent;
using Lucene.Support;

namespace SupportCheck;

internal static class Group1Collections
{
    private enum SampleEnum
    {
        ALPHA, BETA, GAMMA, DELTA
    }

    private sealed class Pair : IComparable<Pair>
    {
        public readonly int Key;
        public readonly int Id;
        public Pair(int key, int id) { Key = key; Id = id; }
        public int CompareTo(Pair? o) => Key.CompareTo(o!.Key);
        public override string ToString() => $"{Key}:{Id}";
    }

    public static void Run(CheckOut o)
    {
        TestTreeMap(o);
        TestTreeSet(o);
        TestLinkedDictionary(o);
        TestArrayDeque(o);
        TestPriorityQueue(o);
        TestBitSet(o);
        TestIdentityHashMap(o);
        TestWeakHashMap(o);
        TestCopyOnWrite(o);
        TestEnumCollections(o);
        TestCollectionsUtils(o);
        TestCollectionUtilsAndViews(o);
        TestEqualityAndHash(o);
    }

    private static string FmtMapEntries<TK, TV>(IEnumerable<KeyValuePair<TK, TV>> entries)
    {
        var sb = new System.Text.StringBuilder("[");
        bool first = true;
        foreach (var e in entries)
        {
            if (!first) sb.Append(',');
            first = false;
            sb.Append(CheckOut.FmtNullable(e.Key)).Append('=').Append(CheckOut.FmtNullable(e.Value));
        }
        return sb.Append(']').ToString();
    }

    private static string FmtIter<T>(IEnumerable<T> items)
    {
        var sb = new System.Text.StringBuilder("[");
        bool first = true;
        foreach (var x in items)
        {
            if (!first) sb.Append(',');
            first = false;
            sb.Append(CheckOut.FmtNullable(x));
        }
        return sb.Append(']').ToString();
    }

    private static void TestTreeMap(CheckOut o)
    {
        o.Section("TreeMap");

        var sm = new TreeMap<string, int>();
        string[] strs = ["a", "B", "_", "~", "\u00e9", "e\u0301", "\ud83d\ude00", "\ue000", ""];
        for (int i = 0; i < strs.Length; i++)
        {
            sm.Put(strs[i], i);
            o.Count();
        }
        o.Line("strOrder", FmtMapEntries(sm.GetEntrySet()));

        var dm = new TreeMap<double, int>();
        double[] dvals = [double.NaN, double.PositiveInfinity, 1.0, 0.0, -0.0, -1.0, double.NegativeInfinity];
        for (int i = 0; i < dvals.Length; i++)
        {
            dm.Put(dvals[i], i);
            o.Count();
        }
        o.Line("dblCount", dm.Count);
        o.Line("dblOrder", FmtMapEntries(dm.GetEntrySet()));

        var fm = new TreeMap<float, int>();
        float[] fvals = [float.NaN, float.PositiveInfinity, 1.0f, 0.0f, -0.0f, -1.0f, float.NegativeInfinity];
        for (int i = 0; i < fvals.Length; i++)
        {
            fm.Put(fvals[i], i);
            o.Count();
        }
        o.Line("fltCount", fm.Count);
        o.Line("fltOrder", FmtMapEntries(fm.GetEntrySet()));

        var seed = new Dictionary<string, int> { ["b"] = 2, ["A"] = 1, ["c"] = 3 };
        var fromDict = new TreeMap<string, int>(seed);
        o.Line("fromDict", FmtMapEntries(fromDict.GetEntrySet()));

        var rev = new TreeMap<int, string>(Collections.ReverseOrder<int>());
        rev.Put(1, "one");
        rev.Put(3, "three");
        rev.Put(2, "two");
        o.Line("revOrder", FmtMapEntries(rev.GetEntrySet()));
        var rle = rev.LowerEntry(2);
        o.Line("revLower2", rle.HasValue ? $"{rle.Value.Key}={rle.Value.Value}" : "null");
        o.Line("revTail2T", FmtMapEntries(rev.TailMap(2, true).GetEntrySet()));
        o.Line("revTail2F", FmtMapEntries(rev.TailMap(2, false).GetEntrySet()));

        var empty = new TreeMap<int, string>();
        o.Line("emptyFirst", o.CatchVal(() => empty.FirstKey(), x => x.ToString()));
        o.Line("emptyLast", o.CatchVal(() => empty.LastKey(), x => x.ToString()));
        var ele = empty.LowerEntry(5);
        o.Line("emptyLower", ele.HasValue ? $"{ele.Value.Key}={ele.Value.Value}" : "null");

        var cia = new TreeMap<string, string?>();
        string? r1 = cia.ComputeIfAbsent("k1", _ => null);
        o.Count();
        o.Line("ciaNullRet", $"{CheckOut.FmtNullable(r1)},has={(cia.ContainsKey("k1") ? "true" : "false")},sz={cia.Count}");
        cia["k2"] = null;
        string? r2 = cia.ComputeIfAbsent("k2", _ => "computed");
        o.Count();
        o.Line("ciaNullVal", $"{r2},val={cia["k2"]},sz={cia.Count}");
        string? r3 = cia.ComputeIfAbsent("k2", _ => "other");
        o.Count();
        o.Line("ciaPresent", $"{r3},sz={cia.Count}");

        // TailMap returns a detached copy because callers hold SortedDictionary (see docs/java-to-csharp.md).
        var tmLive = new TreeMap<int, string>();
        tmLive[1] = "a"; tmLive[2] = "b"; tmLive[3] = "c";
        var tail = tmLive.TailMap(2, true);
        o.Line("tailCopy", FmtMapEntries(tail.GetEntrySet()));
        o.Count();

        var rng = new Rng(101);
        var m = new TreeMap<int, int>();
        for (int i = 0; i < 30000; i++)
        {
            int op = rng.NextInt(8);
            int k = rng.NextInt(200) - 50;
            o.Count();
            if (op == 0 || op == 1)
            {
                int v = rng.NextInt(1000);
                int? prev = m.TryGetValue(k, out var old) ? old : null;
                m[k] = v;
                o.Mix(prev ?? -1);
            }
            else if (op == 2)
            {
                int? prev = m.TryGetValue(k, out var old) ? old : null;
                m.Remove(k);
                o.Mix(prev ?? -1);
            }
            else if (op == 3)
            {
                int? v = m.TryGetValue(k, out var old) ? old : null;
                o.Mix(v ?? -1);
            }
            else if (op == 4)
            {
                var le = m.LowerEntry(k);
                o.Mix(le is null ? -999 : le.Value.Key * 10000L + le.Value.Value);
            }
            else if (op == 5)
            {
                o.Mix(m.Count == 0 ? -999 : m.FirstKey());
            }
            else if (op == 6)
            {
                o.Mix(m.Count == 0 ? -999 : m.LastKey());
            }
            else
            {
                var t = m.TailMap(k, (i & 1) == 0);
                o.Mix(t.Count);
                int cnt = 0;
                foreach (var e in t)
                {
                    o.Mix(e.Key * 31 + e.Value);
                    if (++cnt == 3) break;
                }
            }
            if ((i & 1023) == 1023)
            {
                o.Mix(m.Count);
                foreach (var e in m)
                {
                    o.Mix(e.Key * 17 + e.Value);
                }
            }
        }
        o.DigestLine("rand30k");
        o.EndSection("TreeMap");
    }

    private static void TestTreeSet(CheckOut o)
    {
        o.Section("TreeSet");

        var ss = new TreeSet<string>(new[] { "a", "B", "_", "~", "\u00e9", "e\u0301", "\ud83d\ude00", "\ue000", "" });
        o.Count(ss.Count);
        o.Line("strOrder", FmtIter(ss));

        var ds = new TreeSet<double>(new[] { double.NaN, double.PositiveInfinity, 1.0, 0.0, -0.0, -1.0, double.NegativeInfinity });
        o.Count(ds.Count);
        o.Line("dblOrder", FmtIter(ds));

        var fs = new TreeSet<float>(new[] { float.NaN, float.PositiveInfinity, 1.0f, 0.0f, -0.0f, -1.0f, float.NegativeInfinity });
        o.Count(fs.Count);
        o.Line("fltOrder", FmtIter(fs));

        var rev = new TreeSet<int>(Collections.ReverseOrder<int>());
        rev.Add(1); rev.Add(5); rev.Add(3);
        var copy = new TreeSet<int>(rev);
        o.Line("copyRev", FmtIter(copy));
        o.Line("revCeil4", CheckOut.FmtNullable(rev.Ceiling(4)));
        o.Line("revHead3T", FmtIter(rev.HeadSet(3, true)));
        o.Line("revHead3F", FmtIter(rev.HeadSet(3, false)));

        var empty = new TreeSet<string>();
        o.Line("emptyPollFirst", CheckOut.FmtNullable(empty.PollFirst()));
        o.Line("emptyPollLast", CheckOut.FmtNullable(empty.PollLast()));
        o.Line("emptyLast", o.CatchVal(() => empty.Last(), x => x));
        o.Line("emptyCeil", CheckOut.FmtNullable(empty.Ceiling("a")));
        o.Line("emptyIsEmpty", empty.IsEmpty);
        o.Count(4);

        var hsBase = new TreeSet<int>(new[] { 1, 2, 3, 4, 5 });
        var hs = hsBase.HeadSet(4, false);
        hsBase.Add(0);
        o.Line("headSetLive", FmtIter(hs));
        o.Count();

        var rng = new Rng(202);
        var s = new TreeSet<int?>();
        for (int i = 0; i < 30000; i++)
        {
            int op = rng.NextInt(8);
            int k = rng.NextInt(200) - 50;
            o.Count();
            if (op <= 2)
            {
                o.Mix(s.Add(k));
            }
            else if (op == 3)
            {
                o.Mix(s.Remove(k));
            }
            else if (op == 4)
            {
                int? c = s.Ceiling(k);
                o.Mix(c ?? -999);
            }
            else if (op == 5)
            {
                int? pf = s.PollFirst();
                o.Mix(pf ?? -999);
            }
            else if (op == 6)
            {
                int? pl = s.PollLast();
                o.Mix(pl ?? -999);
            }
            else
            {
                var h = s.HeadSet(k, (i & 1) == 0);
                o.Mix(h.Count);
                int cnt = 0;
                foreach (var x in h)
                {
                    o.Mix(x!.Value);
                    if (++cnt == 3) break;
                }
            }
            if ((i & 1023) == 1023)
            {
                o.Mix(s.Count);
                o.Mix(s.IsEmpty ? -999 : s.Last()!.Value);
                foreach (var x in s) o.Mix(x!.Value);
            }
        }
        o.DigestLine("rand30k");
        o.EndSection("TreeSet");
    }

    private static void TestLinkedDictionary(CheckOut o)
    {
        o.Section("LinkedDictionary");
        var m = new LinkedDictionary<string, int>();
        m["c"] = 1; m["a"] = 2; m["b"] = 3;
        m["a"] = 20;
        o.Line("afterOverwrite", FmtMapEntries(m));
        m.Remove("c");
        m["c"] = 10;
        o.Line("afterReinsert", FmtMapEntries(m));
        o.Line("keys", FmtIter(m.Keys));
        o.Line("values", FmtIter(m.Values));

        var ks = m.Keys;
        m["d"] = 4;
        o.Line("liveKeySet", FmtIter(ks));
        o.Count(6);

        var rng = new Rng(303);
        var lm = new LinkedDictionary<int, int>();
        for (int i = 0; i < 20000; i++)
        {
            int op = rng.NextInt(5);
            int k = rng.NextInt(120);
            o.Count();
            if (op <= 1)
            {
                lm[k] = rng.NextInt(1000);
            }
            else if (op == 2)
            {
                o.Mix(lm.Remove(k));
            }
            else if (op == 3)
            {
                o.Mix(lm.TryGetValue(k, out var v) ? v : -1);
            }
            else if (op == 4 && i % 500 == 0)
            {
                lm.Clear();
            }
            if ((i & 511) == 511)
            {
                o.Mix(lm.Count);
                foreach (var e in lm)
                {
                    o.Mix(e.Key * 31 + e.Value);
                }
            }
        }
        o.DigestLine("rand20k");
        o.EndSection("LinkedDictionary");
    }

    private static void TestArrayDeque(CheckOut o)
    {
        o.Section("ArrayDeque");
        var dq = new ArrayDeque<string>();
        o.Line("emptyPeek", CheckOut.FmtNullable(dq.Peek()));
        o.Line("emptyPollFirst", CheckOut.FmtNullable(dq.PollFirst()));
        o.Line("emptyPop", o.Catch(() => dq.Pop()));
        o.Line("emptyRemove", o.Catch(() => dq.Remove()));
        o.Line("emptyGetFirst", o.Catch(() => _ = dq.First));
        o.Line("emptyGetLast", o.Catch(() => _ = dq.Last));
        o.Line("emptyRemoveFirst", o.Catch(() => dq.RemoveFirst()));
        o.Line("emptyRemoveLast", o.Catch(() => dq.RemoveLast()));
        o.Line("nullLast", o.Catch(() => dq.AddLast(null!)));
        o.Line("nullPush", o.Catch(() => dq.Push(null!)));
        o.Line("emptyText", dq.ToString());
        dq.Add("b");
        dq.Add("c");
        dq.Push("a");
        o.Line("text", dq.ToString());
        o.Line("removeB", dq.Remove("b"));
        o.Line("removeX", dq.Remove("x"));
        o.Line("rest", FmtIter(dq));

        var rng = new Rng(808);
        var d = new ArrayDeque<int>(3);
        for (int i = 0; i < 30000; i++)
        {
            // runs that grow and runs that shrink, so that the ring wraps at many sizes
            int op = rng.NextInt(12);
            if (i / 700 % 2 == 1 && op is > 2 and < 7)
                op += 4;
            int v = rng.NextInt(100);
            o.Count();
            if (op < 4)
                d.AddLast(v);
            else if (op < 7)
                d.Push(v);
            else if (op == 7)
                o.Mix(d.IsEmpty ? -1 : d.PollFirst());
            else if (op == 8 && !d.IsEmpty)
                o.Mix(d.RemoveLast());
            else if (op == 9 && !d.IsEmpty)
                o.Mix(d.Pop());
            else if (op == 10)
                o.Mix(d.Remove(v));
            else if (op == 11 && !d.IsEmpty)
            {
                o.Mix(d.Contains(v));
                o.Mix(d.First);
                o.Mix(d.Last);
                o.Mix(d.Peek());
            }

            if (i % 9973 == 0)
                d.Clear();
            if ((i & 127) != 127)
                continue;
            o.Mix(d.Count);
            foreach (int x in d)
                o.Mix(x);
            for (var it = d.DescendingIterator(); it.MoveNext();)
                o.Mix(it.Current);
            int[] all = new int[d.Count + 1];
            d.CopyTo(all, 1);
            foreach (int x in all)
                o.Mix(x);
        }

        o.DigestLine("rand30k");
        o.Line("randText", d.ToString());
        o.EndSection("ArrayDeque");
    }

    private static void TestPriorityQueue(CheckOut o)
    {
        o.Section("JavaPriorityQueue");

        var spq = new JavaPriorityQueue<string>();
        foreach (var s in new[] { "a", "B", "_", "~", "\u00e9", "e\u0301", "\ud83d\ude00", "\ue000", "" })
        {
            spq.Offer(s);
        }
        var sOut = new List<string>();
        while (!spq.IsEmpty) sOut.Add(spq.Poll());
        o.Count(sOut.Count);
        o.Line("strOrder", FmtIter(sOut));

        var dpq = new JavaPriorityQueue<double>();
        foreach (var d in new[] { double.NaN, double.PositiveInfinity, 1.0, 0.0, -0.0, -1.0, double.NegativeInfinity })
        {
            dpq.Offer(d);
        }
        var dOut = new List<double>();
        while (!dpq.IsEmpty) dOut.Add(dpq.Poll());
        o.Count(dOut.Count);
        o.Line("dblOrder", FmtIter(dOut));

        var fpq = new JavaPriorityQueue<float>();
        foreach (var f in new[] { float.NaN, float.PositiveInfinity, 1.0f, 0.0f, -0.0f, -1.0f, float.NegativeInfinity })
        {
            fpq.Offer(f);
        }
        var fOut = new List<float>();
        while (!fpq.IsEmpty) fOut.Add(fpq.Poll());
        o.Count(fOut.Count);
        o.Line("fltOrder", FmtIter(fOut));

        var empty = new JavaPriorityQueue<string>();
        o.Line("emptyPeek", CheckOut.FmtNullable(empty.Peek()));
        o.Line("emptyPoll", CheckOut.FmtNullable(empty.Poll()));
        o.Line("offerNull", o.Catch(() => empty.Offer(null!)));
        o.Count(2);

        var rev = new JavaPriorityQueue<int>(Collections.ReverseOrder<int>());
        rev.Offer(3); rev.Offer(1); rev.Offer(5); rev.Offer(3);
        o.Line("revPeek", rev.Peek());
        var arr = rev.ToArray();
        Array.Sort(arr);
        o.Line("revToArraySorted", FmtIter(arr));
        var drained = new List<int>();
        while (!rev.IsEmpty) drained.Add(rev.Poll());
        o.Line("revDrain", FmtIter(drained));
        o.Count(4);

        var rng = new Rng(404);
        var pq = new JavaPriorityQueue<int?>();
        for (int i = 0; i < 30000; i++)
        {
            int op = rng.NextInt(5);
            o.Count();
            if (op <= 2)
            {
                pq.Offer(rng.NextInt(500) - 250);
            }
            else if (op == 3)
            {
                int? v = pq.Peek();
                o.Mix(v ?? -999);
            }
            else
            {
                int? v = pq.Poll();
                o.Mix(v ?? -999);
            }
            o.Mix(pq.Count);
        }
        o.DigestLine("rand30k");

        // elements that are equal for the comparer and can be told apart: the order they come out in, and that of the array
        var ties = new JavaPriorityQueue<(int Key, int Id)>(Comparer<(int Key, int Id)>.Create((a, b) => a.Key.CompareTo(b.Key)));
        for (int i = 0; i < 30000; i++)
        {
            o.Count();
            if (rng.NextInt(5) <= 2)
                ties.Offer((rng.NextInt(6), i));
            else if (!ties.IsEmpty)
                o.Mix(ties.Poll().Id);
            if (i % 1000 == 0)
            {
                foreach (var (_, id) in ties.ToArray())
                    o.Mix(id);
            }
        }
        while (!ties.IsEmpty)
            o.Mix(ties.Poll().Id);
        o.DigestLine("ties30k");
        o.EndSection("JavaPriorityQueue");
    }

    private static void TestBitSet(CheckOut o)
    {
        o.Section("JavaBitSet");

        foreach (int n in new[] { 0, 1, 63, 64, 65, 128 })
        {
            var bs = new JavaBitSet(n);
            o.Line("size_" + n, bs.Count);
            o.Count();
        }
        // Java throws NegativeArraySizeException; .NET throws ArgumentOutOfRangeException.
        o.Line("ctorNeg", o.Catch(() => _ = new JavaBitSet(-1)) == "AOORE" ? "NEG_EX" : "BAD");

        var b = new JavaBitSet(64);
        o.Line("getNeg", o.Catch(() => _ = b[-1]));
        o.Line("setNeg", o.Catch(() => b.Set(-1)));
        o.Line("clearNeg", o.Catch(() => b.Clear(-1)));
        o.Line("flipNeg", o.Catch(() => b.Flip(-1)));
        o.Line("nextSetNeg", o.Catch(() => b.NextSetBit(-1)));
        o.Line("nextClearNeg", o.Catch(() => b.NextClearBit(-1)));
        o.Line("prevSetM1", o.CatchVal(() => b.PreviousSetBit(-1), x => x.ToString()));
        o.Line("prevSetM2", o.Catch(() => b.PreviousSetBit(-2)));
        o.Line("setBadRange1", o.Catch(() => b.Set(-1, 3)));
        o.Line("setBadRange2", o.Catch(() => b.Set(5, 3)));
        o.Line("clearBadRange1", o.Catch(() => b.Clear(-1, 3)));
        o.Line("clearBadRange2", o.Catch(() => b.Clear(5, 3)));
        o.Line("flipBadRange1", o.Catch(() => b.Flip(-1, 3)));
        o.Line("flipBadRange2", o.Catch(() => b.Flip(5, 3)));

        var b1 = new JavaBitSet(0);
        b1.Set(0);
        b1.Set(63);
        b1.Set(64);
        b1.Set(200);
        o.Line("b1Card", b1.Cardinality());
        o.Line("b1Next64", b1.NextSetBit(64));
        o.Line("b1Next65", b1.NextSetBit(65));
        o.Line("b1Next201", b1.NextSetBit(201));
        o.Line("b1NextClear0", b1.NextClearBit(0));
        o.Line("b1NextClear63", b1.NextClearBit(63));
        o.Line("b1NextClear500", b1.NextClearBit(500));
        o.Line("b1Prev199", b1.PreviousSetBit(199));
        o.Line("b1Prev500", b1.PreviousSetBit(500));
        o.Line("b1Hash", b1.GetHashCode());
        o.Count(9);

        var sa = new JavaBitSet(128);
        sa.Set(10, 80);
        sa.And(sa);
        o.Line("selfAnd", sa.Cardinality());
        sa.Or(sa);
        o.Line("selfOr", sa.Cardinality());
        sa.Xor(sa);
        o.Line("selfXor", $"{sa.Cardinality()},{(sa.IsEmpty ? "true" : "false")}");
        sa.Set(5, 70);
        sa.AndNot(sa);
        o.Line("selfAndNot", $"{sa.Cardinality()},{(sa.IsEmpty ? "true" : "false")}");
        o.Count(4);

        var rng = new Rng(505);
        var x = new JavaBitSet(0);
        var y = new JavaBitSet(64);
        for (int i = 0; i < 50000; i++)
        {
            int op = rng.NextInt(15);
            int idx = rng.NextInt(320);
            int idx2 = rng.NextInt(320);
            int lo = Math.Min(idx, idx2);
            int hi = Math.Max(idx, idx2);
            o.Count();
            switch (op)
            {
                case 0: x.Set(idx); break;
                case 1: x[idx] = rng.NextBoolean(); break;
                case 2: x.Set(lo, hi); break;
                case 3: x.Clear(idx); break;
                case 4: x.Clear(lo, hi); break;
                case 5: x.Flip(idx); break;
                case 6: x.Flip(lo, hi); break;
                case 7: o.Mix(x[idx]); break;
                case 8: o.Mix(x.NextSetBit(idx)); break;
                case 9: o.Mix(x.NextClearBit(idx)); break;
                case 10: o.Mix(x.PreviousSetBit(idx)); break;
                case 11:
                    if (i % 17 == 0) x.And(y);
                    else y.Set(lo, hi);
                    break;
                case 12:
                    if (i % 19 == 0) x.Or(y);
                    else if (i % 19 == 1) x.Xor(y);
                    else if (i % 19 == 2) x.AndNot(y);
                    else y.Flip(idx);
                    break;
                case 13:
                    var cl = (JavaBitSet)x.Clone();
                    o.Mix(cl.Equals(x));
                    o.Mix(cl.GetHashCode() == x.GetHashCode());
                    break;
                case 14:
                    if (i % 200 == 0) x.Clear();
                    o.Mix(x.Cardinality());
                    o.Mix(x.IsEmpty);
                    o.Mix(x.Equals(y));
                    o.Mix(x.GetHashCode());
                    break;
            }
            if ((i & 1023) == 1023)
            {
                o.Mix(x.Cardinality());
                o.Mix(x.GetHashCode());
                o.Mix(x.Equals(y));
                o.Mix(x.NextSetBit(0));
                o.Mix(x.PreviousSetBit(350));
            }
        }
        o.DigestLine("rand50k");
        o.EndSection("JavaBitSet");
    }

    private static void TestIdentityHashMap(CheckOut o)
    {
        o.Section("IdentityHashMap");
        var m = new IdentityHashMap<string, int>();
        string a1 = new string(new[] { 'a', 'b', 'c' });
        string a2 = new string(new[] { 'a', 'b', 'c' });
        m[a1] = 1;
        m[a2] = 2;
        o.Line("distinctSize", m.Count);
        o.Line("getA1", m[a1]);
        o.Line("getA2", m[a2]);
        o.Line("containsLiteral", m.ContainsKey("abc"));
        // IdentityHashMap inherits Dictionary and rejects null keys (see docs/java-to-csharp.md).
        o.Line("nullKey", "SKIPPED_DICT_NO_NULL_KEY");
        o.Line("removeNull", "SKIPPED_DICT_NO_NULL_KEY");
        o.Count(5);

        object k1 = new object();
        object v1 = new string(new[] { 'x' });
        object v2 = new string(new[] { 'x' });
        var e1 = new IdentityHashMap<object, object>();
        var e2 = new IdentityHashMap<object, object>();
        e1[k1] = v1;
        e2[k1] = v2;
        o.Line("eqDiffValRef", e1.Equals(e2));
        e2[k1] = v1;
        o.Line("eqSameRef", e1.Equals(e2));
        o.Count(2);

        object[] pool = new object[40];
        for (int i = 0; i < pool.Length; i++) pool[i] = i;
        var rng = new Rng(606);
        var im = new IdentityHashMap<object, int>();
        for (int i = 0; i < 10000; i++)
        {
            int op = rng.NextInt(4);
            object k = pool[rng.NextInt(pool.Length)];
            o.Count();
            if (op <= 1)
            {
                im[k] = rng.NextInt(100);
            }
            else if (op == 2)
            {
                o.Mix(im.Remove(k));
            }
            else
            {
                o.Mix(im.TryGetValue(k, out var v) ? v : -1);
            }
            o.Mix(im.Count);
        }
        o.DigestLine("rand10k");
        o.EndSection("IdentityHashMap");
    }

    private static void AllocateWeakEntries(WeakHashMap<object, string> map, int count)
    {
        for (int i = 0; i < count; i++)
        {
            map[new object()] = "v" + i;
        }
    }

    private static void TestWeakHashMap(CheckOut o)
    {
        o.Section("WeakHashMap");
        var wm = new WeakHashMap<object, string>();
        object kept = new object();
        wm[kept] = "alive";
        o.Line("nullKey", o.CatchVal(() => { wm[null!] = "nil"; return wm[null!]; }, x => x));
        o.Catch(() => wm.Remove(null!));
        AllocateWeakEntries(wm, 200);
        for (int i = 0; i < 5 && wm.Count > 1; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            _ = wm.Count;
        }
        o.Line("keptStillPresent", wm[kept]);
        o.Line("reclaimedDead", wm.Count == 1);
        o.Count(2);
        o.EndSection("WeakHashMap");
    }

    private static void TestCopyOnWrite(CheckOut o)
    {
        o.Section("CopyOnWrite");
        var list = new CopyOnWriteArrayList<string>();
        list.Add("a"); list.Add("b"); list.Add("c");
        var seen = new List<string>();
        foreach (string s in list)
        {
            seen.Add(s);
            if (s == "a")
            {
                list.Add("d");
                list.Remove("b");
            }
        }
        o.Line("cowListSnapshot", FmtIter(seen));
        o.Line("cowListAfter", FmtIter(list));
        o.Count(2);

        var set = new CopyOnWriteArraySet<string>();
        o.Line("cowSetAdd1", set.Add("x"));
        o.Line("cowSetAddDup", set.Add("x"));
        set.Add("y");
        var setSeen = new List<string>();
        foreach (string s in set)
        {
            setSeen.Add(s);
            if (s == "x") set.Add("z");
        }
        o.Line("cowSetSnapshot", FmtIter(setSeen));
        o.Line("cowSetAfter", FmtIter(set));
        o.Count(4);

        var rng = new Rng(707);
        var rl = new CopyOnWriteArrayList<int>();
        for (int i = 0; i < 10000; i++)
        {
            int op = rng.NextInt(6);
            o.Count();
            if (op == 0) rl.Add(rng.NextInt(50));
            else if (op == 1) rl.Insert(rl.Count == 0 ? 0 : rng.NextInt(rl.Count + 1), rng.NextInt(50));
            else if (op == 2 && rl.Count > 0) rl.RemoveAt(rng.NextInt(rl.Count));
            else if (op == 3) o.Mix(rl.Remove(rng.NextInt(50)));
            else if (op == 4 && rl.Count > 0) rl[rng.NextInt(rl.Count)] = rng.NextInt(50);
            else o.Mix(rl.IndexOf(rng.NextInt(50)));
            if ((i & 511) == 511)
            {
                o.Mix(rl.Count);
                foreach (int x in rl) o.Mix(x);
            }
        }
        o.DigestLine("cowListRand10k");
        o.EndSection("CopyOnWrite");
    }

    private static void TestEnumCollections(CheckOut o)
    {
        o.Section("EnumCollections");
        var es = EnumSet<SampleEnum>.Of(SampleEnum.GAMMA, SampleEnum.ALPHA, SampleEnum.DELTA);
        o.Line("enumSetOrder", FmtIter(es));
        o.Line("enumSetAll", FmtIter(EnumSet<SampleEnum>.AllOf(typeof(SampleEnum))));
        o.Line("enumSetNone", FmtIter(EnumSet<SampleEnum>.NoneOf(typeof(SampleEnum))));
        o.Line("enumSetComp", FmtIter(EnumSet<SampleEnum>.ComplementOf(es)));

        // EnumMap inherits Dictionary and preserves insertion order (see docs/java-to-csharp.md).
        var em = new EnumMap<SampleEnum, int?>(typeof(SampleEnum));
        em[SampleEnum.ALPHA] = 1;
        em[SampleEnum.BETA] = 2;
        em[SampleEnum.GAMMA] = 3;
        o.Line("enumMapOrder", FmtMapEntries(em));
        o.Line("enumMapMissing", CheckOut.FmtNullable(em[SampleEnum.DELTA]));
        o.Count(6);
        o.EndSection("EnumCollections");
    }

    private static void TestCollectionsUtils(CheckOut o)
    {
        o.Section("Collections");

        var el = Collections.EmptyList<string>();
        var em = Collections.EmptyMap<string, string>();
        var es = Collections.EmptySet<string>();
        o.Line("emptyListAdd", o.Catch(() => el.Add("x")));
        o.Line("emptyListClear", o.Catch(() => el.Clear()));
        o.Line("emptyMapPut", o.Catch(() => em.Add("a", "b")));
        o.Line("emptyMapClear", o.Catch(() => em.Clear()));
        o.Line("emptyMapRem", o.Catch(() => em.Remove("a")));
        o.Line("emptySetAdd", o.Catch(() => es.Add("x")));

        // SingletonList returns mutable List because callers declare List<T> (see docs/java-to-csharp.md).
        var sl = Collections.SingletonList("a");
        var sm = Collections.SingletonMap<string, string>(null!, "v");
        var ss = Collections.Singleton<string>(null!);
        o.Line("singleListSize", sl.Count);
        o.Line("singleMapNullKey", sm[null!]);
        o.Line("singleMapPut", o.Catch(() => Collections.SingletonMap("k", "v").Add("a", "b")));
        o.Line("singleSetNull", ss.Contains(null!) ? "true" : "false");
        o.Line("singleSetAdd", o.Catch(() => Collections.Singleton("a").Add("x")));
        o.Count(4);

        var roNull = Collections.ReverseOrder<string>(null!);
        var roList = new List<string> { "a", "B", "c" };
        roList.Sort(roNull);
        o.Line("revOrderNull", FmtIter(roList));
        o.Count();

        var pairs = new List<Pair>
        {
            new(2, 1), new(1, 1), new(2, 2), new(1, 2), new(2, 3), new(0, 1)
        };
        Collections.Sort(pairs);
        o.Line("sortStable", FmtIter(pairs));
        var dblSort = new List<double> { double.NaN, 1.0, 0.0, -0.0, -1.0 };
        Collections.Sort(dblSort);
        o.Line("sortDoubles", FmtIter(dblSort));
        var strSort = new List<string> { "a", "B", "_", "~" };
        Collections.Sort(strSort);
        o.Line("sortStrings", FmtIter(strSort));
        o.Count(3);

        var backingMap = new LinkedDictionary<string, int> { ["a"] = 1 };
        var unmodMap = Collections.UnmodifiableMap(backingMap);
        backingMap["b"] = 2;
        o.Line("unmodMapLive", FmtMapEntries(unmodMap));
        o.Line("unmodMapPut", o.Catch(() => unmodMap.Add("c", 3)));
        o.Line("unmodMapKeysClear", o.Catch(() => unmodMap.Keys.Clear()));
        o.Line("unmodMapValsClear", o.Catch(() => unmodMap.Values.Clear()));
        o.Line("unmodMapNull", o.Catch(() => Collections.UnmodifiableMap<string, int>(null)));

        var backingList = new List<string> { "x", "y" };
        var unmodList = Collections.UnmodifiableList(backingList);
        backingList.Add("z");
        o.Line("unmodListLive", FmtIter(unmodList));
        o.Line("unmodListAdd", o.Catch(() => unmodList.Add("w")));
        o.Line("unmodListNull", o.Catch(() => Collections.UnmodifiableList<string>(null!)));
        o.Line("unmodSetNull", o.Catch(() => Collections.UnmodifiableSet<string>(null!)));
        o.Line("unmodCollNull", o.Catch(() => Collections.UnmodifiableCollection<string>(null!)));
        o.Count(2);

        var idSet = Collections.NewSetFromMap(new IdentityHashMap<string, bool>());
        string s1 = new string(new[] { 'a', 'b' });
        string s2 = new string(new[] { 'a', 'b' });
        idSet.Add(s1);
        idSet.Add(s2);
        o.Line("newSetFromIdMap", $"{idSet.Count},{(idSet.Contains("ab") ? "true" : "false")}");
        o.Count();

        var bsList = new List<int> { 1, 3, 5, 7, 9 };
        o.Line("bsFound", Collections.BinarySearch(bsList, 5));
        o.Line("bsMiss", Collections.BinarySearch(bsList, 4));
        Collections.Reverse(bsList);
        o.Line("reverse", FmtIter(bsList));
        Collections.Swap(bsList, 0, 4);
        o.Line("swap", FmtIter(bsList));
        o.Line("nCopies0", FmtIter(Collections.NCopies(0, "x")));
        o.Line("nCopies3", FmtIter(Collections.NCopies(3, "x")));
        o.Line("nCopiesNeg", o.Catch(() => _ = Collections.NCopies(-1, "x").ToList()));
        o.Count(6);

        o.EndSection("Collections");
    }

    private static void TestCollectionUtilsAndViews(CheckOut o)
    {
        o.Section("CollectionUtils");

        var ms = new LinkedDictionary<string, int> { ["a"] = 1, ["b"] = 2 };
        o.Line("mapToString", ms.MapToString());

        IDictionary<string, string?> m = new Dictionary<string, string?>();
        o.Line("ciaNullFn", $"{CheckOut.FmtNullable(m.ComputeIfAbsent("a", _ => null))},{(m.ContainsKey("a") ? "true" : "false")}");
        m["b"] = null;
        o.Line("ciaNullExisting", $"{m.ComputeIfAbsent("b", _ => "v")},{m["b"]}");

        m["c"] = null;
        o.Line("computeNullExistingRetNull", $"{CheckOut.FmtNullable(m.Compute("c", (_, _) => null!))},{(m.ContainsKey("c") ? "true" : "false")}");
        m["d"] = "x";
        o.Line("computeExistingRetNull", $"{CheckOut.FmtNullable(m.Compute("d", (_, _) => null!))},{(m.ContainsKey("d") ? "true" : "false")}");

        m["e"] = null;
        m.Merge("e", "new", (a, b) => a + b);
        o.Line("mergeNullExisting", CheckOut.FmtNullable(m["e"]));
        m.Merge("e", "z", (_, _) => null!);
        o.Line("mergeRetNull", $"has={(m.ContainsKey("e") ? "true" : "false")}");
        o.Line("mergeNullVal", o.Catch(() => m.Merge("f", null!, (a, b) => a + b)));

        m["g"] = null;
        o.Line("putIfAbsentNull", $"{CheckOut.FmtNullable(m.PutIfAbsent("g", "val"))},{m["g"]}");
        o.Line("putIfAbsentPresent", $"{m.PutIfAbsent("g", "val2")},{m["g"]}");
        o.Count(10);

        var cm = new ConcurrentDictionary<string, string>();
        o.Line("cmCiaNullFn", $"{CheckOut.FmtNullable(cm.ComputeIfAbsent("a", _ => null!))},{(cm.ContainsKey("a") ? "true" : "false")}");
        cm.Merge("b", "x", (a, b) => a + b);
        cm.Merge("b", "y", (_, _) => null!);
        o.Line("cmMergeRetNull", $"has={(cm.ContainsKey("b") ? "true" : "false")}");
        o.Line("cmMergeNullVal", o.Catch(() => cm.Merge("c", null!, (a, b) => a + b)));
        o.Count(2);

        var ksm = new WeakHashMap<string?, int> { [null!] = 0, ["a"] = 1, ["b"] = 2 };
        var ks = ksm.KeySet();
        o.Line("keySetHashWithNull", o.CatchVal(() => ks.GetHashCode() == ("a".GetHashCode() + "b".GetHashCode()), x => x ? "true" : "false"));
        var unmodKs = Collections.UnmodifiableMap(ksm).KeySet();
        o.Line("unmodKeySetRem", o.Catch(() => unmodKs.Remove("a")));

        var ll = new LinkedList<string>();
        o.Line("llEmptyRemFirst", o.Catch(() => ll.RemoveFirstAt()));

        var baseList = new List<int> { 10, 20, 30, 40, 50 };
        o.Line("subNeg", o.Catch(() => baseList.SubList(-1, 2)));
        o.Line("subOver", o.Catch(() => baseList.SubList(0, 10)));
        o.Line("subSwap", o.Catch(() => baseList.SubList(3, 2)));
        var sub = baseList.SubList(1, 4);
        sub.Add(99);
        o.Line("subLiveAdd", FmtIter(baseList));
        sub.Clear();
        o.Line("subLiveClear", FmtIter(baseList));
        o.Count(2);

        System.Collections.IList liList = new System.Collections.ArrayList { "a", "b", "c" };
        var lit = liList.ListIterator(liList.Count);
        o.Line("litPrevIdx", lit.PreviousIndex());
        o.Line("litPrev1", CheckOut.FmtNullable(lit.Previous()));
        lit.Remove();
        o.Line("litAfterRem", FmtIter(liList.Cast<object>()));
        o.Line("litDoubleRem", o.Catch(() => lit.Remove()));
        var lit0 = liList.ListIterator(0);
        o.Line("litStartPrev", o.Catch(() => lit0.Previous()));
        o.Count(3);

        var emptyIt = Collections.EmptyIterator<string>();
        o.Line("emptyItNext", o.Catch(() => emptyIt.Next()));

        IList<int> ri = new List<int> { 1, 2, 3, 4, 5 };
        o.Line("removeIf", $"{(ri.RemoveIf(x => (x & 1) == 0) ? "true" : "false")},{FmtIter(ri)}");
        ISet<int> rs = new TreeSet<int>(new[] { 1, 2, 3, 4, 5 });
        o.Line("removeIfSet", $"{(rs.RemoveIf(x => x > 3) ? "true" : "false")},{FmtIter(rs)}");
        IList<int> ra = new List<int> { 1, 2, 2, 3, 4 };
        o.Line("removeAllList", $"{(ra.RemoveAll(new[] { 2, 4 }) ? "true" : "false")},{FmtIter(ra)}");
        o.Count(3);

        o.Line("listOf", FmtIter(ListUtils.Of(1, 2, 3)));
        o.Line("listCopyOf", FmtIter(ListUtils.CopyOf(new[] { 4, 5 })));
        o.Line("mapOfCount", Map.Of("a", 1, "b", 2).Count);
        o.Line("setOfCount", Set.Of("a", "b").Count);
        o.Line("listBsStr", ListUtils.BinarySearch(new List<string> { "B", "_", "a", "~" }, "a"));
        o.Line("listBsDbl", ListUtils.BinarySearch(new List<double> { -1.0, -0.0, 0.0, 1.0, double.NaN }, double.NaN));
        o.Count(6);

        var cp = new List<Pair> { new(1, 3), new(1, 1), new(0, 2) };
        cp.Sort(Comparator.ComparingInt<Pair>(p => p.Key).ThenComparingInt(p => p.Id));
        o.Line("cmpChain", FmtIter(cp));
        o.Count();

        o.EndSection("CollectionUtils");
    }

    private static void TestEqualityAndHash(CheckOut o)
    {
        o.Section("EqualityHash");

        var l1 = new List<int> { 1, 2, 3 };
        var l2 = new List<int> { 1, 2, 3 };
        var l3 = new List<int> { 1, 3, 2 };
        o.Line("listEq", Objects.Equals((ICollection<int>)l1, l2));
        o.Line("listNeq", Objects.Equals((ICollection<int>)l1, l3));
        o.Line("listObjEq", Objects.Equals((object)l1, (object)l2));
        o.Line("listHashEq", Objects.Hash(l1) == Objects.Hash(l2));

        var big = new List<int> { 0, 1, 2, 3, 4 };
        o.Line("subEqList", Objects.Equals((object)big.SubList(1, 4), (object)l1));
        o.Line("unmodEqList", Objects.Equals((object)Collections.UnmodifiableList(l1), (object)l2));
        o.Line("syncEqList", Objects.Equals((object)Collections.SynchronizedList(l1), (object)l2));
        var cowL = new CopyOnWriteArrayList<int>();
        foreach (int v in l1) cowL.Add(v);
        var cowS = new CopyOnWriteArraySet<int>();
        var s1 = new HashSet<int> { 100, 1, 2 };
        foreach (int v in s1) cowS.Add(v);
        o.Line("cowEqList", Objects.Equals((object)cowL, (object)l2));
        o.Line("singleEqList", Objects.Equals((object)Collections.SingletonList(1), (object)new List<int> { 1 }));
        o.Line("emptyEqList", Objects.Equals((object)Collections.EmptyList<int>(), (object)new List<int>()));

        var nl1 = new List<List<int>> { new() { 1, 2 }, new() { 3 } };
        var nl2 = new List<List<int>> { new() { 1, 2 }, new() { 3 } };
        o.Line("nestedListEq", Objects.Equals((object)nl1, (object)nl2));
        o.Line("nestedListHashEq", Objects.Hash(nl1) == Objects.Hash(nl2));

        var s2 = new TreeSet<int>(new[] { 1, 2, 100 });
        o.Line("setEqTreeSet", Objects.Equals((object)s1, (object)s2));
        o.Line("setHashEqTreeSet", Objects.Hash(s1) == Objects.Hash(s2));
        o.Line("setNeqList", Objects.Equals((object)s1, (object)l1));
        o.Line("unmodSetEq", Objects.Equals((object)Collections.UnmodifiableSet(s1), (object)s2));
        o.Line("syncSetEq", Objects.Equals((object)Collections.SynchronizedSet(s1), (object)s2));
        o.Line("emptySetEq", Objects.Equals((object)Collections.EmptySet<int>(), (object)new HashSet<int>()));
        o.Line("singleSetEq", Objects.Equals((object)Collections.Singleton(1), (object)new HashSet<int> { 1 }));

        var intMap = new Dictionary<int, string> { [10] = "a", [20] = "b", [-5] = "c" };
        o.Line("intKeySetHash", intMap.KeySet().GetHashCode());

        var m1 = new Dictionary<string, List<int>> { ["a"] = new() { 1, 2 } };
        var m2 = new LinkedDictionary<string, List<int>> { ["a"] = new() { 1, 2 } };
        var m3 = new TreeMap<string, List<int>> { ["a"] = new() { 1, 2 } };
        o.Line("mapNestedEq", Objects.Equals((object)m1, (object)m2));
        o.Line("mapNestedTreeEq", Objects.Equals((object)m1, (object)m3));
        o.Line("mapNestedHashEq", Objects.Hash(m1) == Objects.Hash(m3));
        o.Line("unmodMapEq", Objects.Equals((object)Collections.UnmodifiableMap(m1), (object)m2));
        o.Line("syncMapEq", Objects.Equals((object)Collections.SynchronizedMap(m1), (object)m2));
        o.Line("emptyMapEq", Objects.Equals((object)Collections.EmptyMap<string, int>(), (object)new Dictionary<string, int>()));
        o.Line("singleMapEq", Objects.Equals((object)Collections.SingletonMap("a", 1), (object)Map.Of("a", 1)));

        var ts1 = new TreeSet<int>(new[] { 1, 2, 100 });
        o.Line("treeSetDirectEqHashSet", ts1.Equals(s1));
        var tm1 = new TreeMap<string, int> { ["a"] = 1 };
        var hm1 = new Dictionary<string, int> { ["a"] = 1 };
        o.Line("treeMapDirectEqHashMap", tm1.Equals(hm1));
        var lhm1 = new LinkedDictionary<string, int> { ["a"] = 1 };
        o.Line("linkedDictDirectEqMap", lhm1.Equals(hm1));
        var es1 = EnumSet<SampleEnum>.Of(SampleEnum.ALPHA);
        var hsEnum = new HashSet<SampleEnum> { SampleEnum.ALPHA };
        o.Line("enumSetDirectEqHashSet", es1.Equals(hsEnum));
        var em1 = new EnumMap<SampleEnum, int>(typeof(SampleEnum)) { [SampleEnum.ALPHA] = 1 };
        var hmEnum = new Dictionary<SampleEnum, int> { [SampleEnum.ALPHA] = 1 };
        o.Line("enumMapDirectEqMap", em1.Equals(hmEnum));

        o.Line("cowListDirectEqList", cowL.Equals(l1));
        o.Line("cowSetDirectEqSet", cowS.Equals(s1));

        o.Line("unmodListDirectEqList", Collections.UnmodifiableList(l1).Equals(l2));
        o.Line("syncListDirectEqList", Collections.SynchronizedList(l1).Equals(l2));
        o.Line("unmodSetDirectEqSet", Collections.UnmodifiableSet(s1).Equals(s2));
        o.Line("syncSetDirectEqSet", Collections.SynchronizedSet(s1).Equals(s2));
        o.Line("unmodMapDirectEqMap", Collections.UnmodifiableMap(hm1).Equals(tm1));
        o.Line("syncMapDirectEqMap", Collections.SynchronizedMap(hm1).Equals(tm1));
        o.Line("emptyMapDirectEqMap", Collections.EmptyMap<string, int>().Equals(new Dictionary<string, int>()));
        o.Line("emptyListDirectEqList", Collections.EmptyList<int>().Equals(new List<int>()));
        o.Line("emptySetDirectEqSet", Collections.EmptySet<int>().Equals(new HashSet<int>()));
        o.Line("singleSetDirectEqSet", Collections.Singleton(1).Equals(new HashSet<int> { 1 }));
        o.Line("singleMapDirectEqMap", Collections.SingletonMap("a", 1).Equals(Map.Of("a", 1)));
        object ik = new object();
        object iv1 = new string(new[] { 'z' });
        object iv2 = new string(new[] { 'z' });
        var im1 = new IdentityHashMap<object, object> { [ik] = iv1 };
        var im2 = new IdentityHashMap<object, object> { [ik] = iv2 };
        o.Line("idMapObjNeqDiffValRef", Objects.Equals((object)im1, (object)im2));
        im2[ik] = iv1;
        o.Line("idMapObjEqSameValRef", Objects.Equals((object)im1, (object)im2));

        var bsStr = new JavaBitSet();
        o.Line("bs.strEmpty", bsStr.ToString());
        bsStr.Set(1);
        bsStr.Set(5);
        bsStr.Set(65);
        o.Line("bs.str", bsStr.ToString());
        var tmStr = new TreeMap<string, int> { ["b"] = 2, ["a"] = 1 };
        o.Line("tm.str", tmStr.ToString());
        var tsStr = new TreeSet<int> { 3, 1, 2 };
        o.Line("ts.str", tsStr.ToString());
        var slStr = Collections.SingletonList("x");
        o.Line("sl.str", JavaText.Format(slStr));
        var ssStr = Collections.Singleton("y");
        o.Line("ss.str", ssStr.ToString());
        var smStr = Collections.SingletonMap("k", 7);
        o.Line("sm.str", smStr.ToString());
        o.Line("em.str", Collections.EmptyMap<string, int>().ToString());
        o.Line("el.str", Collections.EmptyList<int>().ToString());
        o.Line("es.str", Collections.EmptySet<int>().ToString());
        var cowLStr = new CopyOnWriteArrayList<int> { 4, 5 };
        o.Line("cowL.str", cowLStr.ToString());
        var cowSStr = new CopyOnWriteArraySet<int>();
        cowSStr.Add(8);
        o.Line("cowS.str", cowSStr.ToString());

        o.Count(56);
        o.EndSection("EqualityHash");
    }
}
