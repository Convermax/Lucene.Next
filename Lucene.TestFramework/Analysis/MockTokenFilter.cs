using static Lucene.Util.Automaton.Automata;
using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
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
public sealed class MockTokenFilter : TokenFilter
{
    /// <summary>
    /// Empty set of stopwords
    /// </summary>
    public static readonly CharacterRunAutomaton EMPTY_STOPSET = new CharacterRunAutomaton(MakeEmpty());
    /// <summary>
    /// Set of common english stopwords
    /// </summary>
    public static readonly CharacterRunAutomaton ENGLISH_STOPSET = new CharacterRunAutomaton(Operations.Determinize(Operations.Union(DummyArrays.AsList(MakeString("a"), MakeString("an"), MakeString("and"), MakeString("are"), MakeString("as"), MakeString("at"), MakeString("be"), MakeString("but"), MakeString("by"), MakeString("for"), MakeString("if"), MakeString("in"), MakeString("into"), MakeString("is"), MakeString("it"), MakeString("no"), MakeString("not"), MakeString("of"), MakeString("on"), MakeString("or"), MakeString("such"), MakeString("that"), MakeString("the"), MakeString("their"), MakeString("then"), MakeString("there"), MakeString("these"), MakeString("they"), MakeString("this"), MakeString("to"), MakeString("was"), MakeString("will"), MakeString("with"))), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT));
    private readonly CharacterRunAutomaton filter;
    private readonly CharTermAttribute termAtt;
    private readonly PositionIncrementAttribute posIncrAtt;
    private readonly TermFrequencyAttribute termFreqAtt;
    private readonly Func<ICharSequence, int> customTermFreq;
    private int skippedPositions;
    /// <summary>
    /// Create a new MockTokenFilter.
    /// </summary>
    /// <param name = "input">TokenStream to filter</param>
    /// <param name = "filter">DFA representing the terms that should be removed.</param>
    public MockTokenFilter(TokenStream input, CharacterRunAutomaton filter) : base(input)
    {
        this.filter = filter;
        termFreqAtt = null;
        customTermFreq = null;
        posIncrAtt = AddAttribute<PositionIncrementAttribute>();
        termAtt = AddAttribute<CharTermAttribute>();
    }

    /// <summary>
    /// Create a new MockTokenFilter that will generate custom term frequencies.
    /// </summary>
    /// <param name = "input">TokenStream to filter</param>
    /// <param name = "filter">DFA representing the terms that should be removed.</param>
    /// <param name = "customTermFreq">optional method mapping term to score</param>
    public MockTokenFilter(TokenStream input, CharacterRunAutomaton filter, Func<ICharSequence, int> customTermFreq) : base(input)
    {
        this.filter = filter;
        this.customTermFreq = customTermFreq;
        termAtt = AddAttribute<CharTermAttribute>();
        if (customTermFreq != null)
        {
            posIncrAtt = null;
            termFreqAtt = AddAttribute<TermFrequencyAttribute>();
        }
        else
        {
            posIncrAtt = AddAttribute<PositionIncrementAttribute>();
            termFreqAtt = null;
        }
    }

    public override bool IncrementToken()
    {
        // TODO: fix me when posInc=false, to work like FilteringTokenFilter in that case and not return
        // initial token with posInc=0 ever
        // return the first non-stop word found
        skippedPositions = 0;
        while (input.IncrementToken())
        {
            if (!filter.Run(termAtt.Buffer, 0, termAtt.Length))
            {
                if (termFreqAtt != null)
                {
                    termFreqAtt.SetTermFrequency(customTermFreq.Apply(termAtt));
                }

                if (posIncrAtt != null)
                {
                    posIncrAtt.SetPositionIncrement(posIncrAtt.GetPositionIncrement() + skippedPositions);
                }

                return true;
            }

            if (posIncrAtt != null)
            {
                skippedPositions += posIncrAtt.GetPositionIncrement();
            }
        }

        // reached EOS -- return false
        return false;
    }

    public override void End()
    {
        base.End();
        if (posIncrAtt != null)
        {
            posIncrAtt.SetPositionIncrement(posIncrAtt.GetPositionIncrement() + skippedPositions);
        }
    }

    public override void Reset()
    {
        base.Reset();
        skippedPositions = 0;
    }
}