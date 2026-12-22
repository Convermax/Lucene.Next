using Lucene.Analysis;
using Lucene.Tests.Util;
using Lucene.Util.Automaton;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Tests.Analysis;
public sealed class MockAnalyzer : Analyzer
{
    private readonly CharacterRunAutomaton runAutomaton;
    private readonly bool lowerCase;
    private readonly CharacterRunAutomaton filter;
    private readonly Func<ICharSequence, int> customTermFreq;
    private int positionIncrementGap;
    private int? offsetGap;
    private readonly Random random;
    private Dictionary<string, int> previousMappings = new Dictionary<string, int>();
    private bool enableChecks = true;
    private int maxTokenLength = MockTokenizer.DEFAULT_MAX_TOKEN_LENGTH;
    /// <summary>
    /// Creates a new MockAnalyzer.
    /// </summary>
    /// <param name = "random">Random for payloads behavior</param>
    /// <param name = "runAutomaton">DFA describing how tokenization should happen (e.g. [a-zA-Z]+)</param>
    /// <param name = "lowerCase">true if the tokenizer should lowercase terms</param>
    /// <param name = "filter">DFA describing how terms should be filtered (set of stopwords, etc)</param>
    public MockAnalyzer(Random random, CharacterRunAutomaton runAutomaton, bool lowerCase, CharacterRunAutomaton filter, Func<ICharSequence, int> customTermFreq) : base(PER_FIELD_REUSE_STRATEGY)
    {
        // TODO: this should be solved in a different way; Random should not be shared (!).
        this.random = new Random((int)random.NextLong());
        this.runAutomaton = runAutomaton;
        this.lowerCase = lowerCase;
        this.filter = filter;
        this.customTermFreq = customTermFreq;
    }

    /// <summary>
    /// Calls {@link #MockAnalyzer(Random, CharacterRunAutomaton, boolean, CharacterRunAutomaton,
    /// Function) MockAnalyzer(random, runAutomaton, lowerCase, MockTokenFilter.EMPTY_STOPSET, null}).
    /// </summary>
    public MockAnalyzer(Random random, CharacterRunAutomaton runAutomaton, bool lowerCase, CharacterRunAutomaton filter) : this(random, runAutomaton, lowerCase, filter, null)
    {
    }

    /// <summary>
    /// Calls {@link #MockAnalyzer(Random, CharacterRunAutomaton, boolean, CharacterRunAutomaton,
    /// Function) MockAnalyzer(random, runAutomaton, lowerCase, MockTokenFilter.EMPTY_STOPSET, null}).
    /// </summary>
    public MockAnalyzer(Random random, CharacterRunAutomaton runAutomaton, bool lowerCase) : this(random, runAutomaton, lowerCase, MockTokenFilter.EMPTY_STOPSET, null)
    {
    }

    /// <summary>
    /// Create a Whitespace-lowercasing analyzer with no stopwords removal and custom term frequencies.
    /// 
    /// <p>Calls {@link #MockAnalyzer(Random, CharacterRunAutomaton, boolean, CharacterRunAutomaton,
    /// Function) MockAnalyzer(random, MockTokenizer.WHITESPACE, true, MockTokenFilter.EMPTY_STOPSET,
    /// customTermFreq}).
    /// </summary>
    public MockAnalyzer(Random random, Func<ICharSequence, int> customTermFreq) : this(random, MockTokenizer.WHITESPACE, true, MockTokenFilter.EMPTY_STOPSET, customTermFreq)
    {
    }

    /// <summary>
    /// Create a Whitespace-lowercasing analyzer with no stopwords removal.
    /// 
    /// <p>Calls {@link #MockAnalyzer(Random, CharacterRunAutomaton, boolean, CharacterRunAutomaton,
    /// Function) MockAnalyzer(random, MockTokenizer.WHITESPACE, true, MockTokenFilter.EMPTY_STOPSET,
    /// null}).
    /// </summary>
    public MockAnalyzer(Random random) : this(random, MockTokenizer.WHITESPACE, true, MockTokenFilter.EMPTY_STOPSET, null)
    {
    }

    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        MockTokenizer tokenizer = new MockTokenizer(runAutomaton, lowerCase, maxTokenLength);
        tokenizer.SetEnableChecks(enableChecks);
        MockTokenFilter filt;
        filt = new MockTokenFilter(tokenizer, filter, customTermFreq);
        return new TokenStreamComponents(tokenizer, MaybePayload(filt, fieldName));
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        TokenStream result = @in;
        if (lowerCase)
        {
            result = new MockLowerCaseFilter(result);
        }

        return result;
    }

    private TokenFilter MaybePayload(TokenFilter stream, string fieldName)
    {
        lock (this)
        {
            int? val = previousMappings.GetValueOrDefaultNullable(fieldName);
            if (val == null)
            {
                // no payloads
                val = -1;
                if (LuceneTestCase.Rarely(random))
                {
                    switch (random.NextInt(3))
                    {
                        case 0:
                            // no payloads
                            val = -1;
                            break;
                        case 1:
                            // variable length payload
                            val = int.MaxValue;
                            break;
                        case 2:
                            // fixed length payload
                            val = random.NextInt(12);
                            break;
                    }
                }

                if (LuceneTestCase.VERBOSE)
                {
                    if (val == int.MaxValue)
                    {
                        DummySystem.@out.Println("MockAnalyzer: field=" + fieldName + " gets variable length payloads");
                    }
                    else if (val != -1)
                    {
                        DummySystem.@out.Println("MockAnalyzer: field=" + fieldName + " gets fixed length=" + val + " payloads");
                    }
                }

                // save it so we are consistent for this field
                previousMappings.Put(fieldName, val.Value);
            }

            if (val == -1)
                return stream;
            else if (val == int.MaxValue)
                return new MockVariableLengthPayloadFilter(random, stream);
            else
                return new MockFixedLengthPayloadFilter(random, stream, val.Value);
        }
    }

    public void SetPositionIncrementGap(int positionIncrementGap)
    {
        this.positionIncrementGap = positionIncrementGap;
    }

    public override int GetPositionIncrementGap(string fieldName)
    {
        return positionIncrementGap;
    }

    /// <summary>
    /// Set a new offset gap which will then be added to the offset when several fields with the same
    /// name are indexed
    /// </summary>
    /// <param name = "offsetGap">The offset gap that should be used.</param>
    public void SetOffsetGap(int offsetGap)
    {
        this.offsetGap = offsetGap;
    }

    /// <summary>
    /// Get the offset gap between tokens in fields if several fields with the same name were added.
    /// </summary>
    /// <param name = "fieldName">Currently not used, the same offset gap is returned for each field.</param>
    public override int GetOffsetGap(string fieldName)
    {
        return offsetGap == null ? base.GetOffsetGap(fieldName) : offsetGap.Value;
    }

    /// <summary>
    /// Toggle consumer workflow checking: if your test consumes tokenstreams normally you should leave
    /// this enabled.
    /// </summary>
    public void SetEnableChecks(bool enableChecks)
    {
        this.enableChecks = enableChecks;
    }

    /// <summary>
    /// Toggle maxTokenLength for MockTokenizer
    /// </summary>
    public void SetMaxTokenLength(int length)
    {
        this.maxTokenLength = length;
    }
}