using Lucene.Search.Suggest.Fst;
using Lucene.Search.Suggest.Tst;
using Lucene.Tests.Util;
using LookupResult = Lucene.Search.Suggest.Lookup.LookupResult;

namespace Lucene.Search.Suggest;

public class TestPersistence : LuceneTestCase
{
    public readonly string[] Keys = new string[] { "one", "two", "three", "four", "oneness", "onerous", "onesimus", "twofold", "twonk", "thrive", "through", "threat", "foundation", "fourier", "fourty" };

    public virtual void TestTSTPersistence()
    {
        RunTest(typeof(TSTLookup), true);
    }

    public virtual void TestFSTPersistence()
    {
        RunTest(typeof(FSTCompletionLookup), false);
    }

    private Directory GetDirectory() => NewDirectory();

    private void RunTest(Type lookupClass, bool supportsExactWeights)
    {
        // Add all input keys.
        Lookup lookup;
        Directory tempDir = GetDirectory();
        if (lookupClass == typeof(TSTLookup))
        {
            lookup = new TSTLookup(tempDir, "suggest");
        }
        else if (lookupClass == typeof(FSTCompletionLookup))
        {
            lookup = new FSTCompletionLookup(tempDir, "suggest");
        }
        else
        {
            lookup = lookupClass.GetConstructor().NewInstance<Lookup>();
        }

        Input[] keys = new Input[this.Keys.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            keys[i] = new Input(this.Keys[i], i);
        }

        lookup.Build(new InputArrayIterator(keys));

        // Store the suggester.
        FileSystemInfo storeDir = CreateTempDir(LuceneTestCase.GetTestClass().GetSimpleName());
        lookup.Store(Files.NewOutputStream(storeDir.Resolve("lookup.dat")));

        // Re-read it from disk.
        lookup = lookupClass.GetConstructor().NewInstance<Lookup>();
        lookup.Load(Files.NewInputStream(storeDir.Resolve("lookup.dat")));

        // Assert validity.
        Random random = Random();
        long previous = long.MinValue;
        foreach (Input k in keys)
        {
            IList<LookupResult> list = lookup.DoLookup(k.term.Utf8ToString(), false, 1);
            AssertEquals(1, list.Count);
            LookupResult lookupResult = list[0];
            AssertNotNull(k.term.Utf8ToString(), lookupResult.Key);

            if (supportsExactWeights)
            {
                AssertEquals(k.term.Utf8ToString(), k.v, lookupResult.Value);
            }
            else
            {
                AssertTrue(lookupResult.Value + ">=" + previous, lookupResult.Value >= previous);
                previous = lookupResult.Value;
            }
        }

        tempDir.Dispose();
    }
}
