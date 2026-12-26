using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Highlight;

/// <summary>
/// <para>
/// TokenStream created from a term vector field. The term vector requires positions and/or offsets
/// (either). If you want payloads add PayloadAttributeImpl (as you would normally) but don't assume
/// the attribute is already added just because you know the term vector has payloads, since the
/// first call to incrementToken() will observe if you asked for them and if not then won't get them.
/// This TokenStream supports an efficient <see cref="Reset()"/>, so there's no need to wrap with a
/// caching impl.
/// </para>
/// <para>
/// The implementation will create an array of tokens indexed by token position. As long as there
/// aren't massive jumps in positions, this is fine. And it assumes there aren't large numbers of
/// tokens at the same position, since it adds them to a linked-list per position in O(N^2)
/// complexity. When there aren't positions in the term vector, it divides the startOffset by 8 to
/// use as a temporary substitute. In that case, tokens with the same startOffset will occupy the
/// same final position; otherwise tokens become adjacent.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class TokenStreamFromTermVector : TokenStream
{
    private readonly Terms vector;

    private readonly ICharTermAttribute termAttribute;

    private readonly IPositionIncrementAttribute positionIncrementAttribute;

    private readonly int maxStartOffset;

    private IOffsetAttribute offsetAttribute; // maybe null

    private IPayloadAttribute payloadAttribute; // maybe null

    private CharsRefBuilder termCharsBuilder; // term data here

    private BytesRefArray payloadsBytesRefArray; // only used when payloadAttribute is non-null
    private BytesRefBuilder spareBytesRefBuilder; // only used when payloadAttribute is non-null

    private TokenLL firstToken = null; // the head of a linked-list

    private TokenLL incrementToken = null;

    private bool initialized = false; // lazy

    /// <summary>
    /// Constructor. The uninversion doesn't happen here; it's delayed till the first call to <see cref="IncrementToken"/>.
    /// </summary>
    /// <param name="vector">Terms that contains the data for creating the TokenStream. Must have positions
    ///     and/or offsets.</param>
    /// <param name="maxStartOffset">if a token's start offset exceeds this then the token is not added. -1
    ///     disables the limit.</param>
    public TokenStreamFromTermVector(Terms vector, int maxStartOffset)
    {
        this.maxStartOffset = maxStartOffset < 0 ? int.MaxValue : maxStartOffset;
        if (Asserts.Enabled && !(!HasAttribute<IPayloadAttribute>()))
            throw new InvalidOperationException("AttributeFactory shouldn't have payloads *yet*");
        if (!vector.HasPositions && !vector.HasOffsets)
        {
            throw new ArgumentException("The term vector needs positions and/or offsets.");
        }

        if (Asserts.Enabled && !vector.HasFreqs)
            throw new InvalidOperationException("vector.HasFreqs");
        this.vector = vector;
        termAttribute = AddAttribute<ICharTermAttribute>();
        positionIncrementAttribute = AddAttribute<IPositionIncrementAttribute>();
    }

    public Terms TermVectorTerms => vector;

    public override void Reset()
    {
        incrementToken = null;
        base.Reset();
    }

    // We delay initialization because we can see which attributes the consumer wants, particularly
    // payloads
    private void Init()
    {
        if (Asserts.Enabled && !(!initialized))
            throw new InvalidOperationException("!initialized");
        short dpEnumFlags = PostingsEnum.Positions;
        if (vector.HasOffsets)
        {
            dpEnumFlags |= PostingsEnum.Offsets;
            offsetAttribute = AddAttribute<IOffsetAttribute>();
        }

        if (vector.HasPayloads && HasAttribute<IPayloadAttribute>())
        {
            dpEnumFlags |= (short)(PostingsEnum.Offsets | PostingsEnum.Payloads); // must ask for offsets too
            payloadAttribute = GetAttribute<IPayloadAttribute>();
            payloadsBytesRefArray = new BytesRefArray(Counter.NewCounter());
            spareBytesRefBuilder = new BytesRefBuilder();
        }

        // We put term data here
        termCharsBuilder = new CharsRefBuilder();
        termCharsBuilder.Grow((int)(vector.Count * 7)); // 7 is over-estimate of average term len

        // Step 1: iterate termsEnum and create a token, placing into an array of tokens by position
        TokenLL[] positionedTokens = InitTokensArray();

        int lastPosition = -1;
        TermsEnum termsEnum = vector.GetIterator();
        BytesRef termBytesRef;
        PostingsEnum dpEnum = null;
        CharsRefBuilder tempCharsRefBuilder = new CharsRefBuilder(); // only for UTF8->UTF16 call
        // int sumFreq = 0;
        while ((termBytesRef = termsEnum.Next()) != null)
        {
            // Grab the term (in same way as BytesRef.utf8ToString() but we don't want a String obj)
            // note: if term vectors supported seek by ord then we might just keep an int and seek by ord
            // on-demand
            tempCharsRefBuilder.Grow(termBytesRef.Length);
            int termCharsLen = UnicodeUtil.UTF8toUTF16(termBytesRef, tempCharsRefBuilder.Chars);
            int termCharsOff = termCharsBuilder.Length;
            termCharsBuilder.Append(tempCharsRefBuilder.Chars.AsSpan(0, termCharsLen));

            dpEnum = termsEnum.GetPostings(dpEnum, dpEnumFlags);
            if (Asserts.Enabled && !(dpEnum != null))
                throw new InvalidOperationException("dpEnum!=null"); // presumably checked earlier
            dpEnum.NextDoc();
            int freq = dpEnum.Freq;
            // sumFreq += freq;
            for (int j = 0; j < freq; j++)
            {
                int pos = dpEnum.NextPosition();
                TokenLL token = new TokenLL();
                token.termCharsOff = termCharsOff;
                token.termCharsLen = (short)Math.Min(termCharsLen, short.MaxValue);
                if (offsetAttribute != null)
                {
                    token.startOffset = dpEnum.StartOffset;
                    if (token.startOffset > maxStartOffset)
                    {
                        continue; // filter this token out; exceeds threshold
                    }

                    token.endOffsetInc = (short)Math.Min(dpEnum.EndOffset - token.startOffset, short.MaxValue);
                    if (pos == -1)
                    {
                        pos = token.startOffset >> 3; // divide by 8
                    }
                }

                if (payloadAttribute != null)
                {
                    BytesRef payload = dpEnum.GetPayload();
                    token.payloadIndex = payload == null ? -1 : payloadsBytesRefArray.Append(payload);
                }

                // Add token to an array indexed by position
                if (positionedTokens.Length <= pos)
                {
                    // grow, but not 2x since we think our original length estimate is close
                    TokenLL[] newPositionedTokens = new TokenLL[(int)((pos + 1) * 1.5F)];
                    Array.Copy(positionedTokens, 0, newPositionedTokens, 0, lastPosition + 1);
                    positionedTokens = newPositionedTokens;
                }

                positionedTokens[pos] = token.InsertIntoSortedLinkedList(positionedTokens[pos]);

                lastPosition = Math.Max(lastPosition, pos);
            }
        }

        //    System.out.println(String.format(
        //        "SumFreq: %5d Size: %4d SumFreq/size: %3.3f MaxPos: %4d MaxPos/SumFreq: %3.3f
        // WastePct: %3.3f",
        //        sumFreq, vector.size(), (sumFreq / (float)vector.size()), lastPosition,
        // ((float)lastPosition)/sumFreq,
        //        (originalPositionEstimate/(lastPosition + 1.0f))));

        // Step 2:  Link all Tokens into a linked-list and set position increments as we go
        int prevTokenPos = -1;
        TokenLL prevToken = null;
        for (int pos = 0; pos <= lastPosition; pos++)
        {
            TokenLL token = positionedTokens[pos];
            if (token == null)
            {
                continue;
            }
            // link
            if (prevToken != null)
            {
                if (Asserts.Enabled && !(prevToken.next == null))
                    throw new InvalidOperationException("prevToken.next==null");
                prevToken.next = token; // concatenate linked-list
            }
            else
            {
                if (Asserts.Enabled && !(firstToken == null))
                    throw new InvalidOperationException("firstToken==null");
                firstToken = token;
            }
            // set increments
            if (vector.HasPositions)
            {
                token.positionIncrement = pos - prevTokenPos;
                while (token.next != null)
                {
                    token = token.next;
                    token.positionIncrement = 0;
                }
            }
            else
            {
                token.positionIncrement = 1;
                while (token.next != null)
                {
                    prevToken = token;
                    token = token.next;
                    if (prevToken.startOffset == token.startOffset)
                    {
                        token.positionIncrement = 0;
                    }
                    else
                    {
                        token.positionIncrement = 1;
                    }
                }
            }

            prevTokenPos = pos;
            prevToken = token;
        }

        initialized = true;
    }

    private TokenLL[] InitTokensArray()
    {
        // Estimate the number of position slots we need from term stats.  We use some estimation
        // factors taken from
        //  Wikipedia that reduce the likelihood of needing to expand the array.
        int sumTotalTermFreq = (int)vector.SumTotalTermFreq;
        if (Asserts.Enabled && !(sumTotalTermFreq != -1))
            throw new InvalidOperationException("sumTotalTermFreq!=-1");
        int originalPositionEstimate = (int)(sumTotalTermFreq * 1.5); // less than 1 in 10 docs exceed this

        // This estimate is based on maxStartOffset. Err on the side of this being larger than needed.
        int offsetLimitPositionEstimate = (int)(maxStartOffset / 5.0);

        // Take the smaller of the two estimates, but no smaller than 64
        return new TokenLL[Math.Max(64, Math.Min(originalPositionEstimate, offsetLimitPositionEstimate))];
    }

    public override bool IncrementToken()
    {
        if (incrementToken == null)
        {
            if (!initialized)
            {
                Init();
                if (Asserts.Enabled && !initialized)
                    throw new InvalidOperationException("initialized");
            }

            incrementToken = firstToken;
            if (incrementToken == null)
            {
                return false;
            }
        }
        else if (incrementToken.next != null)
        {
            incrementToken = incrementToken.next;
        }
        else
        {
            return false;
        }

        ClearAttributes();
        termAttribute.CopyBuffer(termCharsBuilder.Chars, incrementToken.termCharsOff, incrementToken.termCharsLen);
        positionIncrementAttribute.PositionIncrement = incrementToken.positionIncrement;
        if (offsetAttribute != null)
        {
            offsetAttribute.SetOffset(incrementToken.startOffset, incrementToken.startOffset + incrementToken.endOffsetInc);
        }

        if (payloadAttribute != null)
        {
            if (incrementToken.payloadIndex == -1)
            {
                payloadAttribute.Payload = null;
            }
            else
            {
                payloadAttribute.Payload = payloadsBytesRefArray.Get(spareBytesRefBuilder, incrementToken.payloadIndex);
            }
        }

        return true;
    }

    private class TokenLL
    {
        // This class should weigh 32 bytes, including object header
        internal int termCharsOff; // see termCharsBuilder
        internal short termCharsLen;

        internal int positionIncrement;
        internal int startOffset;
        internal short endOffsetInc; // add to startOffset to get endOffset
        internal int payloadIndex;

        internal TokenLL next;

        /// <summary>
        /// Given the head of a linked-list (possibly null) this inserts the token at the correct spot to
        /// maintain the desired order, and returns the head (which could be this token if it's the
        /// smallest). O(N^2) complexity but N should be a handful at most.
        /// </summary>
        internal virtual TokenLL InsertIntoSortedLinkedList(TokenLL head)
        {
            if (Asserts.Enabled && !(next == null))
                throw new InvalidOperationException("next==null");
            if (head == null)
            {
                return this;
            }
            else if (this.CompareOffsets(head) <= 0)
            {
                this.next = head;
                return this;
            }

            TokenLL prev = head;
            while (prev.next != null && this.CompareOffsets(prev.next) > 0)
            {
                prev = prev.next;
            }

            this.next = prev.next;
            prev.next = this;
            return head;
        }

        /// <summary>
        /// by startOffset then endOffset
        /// </summary>
        internal virtual int CompareOffsets(TokenLL tokenB)
        {
            int cmp = this.startOffset.CompareTo(tokenB.startOffset);
            if (cmp == 0)
            {
                cmp = this.endOffsetInc.CompareTo(tokenB.endOffsetInc);
            }

            return cmp;
        }
    }
}
