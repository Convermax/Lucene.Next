using System.Text;
using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// <para>
/// Splits words into subwords and performs optional transformations on subword groups, producing a
/// correct token graph so that e.g. <see cref="Lucene.Search.PhraseQuery"/> can work correctly when this filter is used
/// in the search-time analyzer. Unlike the deprecated <see cref="WordDelimiterFilter"/>, this token filter
/// produces a correct token graph as output. However, it cannot consume an input token graph
/// correctly. Processing is suppressed by <c>KeywordAttribute.IsKeyword()</c>=true.
/// </para>
/// <para>
/// Words are split into subwords with the following rules:
/// </para>
/// <list type="bullet">
/// <item><description>split on intra-word delimiters (by default, all non alpha-numeric characters): <c>"Wi-Fi"</c> &#8594; <c>"Wi", "Fi"</c></description></item>
/// <item><description>split on case transitions: <c>"PowerShot"</c> &#8594; <c>"Power", "Shot"</c></description></item>
/// <item><description>split on letter-number transitions: <c>"SD500"</c> &#8594; <c>"SD", "500"</c></description></item>
/// <item><description>leading and trailing intra-word delimiters on each subword are ignored: <c>"//hello---there, 'dude'"</c> &#8594; <c>"hello", "there", "dude"</c></description></item>
/// <item><description>trailing "'s" are removed for each subword: <c>"O'Neil's"</c> &#8594; <c>"O", "Neil"</c>
///       <list type="bullet">
/// <item><description>Note: this step isn't performed in a separate filter because of possible subword
///             combinations.</description></item>
/// </list>
/// <para>
/// </para></description></item>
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
/// </list>
/// <para>
/// </para></description></item>
/// <item><description>CATENATE_NUMBERS works like CATENATE_WORDS, but for adjacent digit sequences.</description></item>
/// <item><description>CATENATE_ALL smushes together all the token parts without distinguishing numbers and words.</description></item>
/// </list>
///
/// One use for <see cref="WordDelimiterGraphFilter"/> is to help match words with different subword
/// delimiters. For example, if the source text contained "wi-fi" one may want "wifi" "WiFi" "wi-fi"
/// "wi+fi" queries to all match. One way of doing so is to specify CATENATE options in the analyzer
/// used for indexing, and not in the analyzer used for querying. Given that the current <see cref="Lucene.Analysis.Standard.StandardTokenizer"/> immediately removes many intra-word delimiters, it is recommended that this
/// filter be used after a tokenizer that does not do this (such as <see cref="Lucene.Analysis.Core.WhitespaceTokenizer"/>).
///
/// </summary>
[IgnoreRandomChains(reason: "Cannot correct offsets when a char filter had changed them")]
public sealed class WordDelimiterGraphFilter : TokenFilter
{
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
    /// Causes maximum runs of number parts to be catenated:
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
    /// Causes lowercase -&gt; uppercase transition to start a new subword.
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
    // packs start pos, end pos, start part, end part (= slice of the term text) for each buffered
    // part:
    private int[] bufferedParts = new int[16];
    private int bufferedLen;
    private int bufferedPos;
    // holds text for each buffered part, or null if it's a simple slice of the original term
    private char[][] bufferedTermParts = new char[4][];
    private readonly ICharTermAttribute termAttribute;
    private readonly IKeywordAttribute keywordAttribute;
    private readonly IOffsetAttribute offsetAttribute;
    private readonly IPositionIncrementAttribute posIncAttribute;
    private readonly IPositionLengthAttribute posLenAttribute;
    // used for iterating word delimiter breaks
    private readonly WordDelimiterIterator iterator;
    // used for concatenating runs of similar typed subwords (word,number)
    private readonly WordDelimiterConcatenation concat;
    private readonly bool adjustInternalOffsets;
    // number of subwords last output by concat.
    private int lastConcatCount;
    // used for catenate all
    private readonly WordDelimiterConcatenation concatAll;
    // used for accumulating position increment gaps so that we preserve incoming holes:
    private int accumPosInc;
    private char[] savedTermBuffer = new char[16];
    private int savedTermLength;
    private int savedStartOffset;
    private int savedEndOffset;
    private AttributeSource.State savedState;
    private int lastStartOffset;
    private bool adjustingOffsets;
    private int wordPos;
    /// <summary>
    /// Creates a new WordDelimiterGraphFilter
    /// </summary>
    /// <param name = "in">TokenStream to be filtered</param>
    /// <param name = "adjustInternalOffsets">if the offsets of partial terms should be adjusted</param>
    /// <param name = "charTypeTable">table containing character types</param>
    /// <param name = "configurationFlags">Flags configuring the filter</param>
    /// <param name = "protWords">If not null is the set of tokens to protect from being delimited</param>
    public WordDelimiterGraphFilter(TokenStream @in, bool adjustInternalOffsets, byte[] charTypeTable, int configurationFlags, CharArraySet protWords) : base(@in)
    {
        concat = new WordDelimiterConcatenation(this);
        concatAll = new WordDelimiterConcatenation(this);
        termAttribute = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        keywordAttribute = AddAttribute<IKeywordAttribute>(typeof(IKeywordAttribute));
        offsetAttribute = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
        posIncAttribute = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        posLenAttribute = AddAttribute<IPositionLengthAttribute>(typeof(IPositionLengthAttribute));
        if ((configurationFlags & ~(GENERATE_WORD_PARTS | GENERATE_NUMBER_PARTS | CATENATE_WORDS | CATENATE_NUMBERS | CATENATE_ALL | PRESERVE_ORIGINAL | SPLIT_ON_CASE_CHANGE | SPLIT_ON_NUMERICS | STEM_ENGLISH_POSSESSIVE | IGNORE_KEYWORDS)) != 0)
        {
            throw new ArgumentException("flags contains unrecognized flag: " + configurationFlags);
        }

        this.flags = configurationFlags;
        this.protWords = protWords;
        this.iterator = new WordDelimiterIterator(charTypeTable, Has(SPLIT_ON_CASE_CHANGE), Has(SPLIT_ON_NUMERICS), Has(STEM_ENGLISH_POSSESSIVE));
        this.adjustInternalOffsets = adjustInternalOffsets;
        sorter = new PositionSorter(this);
    }

    /// <summary>
    /// Creates a new WordDelimiterGraphFilter using <see cref="WordDelimiterIterator.DEFAULT_WORD_DELIM_TABLE"/> as its charTypeTable
    /// </summary>
    /// <param name="in">TokenStream to be filtered</param>
    /// <param name="configurationFlags">Flags configuring the filter</param>
    /// <param name="protWords">If not null is the set of tokens to protect from being delimited</param>
    public WordDelimiterGraphFilter(TokenStream @in, int configurationFlags, CharArraySet protWords) : this(@in, false, WordDelimiterIterator.DEFAULT_WORD_DELIM_TABLE, configurationFlags, protWords)
    {
    }

    /// <summary>
    /// Iterates all words parts and concatenations, buffering up the term parts we should return.
    /// </summary>
    private void BufferWordParts()
    {
        SaveState();
        // if length by start + end offsets doesn't match the term's text then set offsets for all our
        // word parts/concats to the incoming
        // offsets.  this can happen if WDGF is applied to an injected synonym, or to a stem'd form,
        // etc:
        adjustingOffsets = adjustInternalOffsets && savedEndOffset - savedStartOffset == savedTermLength;
        bufferedLen = 0;
        lastConcatCount = 0;
        wordPos = 0;
        if (Has(PRESERVE_ORIGINAL))
        {
            // add the original token now so that it is always emitted first
            // we will edit the term length after all other parts have been buffered
            Buffer(0, 1, 0, savedTermLength);
        }

        if (iterator.IsSingleWord())
        {
            Buffer(wordPos, wordPos + 1, iterator.current, iterator.end);
            wordPos++;
            iterator.Next();
        }
        else
        {
            // iterate all words parts, possibly buffering them, building up concatenations and possibly
            // buffering them too:
            while (iterator.end != WordDelimiterIterator.DONE)
            {
                int wordType = iterator.Type();
                // do we already have queued up incompatible concatenations?
                if (concat.IsNotEmpty() && (concat.type & wordType) == 0)
                {
                    FlushConcatenation(concat);
                }

                // add subwords depending upon options
                if (ShouldConcatenate(wordType))
                {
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
                    Buffer(wordPos, wordPos + 1, iterator.current, iterator.end);
                    wordPos++;
                }

                iterator.Next();
            }

            if (concat.IsNotEmpty())
            {
                // flush final concatenation
                FlushConcatenation(concat);
            }

            if (concatAll.IsNotEmpty())
            {
                // only if we haven't output this same combo above, e.g. PowerShot with CATENATE_WORDS:
                if (concatAll.subwordCount > lastConcatCount)
                {
                    if (wordPos == concatAll.startPos)
                    {
                        // we are not generating parts, so we must advance wordPos now
                        wordPos++;
                    }

                    concatAll.Write();
                }

                concatAll.Clear();
            }
        }

        if (Has(PRESERVE_ORIGINAL))
        {
            // we now know how many tokens need to be injected, so we can set the original
            // token's position length
            if (wordPos == 0)
            {
                // can happen w/ strange flag combos and inputs :)
                wordPos++;
            }

            bufferedParts[1] = wordPos;
        }

        sorter.Sort(Has(PRESERVE_ORIGINAL) ? 1 : 0, bufferedLen);
        wordPos = 0;
        // set back to 0 for iterating from the buffer
        bufferedPos = 0;
    }

    public override bool IncrementToken()
    {
        while (true)
        {
            if (savedState == null)
            {
                // process a new input token
                if (input.IncrementToken() == false)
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
                // iterate & cache all word parts up front:
                iterator.SetText(termBuffer, termLength);
                iterator.Next();
                // word of no delimiters, or protected word: just return it
                if ((iterator.current == 0 && iterator.end == termLength) || (protWords != null && protWords.Contains(termBuffer, 0, termLength)))
                {
                    posIncAttribute.SetPositionIncrement(accumPosInc);
                    accumPosInc = 0;
                    return true;
                }

                // word of simply delimiters: swallow this token, creating a hole, and move on to next token
                if (iterator.end == WordDelimiterIterator.DONE)
                {
                    if (Has(PRESERVE_ORIGINAL) == false)
                    {
                        continue;
                    }
                    else
                    {
                        accumPosInc = 0;
                        return true;
                    }
                }

                // otherwise, we have delimiters, process & buffer all parts:
                BufferWordParts();
            }

            if (bufferedPos < bufferedLen)
            {
                ClearAttributes();
                RestoreState(savedState);
                char[] termPart = bufferedTermParts[bufferedPos];
                int startPos = bufferedParts[4 * bufferedPos];
                int endPos = bufferedParts[4 * bufferedPos + 1];
                int startPart = bufferedParts[4 * bufferedPos + 2];
                int endPart = bufferedParts[4 * bufferedPos + 3];
                bufferedPos++;
                int startOffset;
                int endOffset;
                if (adjustingOffsets == false)
                {
                    startOffset = savedStartOffset;
                    endOffset = savedEndOffset;
                }
                else
                {
                    startOffset = savedStartOffset + startPart;
                    endOffset = savedStartOffset + endPart;
                }

                // never let offsets go backwards:
                startOffset = Math.Max(startOffset, lastStartOffset);
                endOffset = Math.Max(endOffset, lastStartOffset);
                offsetAttribute.SetOffset(startOffset, endOffset);
                lastStartOffset = startOffset;
                if (termPart == null)
                {
                    termAttribute.CopyBuffer(savedTermBuffer, startPart, endPart - startPart);
                }
                else
                {
                    termAttribute.CopyBuffer(termPart, 0, termPart.Length);
                }

                posIncAttribute.SetPositionIncrement(accumPosInc + startPos - wordPos);
                accumPosInc = 0;
                posLenAttribute.SetPositionLength(endPos - startPos);
                wordPos = startPos;
                return true;
            }

            // no saved concatenations, on to the next input word
            savedState = null;
        }
    }

    public override void Reset()
    {
        base.Reset();
        accumPosInc = 0;
        savedState = null;
        lastStartOffset = 0;
        concat.Clear();
        concatAll.Clear();
    }

    internal class PositionSorter : InPlaceMergeSorter
    {
        protected override int Compare(int i, int j)
        {
            // smaller start offset
            int iOff = this.pclass.bufferedParts[4 * i + 2];
            int jOff = this.pclass.bufferedParts[4 * j + 2];
            int cmp = iOff.CompareTo(jOff);
            if (cmp != 0)
            {
                return cmp;
            }

            // longer end offset
            iOff = this.pclass.bufferedParts[4 * i + 3];
            jOff = this.pclass.bufferedParts[4 * j + 3];
            return jOff.CompareTo(iOff);
        }

        protected override void Swap(int i, int j)
        {
            int iOffset = 4 * i;
            int jOffset = 4 * j;
            for (int x = 0; x < 4; x++)
            {
                int tmp = this.pclass.bufferedParts[iOffset + x];
                this.pclass.bufferedParts[iOffset + x] = this.pclass.bufferedParts[jOffset + x];
                this.pclass.bufferedParts[jOffset + x] = tmp;
            }

            char[] tmp2 = this.pclass.bufferedTermParts[i];
            this.pclass.bufferedTermParts[i] = this.pclass.bufferedTermParts[j];
            this.pclass.bufferedTermParts[j] = tmp2;
        }

        private readonly WordDelimiterGraphFilter pclass;
        public PositionSorter(WordDelimiterGraphFilter pclass)
        {
            this.pclass = pclass;
        }
    }

    internal readonly PositionSorter sorter;
    /// <summary>
    /// startPos, endPos -> graph start/end position startPart, endPart -> slice of the original term
    /// for this part
    /// </summary>
    internal void Buffer(int startPos, int endPos, int startPart, int endPart)
    {
        Buffer(null, startPos, endPos, startPart, endPart);
    }

    /// <summary>
    /// a null termPart means it's a simple slice of the original term
    /// </summary>
    internal void Buffer(char[] termPart, int startPos, int endPos, int startPart, int endPart)
    {
        /*
         System.out.println("buffer: pos=" + startPos + "-" + endPos + " part=" + startPart + "-" + endPart);
         if (termPart != null) {
         System.out.println("  termIn=" + new String(termPart));
         } else {
         System.out.println("  term=" + new String(savedTermBuffer, startPart, endPart-startPart));
         }
         */
        if (Asserts.Enabled && !(endPos > startPos))
            throw new InvalidOperationException("startPos=" + startPos + " endPos=" + endPos);
        if (Asserts.Enabled && !(endPart > startPart || (endPart == 0 && startPart == 0 && savedTermLength == 0)))
            throw new InvalidOperationException("startPart=" + startPart + " endPart=" + endPart);
        if ((bufferedLen + 1) * 4 > bufferedParts.Length)
        {
            bufferedParts = ArrayUtil.Grow(bufferedParts, (bufferedLen + 1) * 4);
        }

        if (bufferedTermParts.Length == bufferedLen)
        {
            int newSize = ArrayUtil.Oversize(bufferedLen + 1, RamUsageEstimator.NUM_BYTES_OBJECT_REF);
            char[][] newArray = new char[newSize][];
            Array.Copy(bufferedTermParts, 0, newArray, 0, bufferedTermParts.Length);
            bufferedTermParts = newArray;
        }

        bufferedTermParts[bufferedLen] = termPart;
        bufferedParts[bufferedLen * 4] = startPos;
        bufferedParts[bufferedLen * 4 + 1] = endPos;
        bufferedParts[bufferedLen * 4 + 2] = startPart;
        bufferedParts[bufferedLen * 4 + 3] = endPart;
        bufferedLen++;
    }

    /// <summary>
    /// Saves the existing attribute states
    /// </summary>
    private void SaveState()
    {
        savedTermLength = termAttribute.Length;
        savedStartOffset = offsetAttribute.StartOffset();
        savedEndOffset = offsetAttribute.EndOffset();
        savedState = CaptureState();
        if (savedTermBuffer.Length < savedTermLength)
        {
            savedTermBuffer = new char[ArrayUtil.Oversize(savedTermLength, sizeof(char))];
        }

        Array.Copy(termAttribute.Buffer, 0, savedTermBuffer, 0, savedTermLength);
    }

    /// <summary>
    /// Flushes the given WordDelimiterConcatenation by either writing its concat and then clearing, or
    /// just clearing.
    /// </summary>
    /// <param name = "concat">WordDelimiterConcatenation that will be flushed</param>
    private void FlushConcatenation(WordDelimiterConcatenation concat)
    {
        if (wordPos == concat.startPos)
        {
            // we are not generating parts, so we must advance wordPos now
            wordPos++;
        }

        lastConcatCount = concat.subwordCount;
        if (concat.subwordCount != 1 || ShouldGenerateParts(concat.type) == false)
        {
            concat.Write();
        }

        concat.Clear();
    }

    /// <summary>
    /// Determines whether to concatenate a word or number if the current word is the given type
    /// </summary>
    /// <param name="wordType">Type of the current word used to determine if it should be concatenated</param>
    /// <returns><c>true</c> if concatenation should occur, <c>false</c> otherwise</returns>
    private bool ShouldConcatenate(int wordType)
    {
        return (Has(CATENATE_WORDS) && WordDelimiterIterator.IsAlpha(wordType)) || (Has(CATENATE_NUMBERS) && WordDelimiterIterator.IsDigit(wordType));
    }

    /// <summary>
    /// Determines whether a word/number part should be generated for a word of the given type
    /// </summary>
    /// <param name="wordType">Type of the word used to determine if a word/number part should be generated</param>
    /// <returns><c>true</c> if a word/number part should be generated, <c>false</c> otherwise</returns>
    private bool ShouldGenerateParts(int wordType)
    {
        return (Has(GENERATE_WORD_PARTS) && WordDelimiterIterator.IsAlpha(wordType)) || (Has(GENERATE_NUMBER_PARTS) && WordDelimiterIterator.IsDigit(wordType));
    }

    /// <summary>
    /// Concatenates the saved buffer to the given WordDelimiterConcatenation
    /// </summary>
    /// <param name = "concatenation">WordDelimiterConcatenation to concatenate the buffer to</param>
    private void Concatenate(WordDelimiterConcatenation concatenation)
    {
        if (concatenation.IsEmpty())
        {
            concatenation.type = iterator.Type();
            concatenation.startPart = iterator.current;
            concatenation.startPos = wordPos;
        }

        concatenation.Append(savedTermBuffer, iterator.current, iterator.end - iterator.current);
        concatenation.endPart = iterator.end;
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
        internal int startPart;
        internal int endPart;
        internal int startPos;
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
        /// Writes the concatenation to part buffer
        /// </summary>
        internal void Write()
        {
            char[] termPart = new char[buffer.Length];
            buffer.GetChars(0, buffer.Length, termPart, 0);
            this.pclass.Buffer(termPart, startPos, this.pclass.wordPos, startPart, endPart);
        }

        /// <summary>
        /// Determines if the concatenation is empty
        /// </summary>
        /// <returns><c>true</c> if the concatenation is empty, <c>false</c> otherwise</returns>
        internal bool IsEmpty()
        {
            return buffer.Length == 0;
        }

        internal bool IsNotEmpty()
        {
            return IsEmpty() == false;
        }

        /// <summary>
        /// Clears the concatenation and resets its state
        /// </summary>
        internal void Clear()
        {
            buffer.SetLength(0);
            startPart = endPart = type = subwordCount = 0;
        }

        private readonly WordDelimiterGraphFilter pclass;
        public WordDelimiterConcatenation(WordDelimiterGraphFilter pclass)
        {
            this.pclass = pclass;
        }
    }

    /// <summary>
    /// Returns string representation of configuration flags
    /// </summary>
    public static string FlagsToString(int flags)
    {
        StringBuilder b = new StringBuilder();
        if ((flags & GENERATE_WORD_PARTS) != 0)
        {
            b.Append("GENERATE_WORD_PARTS");
        }

        if ((flags & GENERATE_NUMBER_PARTS) != 0)
        {
            if (b.Length > 0)
            {
                b.Append(" | ");
            }

            b.Append("GENERATE_NUMBER_PARTS");
        }

        if ((flags & CATENATE_WORDS) != 0)
        {
            if (b.Length > 0)
            {
                b.Append(" | ");
            }

            b.Append("CATENATE_WORDS");
        }

        if ((flags & CATENATE_NUMBERS) != 0)
        {
            if (b.Length > 0)
            {
                b.Append(" | ");
            }

            b.Append("CATENATE_NUMBERS");
        }

        if ((flags & CATENATE_ALL) != 0)
        {
            if (b.Length > 0)
            {
                b.Append(" | ");
            }

            b.Append("CATENATE_ALL");
        }

        if ((flags & PRESERVE_ORIGINAL) != 0)
        {
            if (b.Length > 0)
            {
                b.Append(" | ");
            }

            b.Append("PRESERVE_ORIGINAL");
        }

        if ((flags & SPLIT_ON_CASE_CHANGE) != 0)
        {
            if (b.Length > 0)
            {
                b.Append(" | ");
            }

            b.Append("SPLIT_ON_CASE_CHANGE");
        }

        if ((flags & SPLIT_ON_NUMERICS) != 0)
        {
            if (b.Length > 0)
            {
                b.Append(" | ");
            }

            b.Append("SPLIT_ON_NUMERICS");
        }

        if ((flags & STEM_ENGLISH_POSSESSIVE) != 0)
        {
            if (b.Length > 0)
            {
                b.Append(" | ");
            }

            b.Append("STEM_ENGLISH_POSSESSIVE");
        }

        return b.ToString();
    }

    public override string ToString()
    {
        StringBuilder b = new StringBuilder();
        b.Append("WordDelimiterGraphFilter(flags=");
        b.Append(FlagsToString(flags));
        b.Append(')');
        return b.ToString();
    } // questions:
      // negative numbers?  -42 indexed as just 42?
      // dollar sign?  $42
      // percent sign?  33%
      // downsides:  if source text is "powershot" then a query of "PowerShot" won't match!
}
