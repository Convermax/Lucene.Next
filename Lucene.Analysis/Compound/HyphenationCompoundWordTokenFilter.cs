using Lucene.Analysis.Compound.Hyphenation;

namespace Lucene.Analysis.Compound;

/// <summary>
/// <para>
/// A <c>Lucene.Analysis.TokenFilter</c> that decomposes compound words found in many
/// Germanic languages.
/// </para>
/// <para>
/// "Donaudampfschiff" becomes Donau, dampf, schiff so that you can find "Donaudampfschiff" even
/// when you only enter "schiff". It uses a hyphenation grammar and a word dictionary to achieve
/// this.
/// </para>
/// </summary>
public class HyphenationCompoundWordTokenFilter : CompoundWordTokenFilterBase
{
    private readonly HyphenationTree hyphenator;
    private readonly bool noSubMatches;
    private readonly bool noOverlappingMatches;
    private readonly bool calcSubMatches;
    /// <summary>
    /// Creates a new <see cref="Lucene.Analysis.Compound.HyphenationCompoundWordTokenFilter"/> instance.
    /// </summary>
    /// <param name="input">the <c>Lucene.Analysis.TokenStream</c> to process</param>
    /// <param name="hyphenator">the hyphenation pattern tree to use for hyphenation</param>
    /// <param name="dictionary">the word dictionary to match against.</param>
    public HyphenationCompoundWordTokenFilter(TokenStream input, HyphenationTree hyphenator, CharArraySet dictionary) : this(input, hyphenator, dictionary, DEFAULT_MIN_WORD_SIZE, DEFAULT_MIN_SUBWORD_SIZE, DEFAULT_MAX_SUBWORD_SIZE, false, false, false)
    {
    }

    /// <summary>
    /// Creates a new <see cref="Lucene.Analysis.Compound.HyphenationCompoundWordTokenFilter"/> instance.
    /// </summary>
    /// <param name="input">the <c>Lucene.Analysis.TokenStream</c> to process</param>
    /// <param name="hyphenator">the hyphenation pattern tree to use for hyphenation</param>
    /// <param name="dictionary">the word dictionary to match against.</param>
    /// <param name="minWordSize">only words longer than this get processed</param>
    /// <param name="minSubwordSize">only subwords longer than this get to the output stream</param>
    /// <param name="maxSubwordSize">only subwords shorter than this get to the output stream</param>
    /// <param name="onlyLongestMatch">Add only the longest matching subword to the stream</param>
    public HyphenationCompoundWordTokenFilter(TokenStream input, HyphenationTree hyphenator, CharArraySet dictionary, int minWordSize, int minSubwordSize, int maxSubwordSize, bool onlyLongestMatch) : this(input, hyphenator, dictionary, minWordSize, minSubwordSize, maxSubwordSize, onlyLongestMatch, false, false)
    {
    }

    /// <summary>
    /// Creates a new <see cref="Lucene.Analysis.Compound.HyphenationCompoundWordTokenFilter"/> instance.
    /// </summary>
    /// <param name="input">the <c>Lucene.Analysis.TokenStream</c> to process</param>
    /// <param name="hyphenator">the hyphenation pattern tree to use for hyphenation</param>
    /// <param name="dictionary">the word dictionary to match against.</param>
    /// <param name="minWordSize">only words longer than this get processed</param>
    /// <param name="minSubwordSize">only subwords longer than this get to the output stream</param>
    /// <param name="maxSubwordSize">only subwords shorter than this get to the output stream</param>
    /// <param name="onlyLongestMatch">Add only the longest matching subword to the stream</param>
    /// <param name="noSubMatches">Excludes subwords that are enclosed by an other token</param>
    /// <param name="noOverlappingMatches">Excludes subwords that overlap with an other subword</param>
    public HyphenationCompoundWordTokenFilter(TokenStream input, HyphenationTree hyphenator, CharArraySet dictionary, int minWordSize, int minSubwordSize, int maxSubwordSize, bool onlyLongestMatch, bool noSubMatches, bool noOverlappingMatches) : base(input, dictionary, minWordSize, minSubwordSize, maxSubwordSize, onlyLongestMatch)
    {
        this.hyphenator = Objects.RequireNonNull(hyphenator, "hyphenator");
        this.noSubMatches = noSubMatches;
        this.noOverlappingMatches = noOverlappingMatches;
        this.calcSubMatches = !onlyLongestMatch && !noSubMatches && !noOverlappingMatches;
    }

    /// <summary>
    /// <para>
    /// Create a HyphenationCompoundWordTokenFilter with no dictionary.
    /// </para>
    /// <para>
    /// Calls <see cref="HyphenationCompoundWordTokenFilter(TokenStream, HyphenationTree, CharArraySet, int, int, int, bool)">HyphenationCompoundWordTokenFilter(matchVersion, input, hyphenator, null, minWordSize, minSubwordSize, maxSubwordSize</see>
    /// </para>
    /// </summary>
    public HyphenationCompoundWordTokenFilter(TokenStream input, HyphenationTree hyphenator, int minWordSize, int minSubwordSize, int maxSubwordSize) : this(input, hyphenator, null, minWordSize, minSubwordSize, maxSubwordSize, false)
    {
    }

    /// <summary>
    /// <para>
    /// Create a HyphenationCompoundWordTokenFilter with no dictionary.
    /// </para>
    /// <para>
    /// Calls <see cref="HyphenationCompoundWordTokenFilter(TokenStream, HyphenationTree, int, int, int)">HyphenationCompoundWordTokenFilter(matchVersion, input, hyphenator, DEFAULT_MIN_WORD_SIZE, DEFAULT_MIN_SUBWORD_SIZE, DEFAULT_MAX_SUBWORD_SIZE</see>
    /// </para>
    /// </summary>
    public HyphenationCompoundWordTokenFilter(TokenStream input, HyphenationTree hyphenator) : this(input, hyphenator, DEFAULT_MIN_WORD_SIZE, DEFAULT_MIN_SUBWORD_SIZE, DEFAULT_MAX_SUBWORD_SIZE)
    {
    }

    /// <summary>
    /// Create a hyphenator tree
    /// </summary>
    /// <param name="hyphenationFilename">the filename of the XML grammar to load</param>
    /// <returns>An object representing the hyphenation patterns</returns>
    /// <exception cref="IOException">If there is a low-level I/O error.</exception>
    public static HyphenationTree GetHyphenationTree(string hyphenationFilename)
    {
        return GetHyphenationTree(new InputSource(hyphenationFilename));
    }

    /// <summary>
    /// Create a hyphenator tree
    /// </summary>
    /// <param name="hyphenationSource">the InputSource pointing to the XML grammar</param>
    /// <returns>An object representing the hyphenation patterns</returns>
    /// <exception cref="IOException">If there is a low-level I/O error.</exception>
    public static HyphenationTree GetHyphenationTree(InputSource hyphenationSource)
    {
        HyphenationTree tree = new HyphenationTree();
        tree.LoadPatterns(hyphenationSource);
        return tree;
    }

    protected override void Decompose()
    {
        // if the token is in the dictionary and we are not interested in subMatches
        // we can skip decomposing this token (see testNoSubAndTokenInDictionary unit test)
        // NOTE:
        // we check against token and the token that is one character
        // shorter to avoid problems with genitive 's characters and other binding characters
        if (dictionary != null && !this.calcSubMatches && (dictionary.Contains(termAtt.Buffer, 0, termAtt.Length) || termAtt.Length > 1 && dictionary.Contains(termAtt.Buffer, 0, termAtt.Length - 1)))
        {
            // the whole token is in the dictionary - do not decompose
            return;
        }

        // get the hyphenation points
        Lucene.Analysis.Compound.Hyphenation.Hyphenation hyphens = hyphenator.Hyphenate(termAtt.Buffer, 0, termAtt.Length, 1, 1);
        // No hyphen points found -> exit
        if (hyphens == null)
        {
            return;
        }

        int maxSubwordSize = Math.Min(this.maxSubwordSize, termAtt.Length - 1);
        // hyp of the longest token added (for noSub)
        int consumed = -1;
        int[] hyp = hyphens.GetHyphenationPoints();
        for (int i = 0; i < hyp.Length; ++i)
        {
            if (noOverlappingMatches)
            {
                // if we do not want overlapping subwords
                // skip over consumed hyp
                i = Math.Max(i, consumed);
            }

            int start = hyp[i];
            int until = noSubMatches ? Math.Max(consumed, i) : i;
            for (int j = hyp.Length - 1; j > until; j--)
            {
                int partLength = hyp[j] - start;
                // if the part is longer than maxSubwordSize we
                // are done with this round
                if (partLength > maxSubwordSize)
                {
                    continue;
                }

                // we only put subwords to the token stream
                // that are longer than minPartSize
                if (partLength < this.minSubwordSize)
                {
                    // BOGUS/BROKEN/FUNKY/WACKO: somehow we have negative 'parts' according to the
                    // calculation above, and we rely upon minSubwordSize being >=0 to filter them out...
                    break;
                }

                // check the dictionary
                if (dictionary == null || dictionary.Contains(termAtt.Buffer, start, partLength))
                {
                    tokens.Add(new CompoundToken(this, start, partLength));
                    // mark the current hyp as consumed
                    consumed = j;
                    if (!calcSubMatches)
                    {
                        // do not search for shorter matches
                        break;
                    }
                }
                else if (dictionary.Contains(termAtt.Buffer, start, partLength - 1))
                {
                    // check the dictionary again with a word that is one character
                    // shorter to avoid problems with genitive 's characters and
                    // other binding characters
                    tokens.Add(new CompoundToken(this, start, partLength - 1));
                    // mark the current hyp as consumed
                    consumed = j;
                    if (!calcSubMatches)
                    {
                        // do not search for shorter matches
                        break;
                    }
                } // else dictionary is present but does not contain the part
            }
        }
    }
}
