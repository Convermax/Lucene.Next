using Lucene.Analysis;
using Lucene.Analysis.Standard;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.Suggest.Analyzing;

public class TestBlendedInfixSuggester : LuceneTestCase
{
    /// <summary>
    /// Test the weight transformation depending on the position of the matching term.
    /// </summary>
    public virtual void TestBlendedSort()
    {
        BytesRef payload = new BytesRef("star");
        Input[] keys = new Input[] { new Input("star wars: episode v - the empire strikes back", 8, payload) };
        BlendedInfixSuggester suggester = GetBlendedInfixSuggester(keys);

        AssertSuggestionsRanking(payload, suggester);
    }

    /// <summary>
    /// Test to validate the suggestions ranking according to the position coefficient, even if the
    /// weight associated to the suggestion is unitary.
    /// </summary>
    public virtual void TestBlendedSort_fieldWeightUnitary_shouldRankSuggestionsByPositionMatch()
    {
        BytesRef payload = new BytesRef("star");
        Input[] keys = new Input[] { new Input("star wars: episode v - the empire strikes back", 1, payload) };
        BlendedInfixSuggester suggester = GetBlendedInfixSuggester(keys);

        AssertSuggestionsRanking(payload, suggester);
    }

    /// <summary>
    /// Test to validate the suggestions ranking according to the position coefficient, even if the
    /// weight associated to the suggestion is zero.
    /// </summary>
    public virtual void TestBlendedSort_fieldWeightZero_shouldRankSuggestionsByPositionMatch()
    {
        BytesRef payload = new BytesRef("star");
        Input[] keys = new Input[] { new Input("star wars: episode v - the empire strikes back", 0, payload) };
        BlendedInfixSuggester suggester = GetBlendedInfixSuggester(keys);

        AssertSuggestionsRanking(payload, suggester);
    }

    /// <summary>
    /// Test to validate the suggestions ranking according to the position coefficient, even if the
    /// weight associated to the suggestion is very big, no overflow should happen.
    /// </summary>
    public virtual void TestBlendedSort_fieldWeightLongMax_shouldRankSuggestionsByPositionMatchWithNoOverflow()
    {
        BytesRef payload = new BytesRef("star");
        Input[] keys = new Input[] { new Input("star wars: episode v - the empire strikes back", long.MaxValue, payload) };
        BlendedInfixSuggester suggester = GetBlendedInfixSuggester(keys);

        AssertSuggestionsRanking(payload, suggester);
    }

    private void AssertSuggestionsRanking(BytesRef payload, BlendedInfixSuggester suggester)
    {
        // we query for star wars and check that the weight
        // is smaller when we search for tokens that are far from the beginning
        long w0 = GetInResults(suggester, "star ", payload, 1);
        long w1 = GetInResults(suggester, "war", payload, 1);
        long w2 = GetInResults(suggester, "empire ba", payload, 1);
        long w3 = GetInResults(suggester, "back", payload, 1);
        long w4 = GetInResults(suggester, "bacc", payload, 1);

        AssertTrue(w0 > w1);
        AssertTrue(w1 > w2);
        AssertTrue(w2 > w3);

        AssertTrue(w4 < 0);

        suggester.Dispose();
    }

    private BlendedInfixSuggester GetBlendedInfixSuggester(Input[] keys)
    {
        FileSystemInfo tempDir = CreateTempDir("BlendedInfixSuggesterTest");

        Analyzer a = new StandardAnalyzer(CharArraySet.EmptySet);
        BlendedInfixSuggester suggester = new BlendedInfixSuggester(NewFSDirectory(tempDir), a, a, AnalyzingInfixSuggester.DefaultMinPrefixChars, BlendedInfixSuggester.BlenderType.PositionLinear, BlendedInfixSuggester.DefaultNumFactor, false);
        suggester.Build(new InputArrayIterator(keys));
        return suggester;
    }

    /// <summary>
    /// Verify the different flavours of the blender types
    /// </summary>
    public virtual void TestBlendingType()
    {
        BytesRef pl = new BytesRef("lake");
        long w = 20;

        Input[] keys = new Input[] { new Input("top of the lake", w, pl) };

        FileSystemInfo tempDir = CreateTempDir("BlendedInfixSuggesterTest");
        Analyzer a = new StandardAnalyzer(CharArraySet.EmptySet);

        // BlenderType.LINEAR is used by default (remove position*10%)
        BlendedInfixSuggester suggester = new BlendedInfixSuggester(NewFSDirectory(tempDir), a);
        suggester.Build(new InputArrayIterator(keys));

        AssertEquals(w, GetInResults(suggester, "top", pl, 1));
        AssertEquals((int)(w * (1 - 0.10 * 2)), GetInResults(suggester, "the", pl, 1));
        AssertEquals((int)(w * (1 - 0.10 * 3)), GetInResults(suggester, "lake", pl, 1));

        suggester.Dispose();

        // BlenderType.RECIPROCAL is using 1/(1+p) * w where w is weight and p the position of the word
        suggester = new BlendedInfixSuggester(NewFSDirectory(tempDir), a, a, AnalyzingInfixSuggester.DefaultMinPrefixChars, BlendedInfixSuggester.BlenderType.PositionReciprocal, 1, false);
        suggester.Build(new InputArrayIterator(keys));

        AssertEquals(w, GetInResults(suggester, "top", pl, 1));
        AssertEquals((int)(w * 1 / (1 + 2)), GetInResults(suggester, "the", pl, 1));
        AssertEquals((int)(w * 1 / (1 + 3)), GetInResults(suggester, "lake", pl, 1));
        suggester.Dispose();

        // BlenderType.EXPONENTIAL_RECIPROCAL is using 1/(pow(1+p, exponent)) * w where w is weight and
        // p the position of the word
        suggester = new BlendedInfixSuggester(NewFSDirectory(tempDir), a, a, AnalyzingInfixSuggester.DefaultMinPrefixChars, BlendedInfixSuggester.BlenderType.PositionExponentialReciprocal, 1, 4.0, false, true, false);

        suggester.Build(new InputArrayIterator(keys));

        AssertEquals(w, GetInResults(suggester, "top", pl, 1));
        AssertEquals((int)(w * 1 / (Math.Pow(1 + 2, 4.0))), GetInResults(suggester, "the", pl, 1));
        AssertEquals((int)(w * 1 / (Math.Pow(1 + 3, 4.0))), GetInResults(suggester, "lake", pl, 1));

        suggester.Dispose();
    }

    /// <summary>
    /// Assert that the factor is important to get results that might be lower in term of weight but
    /// would be pushed up after the blending transformation
    /// </summary>
    public virtual void TestRequiresMore()
    {
        BytesRef lake = new BytesRef("lake");
        BytesRef star = new BytesRef("star");
        BytesRef ret = new BytesRef("ret");

        Input[] keys = new Input[] { new Input("top of the lake", 18, lake), new Input("star wars: episode v - the empire strikes back", 12, star), new Input("the returned", 10, ret) };

        FileSystemInfo tempDir = CreateTempDir("BlendedInfixSuggesterTest");
        Analyzer a = new StandardAnalyzer(CharArraySet.EmptySet);

        // if factor is small, we don't get the expected element
        BlendedInfixSuggester suggester = new BlendedInfixSuggester(NewFSDirectory(tempDir), a, a, AnalyzingInfixSuggester.DefaultMinPrefixChars, BlendedInfixSuggester.BlenderType.PositionReciprocal, 1, false);

        suggester.Build(new InputArrayIterator(keys));

        // we don't find it for in the 2 first
        AssertEquals(2, suggester.DoLookup("the", 2, true, false).Count);
        long w0 = GetInResults(suggester, "the", ret, 2);
        AssertTrue(w0 < 0);

        // but it's there if we search for 3 elements
        AssertEquals(3, suggester.DoLookup("the", 3, true, false).Count);
        long w1 = GetInResults(suggester, "the", ret, 3);
        AssertTrue(w1 > 0);

        suggester.Dispose();

        // if we increase the factor we have it
        suggester = new BlendedInfixSuggester(NewFSDirectory(tempDir), a, a, AnalyzingInfixSuggester.DefaultMinPrefixChars, BlendedInfixSuggester.BlenderType.PositionReciprocal, 2, false);
        suggester.Build(new InputArrayIterator(keys));

        // we have it
        long w2 = GetInResults(suggester, "the", ret, 2);
        AssertTrue(w2 > 0);

        // but we don't have the other
        long w3 = GetInResults(suggester, "the", star, 2);
        AssertTrue(w3 < 0);

        suggester.Dispose();
    }

    /// <summary>
    /// Handle trailing spaces that result in no prefix token LUCENE-6093
    /// </summary>
    public virtual void TestNullPrefixToken()
    {
        BytesRef payload = new BytesRef("lake");

        Input[] keys = new Input[] { new Input("top of the lake", 8, payload) };

        BlendedInfixSuggester suggester = GetBlendedInfixSuggester(keys);

        GetInResults(suggester, "of ", payload, 1);
        GetInResults(suggester, "the ", payload, 1);
        GetInResults(suggester, "lake ", payload, 1);

        suggester.Dispose();
    }

    public virtual void TestBlendedInfixSuggesterDedupsOnWeightTitleAndPayload()
    {
        // exactly same inputs
        Input[] inputDocuments = new Input[] { new Input("lend me your ear", 7, new BytesRef("uid1")), new Input("lend me your ear", 7, new BytesRef("uid1")) };
        DuplicateCheck(inputDocuments, 1);

        // inputs differ on payload
        inputDocuments = new Input[] { new Input("lend me your ear", 7, new BytesRef("uid1")), new Input("lend me your ear", 7, new BytesRef("uid2")) };
        DuplicateCheck(inputDocuments, 2);

        // exactly same input without payloads
        inputDocuments = new Input[] { new Input("lend me your ear", 7), new Input("lend me your ear", 7) };
        DuplicateCheck(inputDocuments, 1);

        // Same input with first has payloads, second does not
        inputDocuments = new Input[] { new Input("lend me your ear", 7, new BytesRef("uid1")), new Input("lend me your ear", 7) };
        DuplicateCheck(inputDocuments, 2);

        /*
        * same input, first not having a payload, the second having payload we would expect 2 entries
        * out but we are getting only 1 because the InputArrayIterator#hasPayloads() returns false
        * because the first item has no payload, therefore, when ingested, none of the 2 input has
        * payload and become 1
        */
        inputDocuments = new Input[] { new Input("lend me your ear", 7), new Input("lend me your ear", 7, new BytesRef("uid2")) };
        IList<Lookup.LookupResult> results = DuplicateCheck(inputDocuments, 1);
        AssertNull(results[0].Payload);

        // exactly same inputs but different weight
        inputDocuments = new Input[] { new Input("lend me your ear", 1, new BytesRef("uid1")), new Input("lend me your ear", 7, new BytesRef("uid1")) };
        DuplicateCheck(inputDocuments, 2);

        // exactly same inputs but different text
        inputDocuments = new Input[] { new Input("lend me your earings", 7, new BytesRef("uid1")), new Input("lend me your ear", 7, new BytesRef("uid1")) };
        DuplicateCheck(inputDocuments, 2);
    }

    public virtual void TestDuplicateDoesNotEvictDistinctSuggestion()
    {
        Input[] inputs = new Input[] { new Input("the lake", 1000), new Input("lake", 950), new Input("lake", 950), new Input("my lake", 920) };
        using (Analyzer analyzer = new StandardAnalyzer(CharArraySet.EmptySet))
        using (BlendedInfixSuggester suggester = new BlendedInfixSuggester(NewDirectory(), analyzer))
        {
            suggester.Build(new InputArrayIterator(inputs));
            IList<Lookup.LookupResult> results = suggester.DoLookup("lake", false, 2);
            AssertEquals(2, results.Count);
            AssertEquals("lake", results[0].Key.ToString());
            AssertEquals(950, results[0].Value);
            AssertEquals("the lake", results[1].Key.ToString());
            AssertEquals(900, results[1].Value);
        }
    }

    public virtual void TestSuggesterCountForAllLookups()
    {
        Input[] keys = new Input[] { new Input("lend me your ears", 1), new Input("as you sow so shall you reap", 1) };

        FileSystemInfo tempDir = CreateTempDir("BlendedInfixSuggesterTest");
        Analyzer a = new StandardAnalyzer(CharArraySet.EmptySet);

        // BlenderType.LINEAR is used by default (remove position*10%)
        BlendedInfixSuggester suggester = new BlendedInfixSuggester(NewFSDirectory(tempDir), a);
        suggester.Build(new InputArrayIterator(keys));

        string term = "you";

        IList<Lookup.LookupResult> responses = suggester.DoLookup(term, false, 1);
        AssertEquals(1, responses.Count);

        responses = suggester.DoLookup(term, false, 2);
        AssertEquals(2, responses.Count);

        responses = suggester.DoLookup(term, 1, false, false);
        AssertEquals(1, responses.Count);

        responses = suggester.DoLookup(term, 2, false, false);
        AssertEquals(2, responses.Count);

        responses = suggester.DoLookup(term, (Dictionary<BytesRef, Occur>)null, 1, false, false);
        AssertEquals(1, responses.Count);

        responses = suggester.DoLookup(term, (Dictionary<BytesRef, Occur>)null, 2, false, false);
        AssertEquals(2, responses.Count);

        responses = suggester.DoLookup(term, (HashSet<BytesRef>)null, 1, false, false);
        AssertEquals(1, responses.Count);

        responses = suggester.DoLookup(term, (HashSet<BytesRef>)null, 2, false, false);
        AssertEquals(2, responses.Count);

        responses = suggester.DoLookup(term, null, false, 1);
        AssertEquals(1, responses.Count);

        responses = suggester.DoLookup(term, null, false, 2);
        AssertEquals(2, responses.Count);

        responses = suggester.DoLookup(term, (BooleanQuery)null, 1, false, false);
        AssertEquals(1, responses.Count);

        responses = suggester.DoLookup(term, (BooleanQuery)null, 2, false, false);
        AssertEquals(2, responses.Count);

        suggester.Dispose();
    }

    public virtual void /*testT*/ Rying()
    {
        BytesRef lake = new BytesRef("lake");
        BytesRef star = new BytesRef("star");
        BytesRef ret = new BytesRef("ret");

        Input[] keys = new Input[] { new Input("top of the lake", 15, lake), new Input("star wars: episode v - the empire strikes back", 12, star), new Input("the returned", 10, ret) };

        FileSystemInfo tempDir = CreateTempDir("BlendedInfixSuggesterTest");
        Analyzer a = new StandardAnalyzer(CharArraySet.EmptySet);

        // if factor is small, we don't get the expected element
        BlendedInfixSuggester suggester = new BlendedInfixSuggester(NewFSDirectory(tempDir), a, a, AnalyzingInfixSuggester.DefaultMinPrefixChars, BlendedInfixSuggester.BlenderType.PositionReciprocal, BlendedInfixSuggester.DefaultNumFactor, false);
        suggester.Build(new InputArrayIterator(keys));

        IList<Lookup.LookupResult> responses = suggester.DoLookup("the", 4, true, false);

        foreach (Lookup.LookupResult response in responses)
        {
            JavaSystem.Out.Println(response);
        }

        suggester.Dispose();
    }

    private static long GetInResults(BlendedInfixSuggester suggester, string prefix, BytesRef payload, int num)
    {
        IList<Lookup.LookupResult> responses = suggester.DoLookup(prefix, num, true, false);

        foreach (Lookup.LookupResult response in responses)
        {
            if (response.Payload.Equals(payload))
            {
                return response.Value;
            }
        }

        return -1;
    }

    private IList<Lookup.LookupResult> DuplicateCheck(Input[] inputs, int expectedSuggestionCount)
    {
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false);
        BlendedInfixSuggester suggester = new BlendedInfixSuggester(NewDirectory(), a, a, AnalyzingInfixSuggester.DefaultMinPrefixChars, BlendedInfixSuggester.BlenderType.PositionReciprocal, 10, false);

        InputArrayIterator inputArrayIterator = new InputArrayIterator(inputs);
        suggester.Build(inputArrayIterator);

        IList<Lookup.LookupResult> results = suggester.DoLookup("ear", 10, true, true);
        AssertEquals(expectedSuggestionCount, results.Count);

        suggester.Dispose();
        a.Dispose();

        return results;
    }
}
