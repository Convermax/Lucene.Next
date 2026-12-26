using Lucene.Tests.Util;
using Lucene.Util;
using LookupResult = Lucene.Search.Suggest.Lookup.LookupResult;

namespace Lucene.Search.Suggest.Fst;

public class TestWFSTCompletion : LuceneTestCase
{
    public virtual void TestBasic()
    {
        Input[] keys = new Input[] { new Input("foo", 50), new Input("bar", 10), new Input("barbar", 12), new Input("barbara", 6) };

        Random random = new Random(Random().NextLong());
        Directory tempDir = GetDirectory();
        WFSTCompletionLookup suggester = new WFSTCompletionLookup(tempDir, "wfst");
        suggester.Build(new InputArrayIterator(keys));

        // top N of 2, but only foo is available
        IList<LookupResult> results = suggester.DoLookup("f", false, 2);
        AssertEquals(1, results.Count);
        AssertEquals("foo", results[0].Key.ToString());
        AssertEquals(50, results[0].Value);

        // make sure we don't get a dup exact suggestion:
        results = suggester.DoLookup("foo", false, 2);
        AssertEquals(1, results.Count);
        AssertEquals("foo", results[0].Key.ToString());
        AssertEquals(50, results[0].Value);

        // top N of 1 for 'bar': we return this even though barbar is higher
        results = suggester.DoLookup("bar", false, 1);
        AssertEquals(1, results.Count);
        AssertEquals("bar", results[0].Key.ToString());
        AssertEquals(10, results[0].Value);

        // top N Of 2 for 'b'
        results = suggester.DoLookup("b", false, 2);
        AssertEquals(2, results.Count);
        AssertEquals("barbar", results[0].Key.ToString());
        AssertEquals(12, results[0].Value);
        AssertEquals("bar", results[1].Key.ToString());
        AssertEquals(10, results[1].Value);

        // top N of 3 for 'ba'
        results = suggester.DoLookup("ba", false, 3);
        AssertEquals(3, results.Count);
        AssertEquals("barbar", results[0].Key.ToString());
        AssertEquals(12, results[0].Value);
        AssertEquals("bar", results[1].Key.ToString());
        AssertEquals(10, results[1].Value);
        AssertEquals("barbara", results[2].Key.ToString());
        AssertEquals(6, results[2].Value);
        tempDir.Dispose();
    }

    public virtual void TestLookupsDuringReBuild()
    {
        Directory tempDir = GetDirectory();
        WFSTCompletionLookup suggester = new WFSTCompletionLookup(tempDir, "wfst");
        SuggestRebuildTestUtil.TestLookupsDuringReBuild(suggester, Arrays.AsList(new Input("foo", 50), new Input("bar", 10), new Input("barbar", 12)), s =>
        {
            AssertEquals(3, s.Count);
            // top 3, but only 2 found
            IList<LookupResult> results = s.DoLookup("ba", false, 3);
            AssertEquals(2, results.Count);
            AssertEquals("barbar", results[0].Key.ToString());
            AssertEquals(12, results[0].Value);
            AssertEquals("bar", results[1].Key.ToString());
            AssertEquals(10, results[1].Value);
        }, Arrays.AsList(new Input("barbara", 6)), s =>
        {
            AssertEquals(4, s.Count);
            // top 3
            IList<LookupResult> results = s.DoLookup("ba", false, 3);
            AssertEquals(3, results.Count);
            AssertEquals("barbar", results[0].Key.ToString());
            AssertEquals(12, results[0].Value);
            AssertEquals("bar", results[1].Key.ToString());
            AssertEquals(10, results[1].Value);
            AssertEquals("barbara", results[2].Key.ToString());
            AssertEquals(6, results[2].Value);
        });

        tempDir.Dispose();
    }

    public virtual void TestExactFirst()
    {
        Directory tempDir = GetDirectory();
        WFSTCompletionLookup suggester = new WFSTCompletionLookup(tempDir, "wfst", true);

        suggester.Build(new InputArrayIterator(new Input[] { new Input("x y", 20), new Input("x", 2) }));

        for (int topN = 1; topN < 4; topN++)
        {
            IList<LookupResult> results = suggester.DoLookup("x", false, topN);

            AssertEquals(Math.Min(topN, 2), results.Count);

            AssertEquals("x", results[0].Key);
            AssertEquals(2, results[0].Value);

            if (topN > 1)
            {
                AssertEquals("x y", results[1].Key);
                AssertEquals(20, results[1].Value);
            }
        }

        tempDir.Dispose();
    }

    public virtual void TestNonExactFirst()
    {
        Directory tempDir = GetDirectory();
        WFSTCompletionLookup suggester = new WFSTCompletionLookup(tempDir, "wfst", false);

        suggester.Build(new InputArrayIterator(new Input[] { new Input("x y", 20), new Input("x", 2) }));

        for (int topN = 1; topN < 4; topN++)
        {
            IList<LookupResult> results = suggester.DoLookup("x", false, topN);

            AssertEquals(Math.Min(topN, 2), results.Count);

            AssertEquals("x y", results[0].Key);
            AssertEquals(20, results[0].Value);

            if (topN > 1)
            {
                AssertEquals("x", results[1].Key);
                AssertEquals(2, results[1].Value);
            }
        }

        tempDir.Dispose();
    }

    public virtual void TestRandom()
    {
        int numWords = AtLeast(1000);
        TreeMap<string, long> slowCompleter = new TreeMap<string, long>();
        TreeSet<string> allPrefixes = new TreeSet<string>();

        Input[] keys = new Input[numWords];

        for (int i = 0; i < numWords; i++)
        {
            string s;
            while (true)
            {
                // TODO: would be nice to fix this slowCompleter/comparator to
                // use full range, but we might lose some coverage too...
                s = TestUtil.RandomSimpleString(Random());
                if (!slowCompleter.ContainsKey(s))
                {
                    break;
                }
            }

            for (int j = 1; j < s.Length; j++)
            {
                allPrefixes.Add(s.SubstringFromTo(0, j));
            }
            // we can probably do Integer.MAX_VALUE here, but why worry.
            int weight = Random().NextInt(1 << 24);
            slowCompleter.Put(s, (long)weight);
            keys[i] = new Input(s, weight);
        }

        Directory tempDir = GetDirectory();
        WFSTCompletionLookup suggester = new WFSTCompletionLookup(tempDir, "wfst", false);
        suggester.Build(new InputArrayIterator(keys));

        AssertEquals(numWords, suggester.Count);
        Random random = new Random(Random().NextLong());
        foreach (string prefix in allPrefixes)
        {
            int topN = TestUtil.NextInt(random, 1, 10);
            IList<LookupResult> r = suggester.DoLookup(prefix, false, topN);

            // 2. go thru whole treemap (slowCompleter) and check it's actually the best suggestion
            IList<LookupResult> matches = new List<LookupResult>();

            // TODO: could be faster... but it's slowCompleter for a reason
            foreach (KeyValuePair<string, long> e in slowCompleter.GetEntrySet())
            {
                if (e.Key.StartsWith(prefix, StringComparison.Ordinal))
                {
                    matches.Add(new LookupResult(e.Key, e.Value));
                }
            }

            AssertTrue(matches.Count > 0);
            Collections.Sort(matches, new AnonymousComparator());
            if (matches.Count > topN)
            {
                matches.SubList(topN, matches.Count).Clear();
            }

            AssertEquals(matches.Count, r.Count);

            for (int hit = 0; hit < r.Count; hit++)
            {
                // System.out.println("  check hit " + hit);
                AssertEquals(matches[hit].Key.ToString(), r[hit].Key.ToString());
                AssertEquals(matches[hit].Value, r[hit].Value);
            }
        }

        tempDir.Dispose();
    }

    private sealed class AnonymousComparator() : IComparer<LookupResult>
    {
        public int Compare(LookupResult left, LookupResult right)
        {
            int cmp = (right.Value).CompareTo(left.Value);
            if (cmp == 0)
            {
                return left.CompareTo(right);
            }
            else
            {
                return cmp;
            }
        }
    }

    public virtual void Test0ByteKeys()
    {
        BytesRef key1 = new BytesRef(4);
        key1.Length = 4;
        BytesRef key2 = new BytesRef(3);
        key1.Length = 3;

        Directory tempDir = GetDirectory();
        WFSTCompletionLookup suggester = new WFSTCompletionLookup(tempDir, "wfst", false);

        suggester.Build(new InputArrayIterator(new Input[] { new Input(key1, 50), new Input(key2, 50) }));
        tempDir.Dispose();
    }

    public virtual void TestEmpty()
    {
        Directory tempDir = GetDirectory();
        WFSTCompletionLookup suggester = new WFSTCompletionLookup(tempDir, "wfst", false);

        suggester.Build(new InputArrayIterator(new Input[0]));
        AssertEquals(0, suggester.Count);
        IList<LookupResult> result = suggester.DoLookup("a", false, 20);
        AssertTrue(result.IsEmpty());
        tempDir.Dispose();
    }

    private Directory GetDirectory() => NewDirectory();
}
