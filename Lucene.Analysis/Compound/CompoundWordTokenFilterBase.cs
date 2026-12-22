using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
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

namespace Lucene.Analysis.Compound;
public abstract class CompoundWordTokenFilterBase : TokenFilter
{
    /// <summary>
    /// The default for minimal word length that gets decomposed
    /// </summary>
    public static readonly int DEFAULT_MIN_WORD_SIZE = 5;
    /// <summary>
    /// The default for minimal length of subwords that get propagated to the output of this filter
    /// </summary>
    public static readonly int DEFAULT_MIN_SUBWORD_SIZE = 2;
    /// <summary>
    /// The default for maximal length of subwords that get propagated to the output of this filter
    /// </summary>
    public static readonly int DEFAULT_MAX_SUBWORD_SIZE = 15;
    protected readonly CharArraySet dictionary;
    protected readonly LinkedList<CompoundToken> tokens;
    protected readonly int minWordSize;
    protected readonly int minSubwordSize;
    protected readonly int maxSubwordSize;
    protected readonly bool onlyLongestMatch;
    protected readonly CharTermAttribute termAtt;
    protected readonly OffsetAttribute offsetAtt;
    private readonly PositionIncrementAttribute posIncAtt;
    private State current;
    protected CompoundWordTokenFilterBase(TokenStream input, CharArraySet dictionary, bool onlyLongestMatch) : this(input, dictionary, DEFAULT_MIN_WORD_SIZE, DEFAULT_MIN_SUBWORD_SIZE, DEFAULT_MAX_SUBWORD_SIZE, onlyLongestMatch)
    {
    }

    protected CompoundWordTokenFilterBase(TokenStream input, CharArraySet dictionary) : this(input, dictionary, DEFAULT_MIN_WORD_SIZE, DEFAULT_MIN_SUBWORD_SIZE, DEFAULT_MAX_SUBWORD_SIZE, false)
    {
    }

    protected CompoundWordTokenFilterBase(TokenStream input, CharArraySet dictionary, int minWordSize, int minSubwordSize, int maxSubwordSize, bool onlyLongestMatch) : base(input)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        posIncAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        this.tokens = new LinkedList<CompoundToken>();
        if (minWordSize < 0)
        {
            throw new ArgumentException("minWordSize cannot be negative");
        }

        this.minWordSize = minWordSize;
        if (minSubwordSize < 0)
        {
            throw new ArgumentException("minSubwordSize cannot be negative");
        }

        this.minSubwordSize = minSubwordSize;
        if (maxSubwordSize < 0)
        {
            throw new ArgumentException("maxSubwordSize cannot be negative");
        }

        this.maxSubwordSize = maxSubwordSize;
        this.onlyLongestMatch = onlyLongestMatch;
        this.dictionary = dictionary;
    }

    public override bool IncrementToken()
    {
        if (!tokens.IsEmpty())
        {
            if (!(current != null))
                throw new InvalidOperationException("current!=null");
            CompoundToken token = tokens.RemoveFirstAt();
            // keep all other attributes untouched
            RestoreState(current);
            termAtt.SetEmpty().Append(token.txt);
            offsetAtt.SetOffset(token.startOffset, token.endOffset);
            posIncAtt.SetPositionIncrement(0);
            return true;
        }

        // not really needed, but for safety
        current = null;
        if (input.IncrementToken())
        {
            // Only words longer than minWordSize get processed
            if (termAtt.Length >= this.minWordSize)
            {
                Decompose();
                // only capture the state if we really need it for producing new tokens
                if (!tokens.IsEmpty())
                {
                    current = CaptureState();
                }
            }

            // return original token:
            return true;
        }
        else
        {
            return false;
        }
    }

    /// <summary>
    /// Decomposes the current {@link #termAtt} and places {@link CompoundToken} instances in the
    /// {@link #tokens} list. The original token may not be placed in the list, as it is automatically
    /// passed through this filter.
    /// </summary>
    protected abstract void Decompose();
    public override void Reset()
    {
        base.Reset();
        tokens.Clear();
        current = null;
    }

    /// <summary>
    /// Helper class to hold decompounded token information
    /// </summary>
    protected class CompoundToken
    {
        public readonly ICharSequence txt;
        public readonly int startOffset, endOffset;
        /// <summary>
        /// Construct the compound token based on a slice of the current {@link
        /// CompoundWordTokenFilterBase#termAtt}.
        /// </summary>
        public CompoundToken(CompoundWordTokenFilterBase pclass, int offset, int length)
        {
            this.pclass = pclass;
            this.txt = this.pclass.termAtt.SubSequence(offset, offset + length);
            // offsets of the original word
            this.startOffset = this.pclass.offsetAtt.StartOffset();
            this.endOffset = this.pclass.offsetAtt.EndOffset();
        }

        private readonly CompoundWordTokenFilterBase pclass;
    }
}