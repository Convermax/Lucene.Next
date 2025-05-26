using static Org.Apache.Lucene.Util.Automaton.Automata;
using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Analysis.Tokenattributes;
using Org.Apache.Lucene.Util.Automaton;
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

namespace Org.Apache.Lucene.Tests.Analysis;
public sealed class MockTokenFilter : TokenFilter
{
    /// <summary>
    /// Empty set of stopwords
    /// </summary>
    public static readonly CharacterRunAutomaton EMPTY_STOPSET = new CharacterRunAutomaton(MakeEmpty());
    /// <summary>
    /// Set of common english stopwords
    /// </summary>
    public static readonly CharacterRunAutomaton ENGLISH_STOPSET = new CharacterRunAutomaton(Operations.Determinize(Operations.Union(Arrays.AsList(MakeString("a"), MakeString("an"), MakeString("and"), MakeString("are"), MakeString("as"), MakeString("at"), MakeString("be"), MakeString("but"), MakeString("by"), MakeString("for"), MakeString("if"), MakeString("in"), MakeString("into"), MakeString("is"), MakeString("it"), MakeString("no"), MakeString("not"), MakeString("of"), MakeString("on"), MakeString("or"), MakeString("such"), MakeString("that"), MakeString("the"), MakeString("their"), MakeString("then"), MakeString("there"), MakeString("these"), MakeString("they"), MakeString("this"), MakeString("to"), MakeString("was"), MakeString("will"), MakeString("with"))), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT));
    private readonly CharacterRunAutomaton filter;
    private readonly CharTermAttribute termAtt = AddAttribute(typeof(CharTermAttribute));
    private readonly PositionIncrementAttribute posIncrAtt = AddAttribute(typeof(PositionIncrementAttribute));
    private int skippedPositions;
    /// <summary>
    /// Create a new MockTokenFilter.
    /// </summary>
    /// <param name = "input">TokenStream to filter</param>
    /// <param name = "filter">DFA representing the terms that should be removed.</param>
    public MockTokenFilter(TokenStream input, CharacterRunAutomaton filter) : base(input)
    {
        this.filter = filter;
    }

    public override bool IncrementToken()
    {
        // TODO: fix me when posInc=false, to work like FilteringTokenFilter in that case and not return
        // initial token with posInc=0 ever
        // return the first non-stop word found
        skippedPositions = 0;
        while (input.IncrementToken())
        {
            if (!filter.Run(termAtt.Buffer(), 0, termAtt.length()))
            {
                posIncrAtt.SetPositionIncrement(posIncrAtt.GetPositionIncrement() + skippedPositions);
                return true;
            }

            skippedPositions += posIncrAtt.GetPositionIncrement();
        }

        // reached EOS -- return false
        return false;
    }

    public override void End()
    {
        base.End();
        posIncrAtt.SetPositionIncrement(posIncrAtt.GetPositionIncrement() + skippedPositions);
    }

    public override void Reset()
    {
        base.Reset();
        skippedPositions = 0;
    }
}