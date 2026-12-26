using System.Text;
using Lucene.Tests.Util;
using Lucene.Util;
using Completion = Lucene.Search.Suggest.Fst.FSTCompletion.Completion;
using LookupResult = Lucene.Search.Suggest.Lookup.LookupResult;

namespace Lucene.Search.Suggest.Fst;

/// <summary>
/// Unit tests for <see cref="FSTCompletion"/>.
/// </summary>
public class TestFSTCompletion : LuceneTestCase
{
    public static Input Tf(string t, int v)
    {
        return new Input(t, v);
    }

    private FSTCompletion completion;
    private FSTCompletion completionAlphabetical;

    public override void SetUp()
    {
        base.SetUp();

        FSTCompletionBuilder builder = new FSTCompletionBuilder();
        foreach (Input tf in EvalKeys())
        {
            builder.Add(tf.term, (int)tf.v);
        }

        completion = builder.Build();
        completionAlphabetical = new FSTCompletion(completion.FST, false, true);
    }

    private Input[] EvalKeys()
    {
        Input[] keys = new Input[] { Tf("one", 0), Tf("oneness", 1), Tf("onerous", 1), Tf("onesimus", 1), Tf("two", 1), Tf("twofold", 1), Tf("twonk", 1), Tf("thrive", 1), Tf("through", 1), Tf("threat", 1), Tf("three", 1), Tf("foundation", 1), Tf("fourblah", 1), Tf("fourteen", 1), Tf("four", 0), Tf("fourier", 0), Tf("fourty", 0), Tf("xo", 1) };
        return keys;
    }

    public virtual void TestExactMatchHighPriority()
    {
        AssertMatchEquals(completion.Lookup(StringToCharSequence("two"), 1), "two/1.0");
    }

    public virtual void TestExactMatchLowPriority()
    {
        AssertMatchEquals(completion.Lookup(StringToCharSequence("one"), 2), "one/0.0", "oneness/1.0");
    }

    public virtual void TestCompletionStream()
    {
        var completions = completion.Lookup("fo").Where(c => !c.Utf8.Utf8ToString().Contains("fourteen", StringComparison.Ordinal)).OrderBy(c => c.Utf8.Utf8ToString().ToLowerCase(Locale.Root), StringComparer.Ordinal).ToList();

        AssertMatchEquals(completions, "foundation/1", "four/0", "fourblah/1", "fourier/0", "fourty/1.0");
    }

    public virtual void TestExactMatchReordering()
    {
        // Check reordering of exact matches.
        AssertMatchEquals(completion.Lookup(StringToCharSequence("four"), 4), "four/0.0", "fourblah/1.0", "fourteen/1.0", "fourier/0.0");
    }

    public virtual void TestRequestedCount()
    {
        // 'one' is promoted after collecting two higher ranking results.
        AssertMatchEquals(completion.Lookup(StringToCharSequence("one"), 2), "one/0.0", "oneness/1.0");

        // 'four' is collected in a bucket and then again as an exact match.
        AssertMatchEquals(completion.Lookup(StringToCharSequence("four"), 2), "four/0.0", "fourblah/1.0");

        // Check reordering of exact matches.
        AssertMatchEquals(completion.Lookup(StringToCharSequence("four"), 4), "four/0.0", "fourblah/1.0", "fourteen/1.0", "fourier/0.0");

        // 'one' is at the top after collecting all alphabetical results.
        AssertMatchEquals(completionAlphabetical.Lookup(StringToCharSequence("one"), 2), "one/0.0", "oneness/1.0");

        // 'one' is not promoted after collecting two higher ranking results.
        FSTCompletion noPromotion = new FSTCompletion(completion.FST, true, false);
        AssertMatchEquals(noPromotion.Lookup(StringToCharSequence("one"), 2), "oneness/1.0", "onerous/1.0");

        // 'one' is at the top after collecting all alphabetical results.
        AssertMatchEquals(completionAlphabetical.Lookup(StringToCharSequence("one"), 2), "one/0.0", "oneness/1.0");
    }

    public virtual void TestMiss()
    {
        AssertMatchEquals(completion.Lookup(StringToCharSequence("xyz"), 1));
    }

    public virtual void TestAlphabeticWithWeights()
    {
        AssertEquals(0, completionAlphabetical.Lookup(StringToCharSequence("xyz"), 1).Count);
    }

    public virtual void TestFullMatchList()
    {
        // one/0.0 is returned first because it's an exact match.
        AssertMatchEquals(completion.Lookup(StringToCharSequence("one"), int.MaxValue), "one/0.0", "oneness/1.0", "onerous/1.0", "onesimus/1.0");

        // full sorted order by weight+alphabetical.
        AssertMatchEquals(completion.Lookup(StringToCharSequence("on"), int.MaxValue), "oneness/1.0", "onerous/1.0", "onesimus/1.0", "one/0.0");
    }

    public virtual void TestThreeByte()
    {
        string key = Encoding.UTF8.GetString(new byte[] { (byte)0xF0, (byte)0xA4, (byte)0xAD, (byte)0xA2 });
        FSTCompletionBuilder builder = new FSTCompletionBuilder();
        builder.Add(new BytesRef(key), 0);

        FSTCompletion lookup = builder.Build();
        IList<Completion> result = lookup.Lookup(key, 1);
        AssertEquals(1, result.Count);
    }

    public virtual void TestLargeInputConstantWeights()
    {
        Directory tempDir = GetDirectory();
        FSTCompletionLookup lookup = new FSTCompletionLookup(tempDir, "fst", 10, true);

        Random r = Random();
        IList<Input> keys = new List<Input>();
        for (int i = 0; i < 5000; i++)
        {
            keys.Add(new Input(TestUtil.RandomSimpleString(r), -1));
        }

        lookup.Build(new InputArrayIterator(keys));

        // All the weights were constant, so all returned buckets must be constant, whatever they
        // are.
        long? previous = null;
        foreach (Input tf in keys)
        {
            long? current = (long)lookup.Get(tf.term.Utf8ToString());
            if (previous != null)
            {
                AssertEquals(previous, current);
            }

            previous = current;
        }

        tempDir.Dispose();
    }

    public virtual void TestMultilingualInput()
    {
        IList<Input> input = TestLookupBenchmark.ReadTop50KWiki();

        Directory tempDir = GetDirectory();
        FSTCompletionLookup lookup = new FSTCompletionLookup(tempDir, "fst");
        lookup.Build(new InputArrayIterator(input));
        AssertEquals(input.Count, lookup.Count);
        foreach (Input tf in input)
        {
            AssertNotNull("Not found: " + tf.term.ToString(), lookup.Get(tf.term.Utf8ToString()));
            AssertEquals(tf.term.Utf8ToString(), lookup.DoLookup(tf.term.Utf8ToString(), true, 1)[0].Key);
        }

        IList<LookupResult> result = lookup.DoLookup("wit", true, 5);
        AssertEquals(5, result.Count);
        AssertEquals("wit", result[0].Key.ToString()); // exact match.
        AssertEquals("with", result[1].Key.ToString()); // highest count.
        tempDir.Dispose();
    }

    public virtual void TestEmptyInput()
    {
        completion = new FSTCompletionBuilder().Build();
        AssertMatchEquals(completion.Lookup(StringToCharSequence(""), 10));
    }

    public virtual void TestLookupsDuringReBuild()
    {
        Directory tempDir = GetDirectory();
        FSTCompletionLookup lookup = new FSTCompletionLookup(tempDir, "fst");
        SuggestRebuildTestUtil.TestLookupsDuringReBuild(lookup, Arrays.AsList(Tf("wit", 42), Tf("ham", 3), Tf("with", 7)), s =>
        {
            AssertEquals(3, s.Count);
            IList<LookupResult> result = s.DoLookup(StringToCharSequence("wit"), true, 5);
            AssertEquals(2, result.Count);
            AssertEquals("wit", result[0].Key.ToString());
            AssertEquals("with", result[1].Key.ToString());
        }, Arrays.AsList(Tf("witch", 30)), s =>
        {
            AssertEquals(4, s.Count);
            IList<LookupResult> result = s.DoLookup(StringToCharSequence("wit"), true, 5);
            AssertEquals(3, result.Count);
            AssertEquals("wit", result[0].Key.ToString());
            AssertEquals("witch", result[1].Key.ToString());
            AssertEquals("with", result[2].Key.ToString());
        });
        tempDir.Dispose();
    }

    // TODO: incredibly slow
    [Nightly]
    public virtual void TestRandom()
    {
        IList<Input> freqs = new List<Input>();
        Random rnd = Random();
        for (int i = 0; i < 2500 + rnd.NextInt(2500); i++)
        {
            int weight = rnd.NextInt(100);
            freqs.Add(new Input("" + rnd.NextLong(), weight));
        }

        Directory tempDir = GetDirectory();
        FSTCompletionLookup lookup = new FSTCompletionLookup(tempDir, "fst");
        lookup.Build(new InputArrayIterator(freqs.ToArray()));

        foreach (Input tf in freqs)
        {
            string term = tf.term.Utf8ToString();
            for (int i = 1; i < term.Length; i++)
            {
                string prefix = term.SubstringFromTo(0, i);
                foreach (LookupResult lr in lookup.DoLookup(StringToCharSequence(prefix), true, 10))
                {
                    AssertTrue(lr.Key.ToString().StartsWith(prefix, StringComparison.Ordinal));
                }
            }
        }

        tempDir.Dispose();
    }

    private string StringToCharSequence(string prefix)
    {
        return prefix;
    }

    private void AssertMatchEquals(IList<Completion> res, params string[] expected)
    {
        string[] result = new string[res.Count];
        for (int i = 0; i < res.Count; i++)
        {
            result[i] = res[i].ToString();
        }

        if (!Arrays.Equals(StripScore(expected), StripScore(result)))
        {
            int colLen = Math.Max(MaxLen(expected), MaxLen(result));

            StringBuilder b = new StringBuilder();
            string format = "%" + colLen + "s  " + "%" + colLen + "s\n";
            b.Append(string.Format(Locale.Root, format, "Expected", "Result"));
            for (int i = 0; i < Math.Max(result.Length, expected.Length); i++)
            {
                b.Append(string.Format(Locale.Root, format, i < expected.Length ? expected[i] : "--", i < result.Length ? result[i] : "--"));
            }

            JavaSystem.Err.Println(b);
            Fail("Expected different output:\n" + b);
        }
    }

    private string[] StripScore(string[] expected)
    {
        string[] result = new string[expected.Length];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = expected[i].ReplaceAll("\\/[0-9\\.]+", "");
        }

        return result;
    }

    private int MaxLen(string[] result)
    {
        int len = 0;
        foreach (string s in result)
        {
            len = Math.Max(len, s.Length);
        }

        return len;
    }

    private Directory GetDirectory() => NewDirectory();
}
