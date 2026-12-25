using System.Text;
using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Splits words into subwords and performs optional transformations on subword groups. Words are
/// split into subwords with the following rules:
///
/// <list type="bullet">
/// <item><description>split on intra-word delimiters (by default, all non alpha-numeric characters): <c>"Wi-Fi"</c> &#8594; <c>"Wi", "Fi"</c></description></item>
/// <item><description>split on case transitions: <c>"PowerShot"</c> &#8594; <c>"Power", "Shot"</c></description></item>
/// <item><description>split on letter-number transitions: <c>"SD500"</c> &#8594; <c>"SD", "500"</c></description></item>
/// <item><description>leading and trailing intra-word delimiters on each subword are ignored: <c>"//hello---there, 'dude'"</c> &#8594; <c>"hello", "there", "dude"</c></description></item>
/// <item><description>trailing "'s" are removed for each subword: <c>"O'Neil's"</c> &#8594; <c>"O", "Neil"</c>
///       <list type="bullet">
/// <item><description>Note: this step isn't performed in a separate filter because of possible subword
///             combinations.</description></item>
/// </list></description></item>
/// </list>
///
/// The <b>GENERATE...</b> options affect how incoming tokens are broken into parts, and the various
/// <b>CATENATE_...</b> parameters affect how those parts are combined.
///
/// <list type="bullet">
/// <item><description>If no CATENATE option is set, then no subword combinations are generated: <c>"PowerShot"</c> &#8594; <c>0:"Power", 1:"Shot"</c> (0 and 1 are the token positions)</description></item>
/// <item><description>CATENATE_WORDS means that in addition to the subwords, maximum runs of non-numeric subwords
///       are catenated and produced at the same position of the last subword in the run:
///       <list type="bullet">
/// <item><description><c>"PowerShot"</c> &#8594; <c>0:"Power", 1:"Shot" 1:"PowerShot"</c></description></item>
/// <item><description><c>"A's+B's&amp;C's"</c> &gt; <c>0:"A", 1:"B", 2:"C", 2:"ABC"</c></description></item>
/// <item><description><c>"Super-Duper-XL500-42-AutoCoder!"</c> &#8594; <c>0:"Super", 1:"Duper", 2:"XL", 2:"SuperDuperXL", 3:"500" 4:"42", 5:"Auto", 6:"Coder", 6:"AutoCoder"</c></description></item>
/// </list></description></item>
/// <item><description>CATENATE_NUMBERS works like CATENATE_WORDS, but for adjacent digit sequences.</description></item>
/// <item><description>CATENATE_ALL smushes together all the token parts without distinguishing numbers and words.</description></item>
/// </list>
///
/// One use for <see cref="WordDelimiterFilter"/> is to help match words with different subword delimiters.
/// For example, if the source text contained "wi-fi" one may want "wifi" "WiFi" "wi-fi" "wi+fi"
/// queries to all match. One way of doing so is to specify CATENATE options in the analyzer used for
/// indexing, and not in the analyzer used for querying. Given that the current <see cref="Lucene.Analysis.Standard.StandardTokenizer"/> immediately removes many intra-word delimiters, it is recommended that this
/// filter be used after a tokenizer that does not do this (such as <see cref="Lucene.Analysis.Core.WhitespaceTokenizer"/>).
/// </summary>
/// <remarks>Deprecated: Use <see cref="WordDelimiterGraphFilter"/> instead: it produces a correct token graph so
///     that e.g. <see cref="Lucene.Search.PhraseQuery"/> works correctly when it's used in the search time analyzer.</remarks>
[Obsolete("Obsolete")]
public sealed class WordDelimiterFilter : TokenFilter
{
    public const byte LOWER = 0x01;
    public const byte UPPER = 0x02;
    public const byte DIGIT = 0x04;
    public const byte SUBWORD_DELIM = 0x08;
    // combinations: for testing, not for setting bits
    public const byte ALPHA = 0x03;
    public const byte ALPHANUM = 0x07;
    /// <summary>
    /// <para>
    /// Causes parts of words to be generated:
    /// </para>
    /// <para>
    /// "PowerShot" =&gt; "Power" "Shot"
    /// </para>
    /// </summary>
    public static readonly int GENERATE_WORD_PARTS = 1;
    /// <summary>
    /// <para>
    /// Causes number subwords to be generated:
    /// </para>
    /// <para>
    /// "500-42" =&gt; "500" "42"
    /// </para>
    /// </summary>
    public static readonly int GENERATE_NUMBER_PARTS = 2;
    /// <summary>
    /// <para>
    /// Causes maximum runs of word parts to be catenated:
    /// </para>
    /// <para>
    /// "wi-fi" =&gt; "wifi"
    /// </para>
    /// </summary>
    public static readonly int CATENATE_WORDS = 4;
    /// <summary>
    /// <para>
    /// Causes maximum runs of word parts to be catenated:
    /// </para>
    /// <para>
    /// "500-42" =&gt; "50042"
    /// </para>
    /// </summary>
    public static readonly int CATENATE_NUMBERS = 8;
    /// <summary>
    /// <para>
    /// Causes all subword parts to be catenated:
    /// </para>
    /// <para>
    /// "wi-fi-4000" =&gt; "wifi4000"
    /// </para>
    /// </summary>
    public static readonly int CATENATE_ALL = 16;
    /// <summary>
    /// <para>
    /// Causes original words are preserved and added to the subword list (Defaults to false)
    /// </para>
    /// <para>
    /// "500-42" =&gt; "500" "42" "500-42"
    /// </para>
    /// </summary>
    public static readonly int PRESERVE_ORIGINAL = 32;
    /// <summary>
    /// If not set, causes case changes to be ignored (subwords will only be generated given
    /// SUBWORD_DELIM tokens)
    /// </summary>
    public static readonly int SPLIT_ON_CASE_CHANGE = 64;
    /// <summary>
    /// If not set, causes numeric changes to be ignored (subwords will only be generated given
    /// SUBWORD_DELIM tokens).
    /// </summary>
    public static readonly int SPLIT_ON_NUMERICS = 128;
    /// <summary>
    /// <para>
    /// Causes trailing "'s" to be removed for each subword
    /// </para>
    /// <para>
    /// "O'Neil's" =&gt; "O", "Neil"
    /// </para>
    /// </summary>
    public static readonly int STEM_ENGLISH_POSSESSIVE = 256;
    /// <summary>
    /// Suppresses processing terms with <c>KeywordAttribute.IsKeyword()</c>=true.
    /// </summary>
    public static readonly int IGNORE_KEYWORDS = 512;
    /// <summary>
    /// If not null is the set of tokens to protect from being delimited
    /// </summary>
    internal readonly CharArraySet protWords;
    private readonly int flags;
    private readonly ICharTermAttribute termAttribute;
    private readonly IKeywordAttribute keywordAttribute;
    private readonly IOffsetAttribute offsetAttribute;
    private readonly IPositionIncrementAttribute posIncAttribute;
    private readonly ITypeAttribute typeAttribute;
    // used for iterating word delimiter breaks
    private readonly WordDelimiterIterator iterator;
    // used for concatenating runs of similar typed subwords (word,number)
    private readonly WordDelimiterConcatenation concat;
    // number of subwords last output by concat.
    private int lastConcatCount = 0;
    // used for catenate all
    private readonly WordDelimiterConcatenation concatAll;
    // used for accumulating position increment gaps
    private int accumPosInc = 0;
    private char[] savedBuffer = new char[1024];
    private int savedStartOffset;
    private int savedEndOffset;
    private string savedType;
    private bool hasSavedState = false;
    // if length by start + end offsets doesn't match the term text then assume
    // this is a synonym and don't adjust the offsets.
    private bool hasIllegalOffsets = false;
    // for a run of the same subword type within a word, have we output anything?
    private bool hasOutputToken = false;
    // when preserve original is on, have we output any token following it?
    // this token must have posInc=0!
    private bool hasOutputFollowingOriginal = false;
    /// <summary>
    /// Creates a new WordDelimiterFilter
    /// </summary>
    /// <param name = "in">TokenStream to be filtered</param>
    /// <param name = "charTypeTable">table containing character types</param>
    /// <param name = "configurationFlags">Flags configuring the filter</param>
    /// <param name = "protWords">If not null is the set of tokens to protect from being delimited</param>
    public WordDelimiterFilter(TokenStream @in, byte[] charTypeTable, int configurationFlags, CharArraySet protWords) : base(@in)
    {
        concat = new WordDelimiterConcatenation(this);
        concatAll = new WordDelimiterConcatenation(this);
        termAttribute = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        keywordAttribute = AddAttribute<IKeywordAttribute>(typeof(IKeywordAttribute));
        offsetAttribute = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
        posIncAttribute = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        typeAttribute = AddAttribute<ITypeAttribute>(typeof(ITypeAttribute));
        this.flags = configurationFlags;
        this.protWords = protWords;
        this.iterator = new WordDelimiterIterator(charTypeTable, Has(SPLIT_ON_CASE_CHANGE), Has(SPLIT_ON_NUMERICS), Has(STEM_ENGLISH_POSSESSIVE));
        sorter = new OffsetSorter(this);
    }

    /// <summary>
    /// Creates a new WordDelimiterFilter using <see cref="WordDelimiterIterator.DEFAULT_WORD_DELIM_TABLE"/>
    /// as its charTypeTable
    /// </summary>
    /// <param name="in">TokenStream to be filtered</param>
    /// <param name="configurationFlags">Flags configuring the filter</param>
    /// <param name="protWords">If not null is the set of tokens to protect from being delimited</param>
    public WordDelimiterFilter(TokenStream @in, int configurationFlags, CharArraySet protWords) : this(@in, WordDelimiterIterator.DEFAULT_WORD_DELIM_TABLE, configurationFlags, protWords)
    {
    }

    public override bool IncrementToken()
    {
        while (true)
        {
            if (!hasSavedState)
            {
                // process a new input word
                if (!input.IncrementToken())
                {
                    return false;
                }

                if (Has(IGNORE_KEYWORDS) && keywordAttribute.IsKeyword())
                {
                    return true;
                }

                int termLength = termAttribute.Length;
                char[] termBuffer = termAttribute.Buffer;
                accumPosInc += posIncAttribute.GetPositionIncrement();
                iterator.SetText(termBuffer, termLength);
                iterator.Next();
                // word of no delimiters, or protected word: just return it
                if ((iterator.current == 0 && iterator.end == termLength) || (protWords != null && protWords.Contains(termBuffer, 0, termLength)))
                {
                    posIncAttribute.SetPositionIncrement(accumPosInc);
                    accumPosInc = 0;
                    first = false;
                    return true;
                }

                // word of simply delimiters
                if (iterator.end == WordDelimiterIterator.DONE && !Has(PRESERVE_ORIGINAL))
                {
                    // if the posInc is 1, simply ignore it in the accumulation
                    // TODO: proper hole adjustment (FilteringTokenFilter-like) instead of this previous
                    // logic!
                    if (posIncAttribute.GetPositionIncrement() == 1 && !first)
                    {
                        accumPosInc--;
                    }

                    continue;
                }

                SaveState();
                hasOutputToken = false;
                hasOutputFollowingOriginal = !Has(PRESERVE_ORIGINAL);
                lastConcatCount = 0;
                if (Has(PRESERVE_ORIGINAL))
                {
                    posIncAttribute.SetPositionIncrement(accumPosInc);
                    accumPosInc = 0;
                    first = false;
                    return true;
                }
            }

            // at the end of the string, output any concatenations
            if (iterator.end == WordDelimiterIterator.DONE)
            {
                if (!concat.IsEmpty())
                {
                    if (FlushConcatenation(concat))
                    {
                        Buffer();
                        continue;
                    }
                }

                if (!concatAll.IsEmpty())
                {
                    // only if we haven't output this same combo above!
                    if (concatAll.subwordCount > lastConcatCount)
                    {
                        concatAll.WriteAndClear();
                        Buffer();
                        continue;
                    }

                    concatAll.Clear();
                }

                if (bufferedPos < bufferedLen)
                {
                    if (bufferedPos == 0)
                    {
                        sorter.Sort(0, bufferedLen);
                    }

                    ClearAttributes();
                    RestoreState(buffered[bufferedPos++]);
                    if (first && posIncAttribute.GetPositionIncrement() == 0)
                    {
                        // can easily happen with strange combinations (e.g. not outputting numbers, but
                        // concat-all)
                        posIncAttribute.SetPositionIncrement(1);
                    }

                    first = false;
                    return true;
                }

                // no saved concatenations, on to the next input word
                bufferedPos = bufferedLen = 0;
                hasSavedState = false;
                continue;
            }

            // word surrounded by delimiters: always output
            if (iterator.IsSingleWord())
            {
                GeneratePart(true);
                iterator.Next();
                first = false;
                return true;
            }

            int wordType = iterator.Type();
            // do we already have queued up incompatible concatenations?
            if (!concat.IsEmpty() && (concat.type & wordType) == 0)
            {
                if (FlushConcatenation(concat))
                {
                    hasOutputToken = false;
                    Buffer();
                    continue;
                }

                hasOutputToken = false;
            }

            // add subwords depending upon options
            if (ShouldConcatenate(wordType))
            {
                if (concat.IsEmpty())
                {
                    concat.type = wordType;
                }

                Concatenate(concat);
            }

            // add all subwords (catenateAll)
            if (Has(CATENATE_ALL))
            {
                Concatenate(concatAll);
            }

            // if we should output the word or number part
            if (ShouldGenerateParts(wordType))
            {
                GeneratePart(false);
                Buffer();
            }

            iterator.Next();
        }
    }

    public override void Reset()
    {
        base.Reset();
        hasSavedState = false;
        concat.Clear();
        concatAll.Clear();
        accumPosInc = bufferedPos = bufferedLen = 0;
        first = true;
    }

    private AttributeSource.State[] buffered = new AttributeSource.State[8];
    private int[] startOff = new int[8];
    private int[] posInc = new int[8];
    private int bufferedLen = 0;
    private int bufferedPos = 0;
    private bool first;
    internal class OffsetSorter : InPlaceMergeSorter
    {
        protected override int Compare(int i, int j)
        {
            int cmp = this.pclass.startOff[i].CompareTo(this.pclass.startOff[j]);
            if (cmp == 0)
            {
                cmp = this.pclass.posInc[j].CompareTo(this.pclass.posInc[i]);
            }

            return cmp;
        }

        protected override void Swap(int i, int j)
        {
            AttributeSource.State tmp = this.pclass.buffered[i];
            this.pclass.buffered[i] = this.pclass.buffered[j];
            this.pclass.buffered[j] = tmp;
            int tmp2 = this.pclass.startOff[i];
            this.pclass.startOff[i] = this.pclass.startOff[j];
            this.pclass.startOff[j] = tmp2;
            tmp2 = this.pclass.posInc[i];
            this.pclass.posInc[i] = this.pclass.posInc[j];
            this.pclass.posInc[j] = tmp2;
        }

        private readonly WordDelimiterFilter pclass;
        public OffsetSorter(WordDelimiterFilter pclass)
        {
            this.pclass = pclass;
        }
    }

    internal readonly OffsetSorter sorter;
    private void Buffer()
    {
        if (bufferedLen == buffered.Length)
        {
            int newSize = ArrayUtil.Oversize(bufferedLen + 1, 8);
            buffered = ArrayUtil.GrowExact(buffered, newSize);
            startOff = ArrayUtil.GrowExact(startOff, newSize);
            posInc = ArrayUtil.GrowExact(posInc, newSize);
        }

        startOff[bufferedLen] = offsetAttribute.StartOffset();
        posInc[bufferedLen] = posIncAttribute.GetPositionIncrement();
        buffered[bufferedLen] = CaptureState();
        bufferedLen++;
    }

    /// <summary>
    /// Saves the existing attribute states
    /// </summary>
    private void SaveState()
    {
        // otherwise, we have delimiters, save state
        savedStartOffset = offsetAttribute.StartOffset();
        savedEndOffset = offsetAttribute.EndOffset();
        // if length by start + end offsets doesn't match the term text then assume this is a synonym
        // and don't adjust the offsets.
        hasIllegalOffsets = savedEndOffset - savedStartOffset != termAttribute.Length;
        savedType = typeAttribute.Type();
        if (savedBuffer.Length < termAttribute.Length)
        {
            savedBuffer = new char[ArrayUtil.Oversize(termAttribute.Length, sizeof(char))];
        }

        Array.Copy(termAttribute.Buffer, 0, savedBuffer, 0, termAttribute.Length);
        iterator.text = savedBuffer;
        hasSavedState = true;
    }

    /// <summary>
    /// Flushes the given WordDelimiterConcatenation by either writing its concat and then clearing, or
    /// just clearing.
    /// </summary>
    /// <param name="concatenation">WordDelimiterConcatenation that will be flushed</param>
    /// <returns><c>true</c> if the concatenation was written before it was cleared, <c>false</c>
    ///     otherwise</returns>
    private bool FlushConcatenation(WordDelimiterConcatenation concatenation)
    {
        lastConcatCount = concatenation.subwordCount;
        if (concatenation.subwordCount != 1 || !ShouldGenerateParts(concatenation.type))
        {
            concatenation.WriteAndClear();
            return true;
        }

        concatenation.Clear();
        return false;
    }

    /// <summary>
    /// Determines whether to concatenate a word or number if the current word is the given type
    /// </summary>
    /// <param name="wordType">Type of the current word used to determine if it should be concatenated</param>
    /// <returns><c>true</c> if concatenation should occur, <c>false</c> otherwise</returns>
    private bool ShouldConcatenate(int wordType)
    {
        return (Has(CATENATE_WORDS) && IsAlpha(wordType)) || (Has(CATENATE_NUMBERS) && IsDigit(wordType));
    }

    /// <summary>
    /// Determines whether a word/number part should be generated for a word of the given type
    /// </summary>
    /// <param name="wordType">Type of the word used to determine if a word/number part should be generated</param>
    /// <returns><c>true</c> if a word/number part should be generated, <c>false</c> otherwise</returns>
    private bool ShouldGenerateParts(int wordType)
    {
        return (Has(GENERATE_WORD_PARTS) && IsAlpha(wordType)) || (Has(GENERATE_NUMBER_PARTS) && IsDigit(wordType));
    }

    /// <summary>
    /// Concatenates the saved buffer to the given WordDelimiterConcatenation
    /// </summary>
    /// <param name = "concatenation">WordDelimiterConcatenation to concatenate the buffer to</param>
    private void Concatenate(WordDelimiterConcatenation concatenation)
    {
        if (concatenation.IsEmpty())
        {
            concatenation.startOffset = savedStartOffset + iterator.current;
        }

        concatenation.Append(savedBuffer, iterator.current, iterator.end - iterator.current);
        concatenation.endOffset = savedStartOffset + iterator.end;
    }

    /// <summary>
    /// Generates a word/number part, updating the appropriate attributes
    /// </summary>
    /// <param name="isSingleWord"><c>true</c> if the generation is occurring from a single word, <c>false</c> otherwise</param>
    private void GeneratePart(bool isSingleWord)
    {
        ClearAttributes();
        termAttribute.CopyBuffer(savedBuffer, iterator.current, iterator.end - iterator.current);
        int startOffset = savedStartOffset + iterator.current;
        int endOffset = savedStartOffset + iterator.end;
        if (hasIllegalOffsets)
        {
            // historically this filter did this regardless for 'isSingleWord',
            // but we must do a sanity check:
            if (isSingleWord && startOffset <= savedEndOffset)
            {
                offsetAttribute.SetOffset(startOffset, savedEndOffset);
            }
            else
            {
                offsetAttribute.SetOffset(savedStartOffset, savedEndOffset);
            }
        }
        else
        {
            offsetAttribute.SetOffset(startOffset, endOffset);
        }

        posIncAttribute.SetPositionIncrement(Position(false));
        typeAttribute.SetType(savedType);
    }

    /// <summary>
    /// Get the position increment gap for a subword or concatenation
    /// </summary>
    /// <param name = "inject">true if this token wants to be injected</param>
    /// <returns>position increment gap</returns>
    private int Position(bool inject)
    {
        int posInc = accumPosInc;
        if (hasOutputToken)
        {
            accumPosInc = 0;
            return inject ? 0 : Math.Max(1, posInc);
        }

        hasOutputToken = true;
        if (!hasOutputFollowingOriginal)
        {
            // the first token following the original is 0 regardless
            hasOutputFollowingOriginal = true;
            return 0;
        }

        // clear the accumulated position increment
        accumPosInc = 0;
        return Math.Max(1, posInc);
    }

    /// <summary>
    /// Checks if the given word type includes <see cref="ALPHA"/>
    /// </summary>
    /// <param name="type">Word type to check</param>
    /// <returns><c>true</c> if the type contains ALPHA, <c>false</c> otherwise</returns>
    internal static bool IsAlpha(int type)
    {
        return (type & ALPHA) != 0;
    }

    /// <summary>
    /// Checks if the given word type includes <see cref="DIGIT"/>
    /// </summary>
    /// <param name="type">Word type to check</param>
    /// <returns><c>true</c> if the type contains DIGIT, <c>false</c> otherwise</returns>
    internal static bool IsDigit(int type)
    {
        return (type & DIGIT) != 0;
    }

    /// <summary>
    /// Checks if the given word type includes <see cref="SUBWORD_DELIM"/>
    /// </summary>
    /// <param name="type">Word type to check</param>
    /// <returns><c>true</c> if the type contains SUBWORD_DELIM, <c>false</c> otherwise</returns>
    internal static bool IsSubwordDelim(int type)
    {
        return (type & SUBWORD_DELIM) != 0;
    }

    /// <summary>
    /// Checks if the given word type includes <see cref="UPPER"/>
    /// </summary>
    /// <param name="type">Word type to check</param>
    /// <returns><c>true</c> if the type contains UPPER, <c>false</c> otherwise</returns>
    internal static bool IsUpper(int type)
    {
        return (type & UPPER) != 0;
    }

    /// <summary>
    /// Determines whether the given flag is set
    /// </summary>
    /// <param name="flag">Flag to see if set</param>
    /// <returns><c>true</c> if flag is set</returns>
    private bool Has(int flag)
    {
        return (flags & flag) != 0;
    }

    /// <summary>
    /// A WDF concatenated 'run'
    /// </summary>
    internal sealed class WordDelimiterConcatenation
    {
        internal readonly StringBuilder buffer = new StringBuilder();
        internal int startOffset;
        internal int endOffset;
        internal int type;
        internal int subwordCount;
        /// <summary>
        /// Appends the given text of the given length, to the concetenation at the given offset
        /// </summary>
        /// <param name = "text">Text to append</param>
        /// <param name = "offset">Offset in the concetenation to add the text</param>
        /// <param name = "length">Length of the text to append</param>
        internal void Append(char[] text, int offset, int length)
        {
            buffer.Append(text, offset, length);
            subwordCount++;
        }

        /// <summary>
        /// Writes the concatenation to the attributes
        /// </summary>
        internal void Write()
        {
            this.pclass.ClearAttributes();
            if (this.pclass.termAttribute.Length < buffer.Length)
            {
                this.pclass.termAttribute.ResizeBuffer(buffer.Length);
            }

            char[] termbuffer = this.pclass.termAttribute.Buffer;
            buffer.GetChars(0, buffer.Length, termbuffer, 0);
            this.pclass.termAttribute.SetLength(buffer.Length);
            if (this.pclass.hasIllegalOffsets)
            {
                this.pclass.offsetAttribute.SetOffset(this.pclass.savedStartOffset, this.pclass.savedEndOffset);
            }
            else
            {
                this.pclass.offsetAttribute.SetOffset(startOffset, endOffset);
            }

            this.pclass.posIncAttribute.SetPositionIncrement(this.pclass.Position(true));
            this.pclass.typeAttribute.SetType(this.pclass.savedType);
            this.pclass.accumPosInc = 0;
        }

        /// <summary>
        /// Determines if the concatenation is empty
        /// </summary>
        /// <returns><c>true</c> if the concatenation is empty, <c>false</c> otherwise</returns>
        internal bool IsEmpty()
        {
            return buffer.Length == 0;
        }

        /// <summary>
        /// Clears the concatenation and resets its state
        /// </summary>
        internal void Clear()
        {
            buffer.SetLength(0);
            startOffset = endOffset = type = subwordCount = 0;
        }

        /// <summary>
        /// Convenience method for the common scenario of having to write the concetenation and then
        /// clearing its state
        /// </summary>
        internal void WriteAndClear()
        {
            Write();
            Clear();
        }

        private readonly WordDelimiterFilter pclass;

        public WordDelimiterConcatenation(WordDelimiterFilter pclass)
        {
            this.pclass = pclass;
        }
    } // questions:
      // negative numbers?  -42 indexed as just 42?
      // dollar sign?  $42
      // percent sign?  33%
      // downsides:  if source text is "powershot" then a query of "PowerShot" won't match!
}
