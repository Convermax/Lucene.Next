using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis.Hunspell;

/// <summary>
/// <para>
/// TokenFilter that uses hunspell affix rules and words to stem tokens. Since hunspell supports a
/// word having multiple stems, this filter can emit multiple tokens for each consumed token
/// </para>
/// <para>
/// Note: This filter is aware of the <see cref="IKeywordAttribute"/>. To prevent certain terms from
/// being passed to the stemmer <c>KeywordAttribute.IsKeyword()</c> should be set to <c>true</c> in a previous <see cref="Lucene.Analysis.TokenStream"/>.
/// </para>
/// <para>
/// Note: For including the original term as well as the stemmed version, see <c>Lucene.Analysis.Miscellaneous.KeywordRepeatFilterFactory</c>
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class HunspellStemFilter : TokenFilter
{
    private readonly ICharTermAttribute termAtt;
    private readonly IPositionIncrementAttribute posIncAtt;
    private readonly IKeywordAttribute keywordAtt;
    private readonly Stemmer stemmer;
    private IList<CharsRef> buffer;
    private State savedState;
    private readonly bool dedup;
    private readonly bool longestOnly;
    /// <summary>
    /// Create a <see cref="Lucene.Analysis.Hunspell.HunspellStemFilter"/> outputting all possible stems.
    /// </summary>
    /// <seealso cref="HunspellStemFilter(TokenStream, Dictionary, bool)"/>
    public HunspellStemFilter(TokenStream input, Dictionary dictionary) : this(input, dictionary, true)
    {
    }

    /// <summary>
    /// Create a <see cref="Lucene.Analysis.Hunspell.HunspellStemFilter"/> outputting all possible stems.
    /// </summary>
    /// <seealso cref="HunspellStemFilter(TokenStream, Dictionary, bool, bool)"/>
    public HunspellStemFilter(TokenStream input, Dictionary dictionary, bool dedup) : this(input, dictionary, dedup, false)
    {
    }

    /// <summary>
    /// Creates a new HunspellStemFilter that will stem tokens from the given TokenStream using affix
    /// rules in the provided Dictionary
    /// </summary>
    /// <param name = "input">TokenStream whose tokens will be stemmed</param>
    /// <param name = "dictionary">HunspellDictionary containing the affix rules and words that will be used to
    ///     stem the tokens</param>
    /// <param name = "longestOnly">true if only the longest term should be output.</param>
    public HunspellStemFilter(TokenStream input, Dictionary dictionary, bool dedup, bool longestOnly) : base(input)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        posIncAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        keywordAtt = AddAttribute<IKeywordAttribute>(typeof(IKeywordAttribute));

        // don't waste time deduping if longestOnly is set
        this.dedup = dedup && longestOnly == false;
        this.stemmer = new Stemmer(dictionary);
        this.longestOnly = longestOnly;
    }

    public override bool IncrementToken()
    {
        if (buffer != null && !buffer.IsEmpty())
        {
            CharsRef nextStem = buffer.Remove(0);
            RestoreState(savedState);
            posIncAtt.SetPositionIncrement(0);
            termAtt.SetEmpty().Append(nextStem);
            return true;
        }

        if (!input.IncrementToken())
        {
            return false;
        }

        if (keywordAtt.IsKeyword())
        {
            return true;
        }

        buffer = dedup ? stemmer.UniqueStems(termAtt.Buffer, termAtt.Length) : stemmer.Stem(termAtt.Buffer, termAtt.Length);
        if (buffer.IsEmpty())
        {
            // we do not know this word, return it unchanged
            return true;
        }

        if (longestOnly && buffer.Count > 1)
        {
            buffer.Sort(WrapperUtils.Create<CharsRef>((o1, o2) =>
            {
                int cmp = o2.length.CompareTo(o1.length);
                if (cmp == 0)
                {
                    // tie break on text
                    return o2.CompareTo(o1);
                }
                else
                {
                    return cmp;
                }
            }));
        }

        CharsRef stem = buffer.Remove(0);
        termAtt.SetEmpty().Append(stem);
        if (longestOnly)
        {
            buffer.Clear();
        }
        else
        {
            if (!buffer.IsEmpty())
            {
                savedState = CaptureState();
            }
        }

        return true;
    }

    public override void Reset()
    {
        base.Reset();
        buffer = null;
    }
}
