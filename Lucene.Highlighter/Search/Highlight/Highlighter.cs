using System.Text;
using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Search.Highlight;

/// <summary>
/// <para>
/// Marks up highlighted terms found in the best sections of text, using configurable <see cref="IFragmenter"/>, <see cref="IScorer"/>, <see cref="IFormatter"/>, <see cref="IEncoder"/> and tokenizers.
/// </para>
/// <para>
/// This is Lucene's original Highlighter; there are others.
/// </para>
/// </summary>
public class Highlighter
{
    public static readonly int DefaultMaxCharsToAnalyze = 50 * 1024;

    private IFormatter formatter;
    private IEncoder encoder;
    private IScorer fragmentScorer;
    private int maxDocCharsToAnalyze = DefaultMaxCharsToAnalyze;
    private IFragmenter textFragmenter = new SimpleFragmenter();

    public Highlighter(IScorer fragmentScorer) : this(new SimpleHTMLFormatter(), fragmentScorer)
    {
    }

    public Highlighter(IFormatter formatter, IScorer fragmentScorer) : this(formatter, new DefaultEncoder(), fragmentScorer)
    {
    }

    public Highlighter(IFormatter formatter, IEncoder encoder, IScorer fragmentScorer)
    {
        EnsureArgumentNotNull(formatter, "'formatter' must not be null");
        EnsureArgumentNotNull(encoder, "'encoder' must not be null");
        EnsureArgumentNotNull(fragmentScorer, "'fragmentScorer' must not be null");

        this.formatter = formatter;
        this.encoder = encoder;
        this.fragmentScorer = fragmentScorer;
    }

    /// <summary>
    /// Highlights chosen terms in a text, extracting the most relevant section. This is a convenience
    /// method that calls <see cref="GetBestFragment(TokenStream, string)"/>
    /// </summary>
    /// <param name="analyzer">the analyzer that will be used to split <c>text</c> into chunks</param>
    /// <param name="text">text to highlight terms in</param>
    /// <param name="fieldName">Name of field used to influence analyzer's tokenization policy</param>
    /// <returns>highlighted text fragment or null if no terms found</returns>
    /// <exception cref="InvalidTokenOffsetsException">thrown if any token's endOffset exceeds the provided
    ///     text's length</exception>
    public string GetBestFragment(Analyzer analyzer, string fieldName, string text)
    {
        TokenStream tokenStream = analyzer.GetTokenStream(fieldName, text);
        return GetBestFragment(tokenStream, text);
    }

    /// <summary>
    /// Highlights chosen terms in a text, extracting the most relevant section. The document text is
    /// analysed in chunks to record hit statistics across the document. After accumulating stats, the
    /// fragment with the highest score is returned
    /// </summary>
    /// <param name="tokenStream">a stream of tokens identified in the text parameter, including offset
    ///     information. This is typically produced by an analyzer re-parsing a document's text. Some
    ///     work may be done on retrieving TokenStreams more efficiently by adding support for storing
    ///     original text position data in the Lucene index but this support is not currently available
    ///     (as of Lucene 1.4 rc2).</param>
    /// <param name="text">text to highlight terms in</param>
    /// <returns>highlighted text fragment or null if no terms found</returns>
    /// <exception cref="InvalidTokenOffsetsException">thrown if any token's endOffset exceeds the provided
    ///     text's length</exception>
    public string GetBestFragment(TokenStream tokenStream, string text)
    {
        string[] results = GetBestFragments(tokenStream, text, 1);
        if (results.Length > 0)
        {
            return results[0];
        }

        return null;
    }

    /// <summary>
    /// Highlights chosen terms in a text, extracting the most relevant sections. This is a convenience
    /// method that calls <see cref="GetBestFragments(TokenStream, string, int)"/>
    /// </summary>
    /// <param name="analyzer">the analyzer that will be used to split <c>text</c> into chunks</param>
    /// <param name="fieldName">the name of the field being highlighted (used by analyzer)</param>
    /// <param name="text">text to highlight terms in</param>
    /// <param name="maxNumFragments">the maximum number of fragments.</param>
    /// <returns>highlighted text fragments (between 0 and maxNumFragments number of fragments)</returns>
    /// <exception cref="InvalidTokenOffsetsException">thrown if any token's endOffset exceeds the provided
    ///     text's length</exception>
    public string[] GetBestFragments(Analyzer analyzer, string fieldName, string text, int maxNumFragments)
    {
        TokenStream tokenStream = analyzer.GetTokenStream(fieldName, text);
        return GetBestFragments(tokenStream, text, maxNumFragments);
    }

    /// <summary>
    /// Highlights chosen terms in a text, extracting the most relevant sections. The document text is
    /// analysed in chunks to record hit statistics across the document. After accumulating stats, the
    /// fragments with the highest scores are returned as an array of strings in order of score
    /// (contiguous fragments are merged into one in their original order to improve readability)
    /// </summary>
    /// <param name="text">text to highlight terms in</param>
    /// <param name="maxNumFragments">the maximum number of fragments.</param>
    /// <returns>highlighted text fragments (between 0 and maxNumFragments number of fragments)</returns>
    /// <exception cref="InvalidTokenOffsetsException">thrown if any token's endOffset exceeds the provided
    ///     text's length</exception>
    public string[] GetBestFragments(TokenStream tokenStream, string text, int maxNumFragments)
    {
        maxNumFragments = Math.Max(1, maxNumFragments); // sanity check

        TextFragment[] frag = GetBestTextFragments(tokenStream, text, true, maxNumFragments);

        // Get text
        List<string> fragTexts = new List<string>();
        for (int i = 0; i < frag.Length; i++)
        {
            if ((frag[i] != null) && (frag[i].Score > 0))
            {
                fragTexts.Add(frag[i].ToString());
            }
        }

        return fragTexts.ToArray();
    }

    /// <summary>
    /// Low level api to get the most relevant (formatted) sections of the document. This method has
    /// been made public to allow visibility of score information held in TextFragment objects. Thanks
    /// to Jason Calabrese for help in redefining the interface.
    /// </summary>
    /// <exception cref="IOException">If there is a low-level I/O error</exception>
    /// <exception cref="InvalidTokenOffsetsException">thrown if any token's endOffset exceeds the provided
    ///     text's length</exception>
    public TextFragment[] GetBestTextFragments(TokenStream tokenStream, string text, bool mergeContiguousFragments, int maxNumFragments)
    {
        List<TextFragment> docFrags = new List<TextFragment>();
        StringBuilder newText = new StringBuilder();

        ICharTermAttribute termAtt = tokenStream.AddAttribute<ICharTermAttribute>();
        IOffsetAttribute offsetAtt = tokenStream.AddAttribute<IOffsetAttribute>();
        TextFragment currentFrag = new TextFragment(newText, newText.Length, docFrags.Count);

        if (fragmentScorer is QueryScorer qs)
        {
            qs.SetMaxDocCharsToAnalyze(maxDocCharsToAnalyze);
        }

        TokenStream newStream = fragmentScorer.Init(tokenStream);
        if (newStream != null)
        {
            tokenStream = newStream;
        }

        fragmentScorer.StartFragment(currentFrag);
        docFrags.Add(currentFrag);

        PriorityQueue<TextFragment> fragQueue = PriorityQueue<TextFragment>.UsingComparator(maxNumFragments, Comparer<TextFragment>.Create((a, b) =>
        {
            int cmp = FloatUtils.Compare(a.Score, b.Score);
            return cmp != 0 ? cmp : b.FragNum.CompareTo(a.FragNum);
        }));

        try
        {
            string tokenText;
            int startOffset;
            int endOffset;
            int lastEndOffset = 0;
            textFragmenter.Start(text, tokenStream);

            TokenGroup tokenGroup = new TokenGroup(tokenStream);

            tokenStream.Reset();
            for (bool next = tokenStream.IncrementToken(); next && (offsetAtt.StartOffset < maxDocCharsToAnalyze); next = tokenStream.IncrementToken())
            {
                if ((offsetAtt.EndOffset > text.Length) || (offsetAtt.StartOffset > text.Length))
                {
                    throw new InvalidTokenOffsetsException("Token " + termAtt.ToString() + " exceeds length of provided text sized " + text.Length);
                }

                if ((tokenGroup.NumTokens > 0) && (tokenGroup.IsDistinct))
                {
                    // the current token is distinct from previous tokens -
                    // markup the cached token group info
                    startOffset = tokenGroup.StartOffset;
                    endOffset = tokenGroup.EndOffset;
                    tokenText = text.SubstringFromTo(startOffset, endOffset);
                    string markedUpText = formatter.HighlightTerm(encoder.EncodeText(tokenText), tokenGroup);
                    // store any whitespace etc from between this and last group
                    if (startOffset > lastEndOffset)
                        newText.Append(encoder.EncodeText(text.SubstringFromTo(lastEndOffset, startOffset)));
                    newText.Append(markedUpText);
                    lastEndOffset = Math.Max(endOffset, lastEndOffset);
                    tokenGroup.Clear();

                    // check if current token marks the start of a new fragment
                    if (textFragmenter.IsNewFragment)
                    {
                        currentFrag.Score = fragmentScorer.FragmentScore;
                        // record stats for a new fragment
                        currentFrag.textEndPos = newText.Length;
                        currentFrag = new TextFragment(newText, newText.Length, docFrags.Count);
                        fragmentScorer.StartFragment(currentFrag);
                        docFrags.Add(currentFrag);
                    }
                }

                tokenGroup.AddToken(fragmentScorer.TokenScore);

                //        if(lastEndOffset>maxDocBytesToAnalyze)
                //        {
                //          break;
                //        }
            }

            currentFrag.Score = fragmentScorer.FragmentScore;

            if (tokenGroup.NumTokens > 0)
            {
                // flush the accumulated text (same code as in above loop)
                startOffset = tokenGroup.StartOffset;
                endOffset = tokenGroup.EndOffset;
                tokenText = text.SubstringFromTo(startOffset, endOffset);
                string markedUpText = formatter.HighlightTerm(encoder.EncodeText(tokenText), tokenGroup);
                // store any whitespace etc from between this and last group
                if (startOffset > lastEndOffset)
                    newText.Append(encoder.EncodeText(text.SubstringFromTo(lastEndOffset, startOffset)));
                newText.Append(markedUpText);
                lastEndOffset = Math.Max(lastEndOffset, endOffset);
            }

            // Test what remains of the original text beyond the point where we stopped analyzing
            if ( /* if there is text beyond the last token considered.. */ (lastEndOffset < text.Length) && /* and that text is not too large... */ (text.Length <= maxDocCharsToAnalyze))
            {
                // append it to the last fragment
                newText.Append(encoder.EncodeText(text.Substring(lastEndOffset)));
            }

            currentFrag.textEndPos = newText.Length;

            // sort the most relevant sections of the text
            for (IEnumerator<TextFragment> i = docFrags.GetEnumerator(); i.MoveNext();)
            {
                currentFrag = i.Current;

                // If you are running with a version of Lucene before 11th Sept 03
                // you do not have PriorityQueue.insert() - so uncomment the code below
                /*
                if (currentFrag.getScore() >= minScore)
                {
                fragQueue.put(currentFrag);
                if (fragQueue.size() > maxNumFragments)
                { // if hit queue overfull
                fragQueue.pop(); // remove lowest in hit queue
                minScore = ((TextFragment) fragQueue.top()).getScore(); // reset minScore
                }


                }
                */
                // The above code caused a problem as a result of Christoph Goller's 11th Sept 03
                // fix to PriorityQueue. The correct method to use here is the new "insert" method
                // USE ABOVE CODE IF THIS DOES NOT COMPILE!
                fragQueue.InsertWithOverflow(currentFrag);
            }

            // return the most relevant fragments
            TextFragment[] frag = fragQueue.DrainToArrayHighestFirst(n => new TextFragment[n]);

            // merge any contiguous fragments to improve readability
            if (mergeContiguousFragments)
            {
                MergeContiguousFragments(frag);
                List<TextFragment> fragTexts = new List<TextFragment>();
                for (int i = 0; i < frag.Length; i++)
                {
                    if ((frag[i] != null) && (frag[i].Score > 0))
                    {
                        fragTexts.Add(frag[i]);
                    }
                }

                frag = fragTexts.ToArray();
            }

            return frag;
        }
        finally
        {
            if (tokenStream != null)
            {
                try
                {
                    tokenStream.End();
                    tokenStream.Dispose();
                }
                catch (Exception)
                {
                }
            }
        }
    }

    /// <summary>
    /// Improves readability of a score-sorted list of TextFragments by merging any fragments that were
    /// contiguous in the original text into one larger fragment with the correct order. This will
    /// leave a "null" in the array entry for the lesser scored fragment.
    /// </summary>
    /// <param name="frag">An array of document fragments in descending score</param>
    private void MergeContiguousFragments(TextFragment[] frag)
    {
        bool mergingStillBeingDone;
        if (frag.Length > 1)
            do
            {
                mergingStillBeingDone = false; // initialise loop control flag
                                               // for each fragment, scan other frags looking for contiguous blocks
                for (int i = 0; i < frag.Length; i++)
                {
                    if (frag[i] == null)
                    {
                        continue;
                    }
                    // merge any contiguous blocks
                    for (int x = 0; x < frag.Length; x++)
                    {
                        if (frag[x] == null)
                        {
                            continue;
                        }

                        if (frag[i] == null)
                        {
                            break;
                        }

                        TextFragment frag1 = null;
                        TextFragment frag2 = null;
                        int frag1Num = 0;
                        int frag2Num = 0;
                        int bestScoringFragNum;
                        int worstScoringFragNum;
                        // if blocks are contiguous....
                        if (frag[i].Follows(frag[x]))
                        {
                            frag1 = frag[x];
                            frag1Num = x;
                            frag2 = frag[i];
                            frag2Num = i;
                        }
                        else if (frag[x].Follows(frag[i]))
                        {
                            frag1 = frag[i];
                            frag1Num = i;
                            frag2 = frag[x];
                            frag2Num = x;
                        }
                        // merging required..
                        if (frag1 != null)
                        {
                            if (frag1.Score > frag2.Score)
                            {
                                bestScoringFragNum = frag1Num;
                                worstScoringFragNum = frag2Num;
                            }
                            else
                            {
                                bestScoringFragNum = frag2Num;
                                worstScoringFragNum = frag1Num;
                            }

                            frag1.Merge(frag2);
                            frag[worstScoringFragNum] = null;
                            mergingStillBeingDone = true;
                            frag[bestScoringFragNum] = frag1;
                        }
                    }
                }
            }
            while (mergingStillBeingDone);
    }

    /// <summary>
    /// Highlights terms in the text , extracting the most relevant sections and concatenating the
    /// chosen fragments with a separator (typically "..."). The document text is analysed in chunks to
    /// record hit statistics across the document. After accumulating stats, the fragments with the
    /// highest scores are returned in order as "separator" delimited strings.
    /// </summary>
    /// <param name="text">text to highlight terms in</param>
    /// <param name="maxNumFragments">the maximum number of fragments.</param>
    /// <param name="separator">the separator used to intersperse the document fragments (typically "...")</param>
    /// <returns>highlighted text</returns>
    /// <exception cref="InvalidTokenOffsetsException">thrown if any token's endOffset exceeds the provided
    ///     text's length</exception>
    public string GetBestFragments(TokenStream tokenStream, string text, int maxNumFragments, string separator)
    {
        string[] sections = GetBestFragments(tokenStream, text, maxNumFragments);
        StringBuilder result = new StringBuilder();
        for (int i = 0; i < sections.Length; i++)
        {
            if (i > 0)
            {
                result.Append(separator);
            }

            result.Append(sections[i]);
        }

        return result.ToString();
    }

    public virtual int MaxDocCharsToAnalyze
    {
        get => maxDocCharsToAnalyze;
        set => this.maxDocCharsToAnalyze = value;
    }

    public virtual IFragmenter TextFragmenter
    {
        get => textFragmenter;
        set => textFragmenter = Objects.RequireNonNull(value);
    }

    /// <returns>Object used to score each text fragment</returns>
    public virtual IScorer FragmentScorer
    {
        get => fragmentScorer;
        set => fragmentScorer = Objects.RequireNonNull(value);
    }

    public virtual IEncoder GetEncoder()
    {
        return encoder;
    }

    public virtual void SetEncoder(IEncoder encoder)
    {
        this.encoder = Objects.RequireNonNull(encoder);
    }

    /// <summary>
    /// Throws an IllegalArgumentException with the provided message if 'argument' is null.
    /// </summary>
    /// <param name="argument">the argument to be null-checked</param>
    /// <param name="message">the message of the exception thrown if argument == null</param>
    private static void EnsureArgumentNotNull(object argument, string message)
    {
        if (argument == null)
        {
            throw new ArgumentException(message);
        }
    }
}
