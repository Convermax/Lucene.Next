using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Util.Automaton;
using static Lucene.Util.Automaton.Automata;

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
    public static readonly CharacterRunAutomaton ENGLISH_STOPSET = new CharacterRunAutomaton(Operations.Determinize(Operations.Union(Arrays.AsList(MakeString("a"), MakeString("an"), MakeString("and"), MakeString("are"), MakeString("as"), MakeString("at"), MakeString("be"), MakeString("but"), MakeString("by"), MakeString("for"), MakeString("if"), MakeString("in"), MakeString("into"), MakeString("is"), MakeString("it"), MakeString("no"), MakeString("not"), MakeString("of"), MakeString("on"), MakeString("or"), MakeString("such"), MakeString("that"), MakeString("the"), MakeString("their"), MakeString("then"), MakeString("there"), MakeString("these"), MakeString("they"), MakeString("this"), MakeString("to"), MakeString("was"), MakeString("will"), MakeString("with"))), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT));
    private readonly CharacterRunAutomaton filter;
    private readonly ICharTermAttribute termAtt;
    private readonly IPositionIncrementAttribute posIncrAtt;
    private readonly ITermFrequencyAttribute termFreqAtt;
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
        posIncrAtt = AddAttribute<IPositionIncrementAttribute>();
        termAtt = AddAttribute<ICharTermAttribute>();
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
        termAtt = AddAttribute<ICharTermAttribute>();
        if (customTermFreq != null)
        {
            posIncrAtt = null;
            termFreqAtt = AddAttribute<ITermFrequencyAttribute>();
        }
        else
        {
            posIncrAtt = AddAttribute<IPositionIncrementAttribute>();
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
