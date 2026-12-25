using System.Text;
using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis.Shingle;

/// <summary>
/// <para>
/// A ShingleFilter constructs shingles (token n-grams) from a token stream. In other words, it
/// creates combinations of tokens as a single token.
/// </para>
/// <para>
/// For example, the sentence "please divide this sentence into shingles" might be tokenized into
/// shingles "please divide", "divide this", "this sentence", "sentence into", and "into shingles".
/// </para>
/// <para>
/// This filter handles position increments &gt; 1 by inserting filler tokens (tokens with
/// termtext "_"). It does not handle a position increment of 0.
/// </para>
/// </summary>
public sealed class ShingleFilter : TokenFilter
{
    /// <summary>
    /// filler token for when positionIncrement is more than 1
    /// </summary>
    public static readonly string DEFAULT_FILLER_TOKEN = "_";
    /// <summary>
    /// default maximum shingle size is 2.
    /// </summary>
    public static readonly int DEFAULT_MAX_SHINGLE_SIZE = 2;
    /// <summary>
    /// default minimum shingle size is 2.
    /// </summary>
    public static readonly int DEFAULT_MIN_SHINGLE_SIZE = 2;
    /// <summary>
    /// default token type attribute value is "shingle"
    /// </summary>
    public static readonly string DEFAULT_TOKEN_TYPE = "shingle";
    /// <summary>
    /// The default string to use when joining adjacent tokens to form a shingle
    /// </summary>
    public static readonly string DEFAULT_TOKEN_SEPARATOR = " ";
    /// <summary>
    /// The sequence of input stream tokens (or filler tokens, if necessary) that will be composed to
    /// form output shingles.
    /// </summary>
    private ArrayDeque<InputWindowToken> inputWindow = new ArrayDeque<InputWindowToken>();
    /// <summary>
    /// The number of input tokens in the next output token. This is the "n" in "token n-grams".
    /// </summary>
    private CircularSequence gramSize;
    /// <summary>
    /// Shingle and unigram text is composed here.
    /// </summary>
    private StringBuilder gramBuilder = new StringBuilder();
    /// <summary>
    /// The token type attribute value to use - default is "shingle"
    /// </summary>
    private string tokenType = DEFAULT_TOKEN_TYPE;
    /// <summary>
    /// The string to use when joining adjacent tokens to form a shingle
    /// </summary>
    private string tokenSeparator = DEFAULT_TOKEN_SEPARATOR;
    /// <summary>
    /// The string to insert for each position at which there is no token (i.e., when position
    /// increment is greater than one).
    /// </summary>
    private char[] fillerToken = DEFAULT_FILLER_TOKEN.ToCharArray();
    /// <summary>
    /// By default, we output unigrams (individual tokens) as well as shingles (token n-grams).
    /// </summary>
    private bool outputUnigrams = true;
    /// <summary>
    /// By default, we don't override behavior of outputUnigrams.
    /// </summary>
    private bool outputUnigramsIfNoShingles = false;
    /// <summary>
    /// maximum shingle size (number of tokens)
    /// </summary>
    private int maxShingleSize;
    /// <summary>
    /// minimum shingle size (number of tokens)
    /// </summary>
    private int minShingleSize;
    /// <summary>
    /// The remaining number of filler tokens to be inserted into the input stream from which shingles
    /// are composed, to handle position increments greater than one.
    /// </summary>
    private int numFillerTokensToInsert;
    /// <summary>
    /// When the next input stream token has a position increment greater than one, it is stored in
    /// this field until sufficient filler tokens have been inserted to account for the position
    /// increment.
    /// </summary>
    private AttributeSource nextInputStreamToken;
    /// <summary>
    /// Whether or not there is a next input stream token.
    /// </summary>
    private bool isNextInputStreamToken = false;
    /// <summary>
    /// Whether at least one unigram or shingle has been output at the current position.
    /// </summary>
    private bool isOutputHere = false;
    /// <summary>
    /// true if no shingles have been output yet (for outputUnigramsIfNoShingles).
    /// </summary>
    internal bool noShingleOutput = true;
    /// <summary>
    /// Holds the State after input.end() was called, so we can restore it in our end() impl.
    /// </summary>
    private State endState;
    private readonly ICharTermAttribute termAtt;
    private readonly IOffsetAttribute offsetAtt;
    private readonly IPositionIncrementAttribute posIncrAtt;
    private readonly IPositionLengthAttribute posLenAtt;
    private readonly ITypeAttribute typeAtt;
    /// <summary>
    /// Constructs a ShingleFilter with the specified shingle size from the <see cref="Lucene.Analysis.TokenStream"/> <c>input</c>
    /// </summary>
    /// <param name="input">input stream</param>
    /// <param name="minShingleSize">minimum shingle size produced by the filter.</param>
    /// <param name="maxShingleSize">maximum shingle size produced by the filter.</param>
    public ShingleFilter(TokenStream input, int minShingleSize, int maxShingleSize) : base(input)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        offsetAtt = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
        posIncrAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        posLenAtt = AddAttribute<IPositionLengthAttribute>(typeof(IPositionLengthAttribute));
        typeAtt = AddAttribute<ITypeAttribute>(typeof(ITypeAttribute));
        SetMaxShingleSize(maxShingleSize);
        SetMinShingleSize(minShingleSize);
    }

    /// <summary>
    /// Constructs a ShingleFilter with the specified shingle size from the <see cref="Lucene.Analysis.TokenStream"/> <c>input</c>
    /// </summary>
    /// <param name="input">input stream</param>
    /// <param name="maxShingleSize">maximum shingle size produced by the filter.</param>
    public ShingleFilter(TokenStream input, int maxShingleSize) : this(input, DEFAULT_MIN_SHINGLE_SIZE, maxShingleSize)
    {
    }

    /// <summary>
    /// Construct a ShingleFilter with default shingle size: 2.
    /// </summary>
    /// <param name = "input">input stream</param>
    public ShingleFilter(TokenStream input) : this(input, DEFAULT_MIN_SHINGLE_SIZE, DEFAULT_MAX_SHINGLE_SIZE)
    {
    }

    /// <summary>
    /// Construct a ShingleFilter with the specified token type for shingle tokens and the default
    /// shingle size: 2
    /// </summary>
    /// <param name = "input">input stream</param>
    /// <param name = "tokenType">token type for shingle tokens</param>
    public ShingleFilter(TokenStream input, string tokenType) : this(input, DEFAULT_MIN_SHINGLE_SIZE, DEFAULT_MAX_SHINGLE_SIZE)
    {
        SetTokenType(tokenType);
    }

    /// <summary>
    /// Set the type of the shingle tokens produced by this filter. (default: "shingle")
    /// </summary>
    /// <param name = "tokenType">token tokenType</param>
    public void SetTokenType(string tokenType)
    {
        this.tokenType = Objects.RequireNonNull(tokenType, "tokenType");
    }

    /// <summary>
    /// Shall the output stream contain the input tokens (unigrams) as well as shingles? (default:
    /// true.)
    /// </summary>
    /// <param name = "outputUnigrams">Whether or not the output stream shall contain the input tokens
    ///     (unigrams)</param>
    public void SetOutputUnigrams(bool outputUnigrams)
    {
        this.outputUnigrams = outputUnigrams;
        gramSize = new CircularSequence(this);
    }

    /// <summary>
    /// <para>
    /// Shall we override the behavior of outputUnigrams==false for those times when no shingles are
    /// available (because there are fewer than minShingleSize tokens in the input stream)? (default:
    /// false.)
    /// </para>
    /// <para>
    /// Note that if outputUnigrams==true, then unigrams are always output, regardless of whether
    /// any shingles are available.
    /// </para>
    /// </summary>
    /// <param name="outputUnigramsIfNoShingles">Whether or not to output a single unigram when no shingles
    ///     are available.</param>
    public void SetOutputUnigramsIfNoShingles(bool outputUnigramsIfNoShingles)
    {
        this.outputUnigramsIfNoShingles = outputUnigramsIfNoShingles;
    }

    /// <summary>
    /// Set the max shingle size (default: 2)
    /// </summary>
    /// <param name = "maxShingleSize">max size of output shingles</param>
    public void SetMaxShingleSize(int maxShingleSize)
    {
        if (maxShingleSize < 2)
        {
            throw new ArgumentException("Max shingle size must be >= 2");
        }

        this.maxShingleSize = maxShingleSize;
    }

    /// <summary>
    /// <para>
    /// Set the min shingle size (default: 2).
    /// </para>
    /// <para>
    /// This method requires that the passed in minShingleSize is not greater than maxShingleSize,
    /// so make sure that maxShingleSize is set before calling this method.
    /// </para>
    /// <para>
    /// The unigram output option is independent of the min shingle size.
    /// </para>
    /// </summary>
    /// <param name="minShingleSize">min size of output shingles</param>
    public void SetMinShingleSize(int minShingleSize)
    {
        if (minShingleSize < 2)
        {
            throw new ArgumentException("Min shingle size must be >= 2");
        }

        if (minShingleSize > maxShingleSize)
        {
            throw new ArgumentException("Min shingle size must be <= max shingle size");
        }

        this.minShingleSize = minShingleSize;
        gramSize = new CircularSequence(this);
    }

    /// <summary>
    /// Sets the string to use when joining adjacent tokens to form a shingle
    /// </summary>
    /// <param name = "tokenSeparator">used to separate input stream tokens in output shingles</param>
    public void SetTokenSeparator(string tokenSeparator)
    {
        this.tokenSeparator = null == tokenSeparator ? "" : tokenSeparator;
    }

    /// <summary>
    /// Sets the string to insert for each position at which there is no token (i.e., when position
    /// increment is greater than one).
    /// </summary>
    /// <param name = "fillerToken">string to insert at each position where there is no token</param>
    public void SetFillerToken(string fillerToken)
    {
        this.fillerToken = null == fillerToken ? new char[0] : fillerToken.ToCharArray();
    }

    public override bool IncrementToken()
    {
        bool tokenAvailable = false;
        int builtGramSize = 0;
        if (gramSize.AtMinValue() || inputWindow.Count < gramSize.GetValue())
        {
            ShiftInputWindow();
            gramBuilder.SetLength(0);
        }
        else
        {
            builtGramSize = gramSize.GetPreviousValue();
        }

        if (inputWindow.Count >= gramSize.GetValue())
        {
            bool isAllFiller = true;
            InputWindowToken nextToken = null;
            ArrayDeque<InputWindowToken>.Enumerator iter = inputWindow.GetEnumerator();
            for (int gramNum = 1; iter.MoveNext() && builtGramSize < gramSize.GetValue(); ++gramNum)
            {
                nextToken = iter.Current;
                if (builtGramSize < gramNum)
                {
                    if (builtGramSize > 0)
                    {
                        gramBuilder.Append(tokenSeparator);
                    }

                    gramBuilder.Append(nextToken.termAtt.Buffer, 0, nextToken.termAtt.Length);
                    ++builtGramSize;
                }

                if (isAllFiller && nextToken.isFiller)
                {
                    if (gramNum == gramSize.GetValue())
                    {
                        gramSize.Advance();
                    }
                }
                else
                {
                    isAllFiller = false;
                }
            }

            if (!isAllFiller && builtGramSize == gramSize.GetValue())
            {
                inputWindow.GetFirst().attSource.CopyTo(this);
                posIncrAtt.SetPositionIncrement(isOutputHere ? 0 : 1);
                termAtt.SetEmpty().Append(gramBuilder);
                if (gramSize.GetValue() > 1)
                {
                    typeAtt.SetType(tokenType);
                    noShingleOutput = false;
                }

                offsetAtt.SetOffset(offsetAtt.StartOffset(), nextToken.offsetAtt.EndOffset());
                if (outputUnigrams)
                {
                    posLenAtt.SetPositionLength(builtGramSize);
                }
                else
                {
                    // position length for this token is the number of position created by shingles of smaller
                    // size.
                    posLenAtt.SetPositionLength(Math.Max(1, (builtGramSize - minShingleSize) + 1));
                }

                isOutputHere = true;
                gramSize.Advance();
                tokenAvailable = true;
            }
        }

        return tokenAvailable;
    }

    private bool exhausted;
    /// <summary>
    /// <para>
    /// Get the next token from the input stream.
    /// </para>
    /// <para>
    /// If the next token has <c>positionIncrement &gt; 1</c>, <c>positionIncrement - 1</c> <c>FillerToken</c>s are inserted first.
    /// </para>
    /// </summary>
    /// <param name="target">Where to put the new token; if null, a new instance is created.</param>
    /// <returns>On success, the populated token; null otherwise</returns>
    /// <exception cref="IOException">if the input stream has a problem</exception>
    private InputWindowToken GetNextToken(InputWindowToken target)
    {
        InputWindowToken newTarget = target;
        if (numFillerTokensToInsert > 0)
        {
            if (null == target)
            {
                newTarget = new InputWindowToken(nextInputStreamToken.CloneAttributes());
            }
            else
            {
                nextInputStreamToken.CopyTo(target.attSource);
            }

            // A filler token occupies no space
            newTarget.offsetAtt.SetOffset(newTarget.offsetAtt.StartOffset(), newTarget.offsetAtt.StartOffset());
            newTarget.termAtt.CopyBuffer(fillerToken, 0, fillerToken.Length);
            newTarget.isFiller = true;
            --numFillerTokensToInsert;
        }
        else if (isNextInputStreamToken)
        {
            if (null == target)
            {
                newTarget = new InputWindowToken(nextInputStreamToken.CloneAttributes());
            }
            else
            {
                nextInputStreamToken.CopyTo(target.attSource);
            }

            isNextInputStreamToken = false;
            newTarget.isFiller = false;
        }
        else if (!exhausted)
        {
            if (input.IncrementToken())
            {
                if (null == target)
                {
                    newTarget = new InputWindowToken(CloneAttributes());
                }
                else
                {
                    this.CopyTo(target.attSource);
                }

                if (posIncrAtt.GetPositionIncrement() > 1)
                {
                    // Each output shingle must contain at least one input token,
                    // so no more than (maxShingleSize - 1) filler tokens will be inserted.
                    numFillerTokensToInsert = Math.Min(posIncrAtt.GetPositionIncrement() - 1, maxShingleSize - 1);
                    // Save the current token as the next input stream token
                    if (null == nextInputStreamToken)
                    {
                        nextInputStreamToken = CloneAttributes();
                    }
                    else
                    {
                        this.CopyTo(nextInputStreamToken);
                    }

                    isNextInputStreamToken = true;
                    // A filler token occupies no space
                    newTarget.offsetAtt.SetOffset(offsetAtt.StartOffset(), offsetAtt.StartOffset());
                    newTarget.termAtt.CopyBuffer(fillerToken, 0, fillerToken.Length);
                    newTarget.isFiller = true;
                    --numFillerTokensToInsert;
                }
                else
                {
                    newTarget.isFiller = false;
                }
            }
            else
            {
                exhausted = true;
                input.End();
                endState = CaptureState();
                numFillerTokensToInsert = Math.Min(posIncrAtt.GetPositionIncrement(), maxShingleSize - 1);
                if (numFillerTokensToInsert > 0)
                {
                    nextInputStreamToken = new AttributeSource(GetAttributeFactory());
                    nextInputStreamToken.AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
                    IOffsetAttribute newOffsetAtt = nextInputStreamToken.AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
                    newOffsetAtt.SetOffset(offsetAtt.EndOffset(), offsetAtt.EndOffset());
                    // Recurse/loop just once:
                    return GetNextToken(target);
                }
                else
                {
                    newTarget = null;
                }
            }
        }
        else
        {
            newTarget = null;
        }

        return newTarget;
    }

    public override void End()
    {
        if (!exhausted)
        {
            base.End();
        }
        else
        {
            RestoreState(endState);
        }
    }

    /// <summary>
    /// <para>
    /// Fills <c>InputWindow</c> with input stream tokens, if available, shifting to the right if the
    /// window was previously full.
    /// </para>
    /// <para>
    /// Resets <c>GramSize</c> to its minimum value.
    /// </para>
    /// </summary>
    /// <exception cref="IOException">if there's a problem getting the next token</exception>
    private void ShiftInputWindow()
    {
        InputWindowToken firstToken = null;
        if (inputWindow.Count > 0)
        {
            firstToken = inputWindow.Remove();
        }

        while (inputWindow.Count < maxShingleSize)
        {
            if (null != firstToken)
            {
                // recycle the firstToken, if available
                if (null != GetNextToken(firstToken))
                {
                    // the firstToken becomes the last
                    inputWindow.Add(firstToken);
                    firstToken = null;
                }
                else
                {
                    // end of input stream
                    break;
                }
            }
            else
            {
                InputWindowToken nextToken = GetNextToken(null);
                if (null != nextToken)
                {
                    inputWindow.Add(nextToken);
                }
                else
                {
                    // end of input stream
                    break;
                }
            }
        }

        if (outputUnigramsIfNoShingles && noShingleOutput && gramSize.minValue > 1 && inputWindow.Count < minShingleSize)
        {
            gramSize.minValue = 1;
        }

        gramSize.Reset();
        isOutputHere = false;
    }

    public override void Reset()
    {
        base.Reset();
        gramSize.Reset();
        inputWindow.Clear();
        nextInputStreamToken = null;
        isNextInputStreamToken = false;
        numFillerTokensToInsert = 0;
        isOutputHere = false;
        noShingleOutput = true;
        exhausted = false;
        endState = null;
        if (outputUnigramsIfNoShingles && !outputUnigrams)
        {
            // Fix up gramSize if minValue was reset for outputUnigramsIfNoShingles
            gramSize.minValue = minShingleSize;
        }
    }

    /// <summary>
    /// <para>
    /// An instance of this class is used to maintain the number of input stream tokens that will be
    /// used to compose the next unigram or shingle: <c>GramSize</c>.
    /// </para>
    /// <para>
    /// <c>gramSize</c> will take on values from the circular sequence <b>{ [ 1, ] <c>MinShingleSize</c> [ , ... , <c>MaxShingleSize</c> ] }</b>.
    /// </para>
    /// <para>
    /// 1 is included in the circular sequence only if <c>OutputUnigrams</c> = true.
    /// </para>
    /// </summary>
    private class CircularSequence
    {
        private int value;
        private int previousValue;
        internal int minValue;
        public CircularSequence(ShingleFilter pclass)
        {
            this.pclass = pclass;
            minValue = this.pclass.outputUnigrams ? 1 : this.pclass.minShingleSize;
            Reset();
        }

        /// <returns>the current value.</returns>
        /// <seealso cref="Advance()"/>
        public virtual int GetValue()
        {
            return value;
        }

        /// <summary>
        /// <para>
        /// Increments this circular number's value to the next member in the circular sequence <c>gramSize</c> will take on values from the circular sequence <b>{ [ 1, ] <c>MinShingleSize</c> [ , ... , <c>MaxShingleSize</c> ] }</b>.
        /// </para>
        /// <para>
        /// 1 is included in the circular sequence only if <c>OutputUnigrams</c> = true.
        /// </para>
        /// </summary>
        public virtual void Advance()
        {
            previousValue = value;
            if (value == 1)
            {
                value = this.pclass.minShingleSize;
            }
            else if (value == this.pclass.maxShingleSize)
            {
                Reset();
            }
            else
            {
                ++value;
            }
        }

        /// <summary>
        /// <para>
        /// Sets this circular number's value to the first member of the circular sequence
        /// </para>
        /// <para>
        /// <c>gramSize</c> will take on values from the circular sequence <b>{ [ 1, ] <c>MinShingleSize</c> [ , ... , <c>MaxShingleSize</c> ] }</b>.
        /// </para>
        /// <para>
        /// 1 is included in the circular sequence only if <c>OutputUnigrams</c> = true.
        /// </para>
        /// </summary>
        public virtual void Reset()
        {
            previousValue = value = minValue;
        }

        /// <summary>
        /// <para>
        /// Returns true if the current value is the first member of the circular sequence.
        /// </para>
        /// <para>
        /// If <c>OutputUnigrams</c> = true, the first member of the circular sequence will be 1;
        /// otherwise, it will be <c>MinShingleSize</c>.
        /// </para>
        /// </summary>
        /// <returns>true if the current value is the first member of the circular sequence; false
        ///     otherwise</returns>
        public virtual bool AtMinValue()
        {
            return value == minValue;
        }

        /// <summary>
        /// </summary>
        /// <returns>the value this instance had before the last advance() call</returns>
        public virtual int GetPreviousValue()
        {
            return previousValue;
        }

        private readonly ShingleFilter pclass;
    }

    private class InputWindowToken
    {
        internal readonly AttributeSource attSource;
        internal readonly ICharTermAttribute termAtt;
        internal readonly IOffsetAttribute offsetAtt;
        internal bool isFiller = false;
        public InputWindowToken(AttributeSource attSource)
        {
            this.attSource = attSource;
            this.termAtt = attSource.GetAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
            this.offsetAtt = attSource.GetAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
        }
    }
}
