using static Lucene.Analysis.Standard.StandardTokenizer;
using Lucene.Analysis;
using static Lucene.Analysis.CharacterUtils;
using Lucene.Analysis.Core;
using Lucene.Analysis.Tokenattributes;
using Lucene.Util;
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

namespace Lucene.Analysis.Util;
public abstract class CharTokenizer : Tokenizer
{
    /// <summary>
    /// Creates a new {@link CharTokenizer} instance
    /// </summary>
    public CharTokenizer()
    {
        Init();
        this.maxTokenLen = DEFAULT_MAX_WORD_LEN;
    }

    /// <summary>
    /// Creates a new {@link CharTokenizer} instance
    /// </summary>
    /// <param name = "factory">the attribute factory to use for this {@link Tokenizer}</param>
    public CharTokenizer(AttributeFactory factory) : base(factory)
    {
        Init();
        this.maxTokenLen = DEFAULT_MAX_WORD_LEN;
    }

    /// <summary>
    /// Creates a new {@link CharTokenizer} instance
    /// </summary>
    /// <param name = "factory">the attribute factory to use for this {@link Tokenizer}</param>
    /// <param name = "maxTokenLen">maximum token length the tokenizer will emit. Must be greater than 0 and
    ///     less than MAX_TOKEN_LENGTH_LIMIT (1024*1024)</param>
    /// <exception cref = "IllegalArgumentException">if maxTokenLen is invalid.</exception>
    public CharTokenizer(AttributeFactory factory, int maxTokenLen) : base(factory)
    {
        Init();
        if (maxTokenLen > MAX_TOKEN_LENGTH_LIMIT || maxTokenLen <= 0)
        {
            throw new ArgumentException("maxTokenLen must be greater than 0 and less than " + MAX_TOKEN_LENGTH_LIMIT + " passed: " + maxTokenLen);
        }

        this.maxTokenLen = maxTokenLen;
    }

    private void Init()
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
    }

    /// <summary>
    /// Creates a new instance of CharTokenizer using a custom predicate, supplied as method reference
    /// or lambda expression. The predicate should return {@code true} for all valid token characters.
    /// 
    /// <p>This factory is intended to be used with lambdas or method references. E.g., an elegant way
    /// to create an instance which behaves exactly as {@link LetterTokenizer} is:
    /// 
    /// <pre><code class="language-java">
    /// Tokenizer tok = CharTokenizer.fromTokenCharPredicate(Character::isLetter);
    /// </code></pre>
    /// </summary>
    public static CharTokenizer FromTokenCharPredicate(Func<int, bool> tokenCharPredicate)
    {
        return FromTokenCharPredicate(DEFAULT_TOKEN_ATTRIBUTE_FACTORY, tokenCharPredicate);
    }

    /// <summary>
    /// Creates a new instance of CharTokenizer with the supplied attribute factory using a custom
    /// predicate, supplied as method reference or lambda expression. The predicate should return
    /// {@code true} for all valid token characters.
    /// 
    /// <p>This factory is intended to be used with lambdas or method references. E.g., an elegant way
    /// to create an instance which behaves exactly as {@link LetterTokenizer} is:
    /// 
    /// <pre><code class="language-java">
    /// Tokenizer tok = CharTokenizer.fromTokenCharPredicate(factory, Character::isLetter);
    /// </code></pre>
    /// </summary>
    public static CharTokenizer FromTokenCharPredicate(AttributeFactory factory, Func<int, bool> tokenCharPredicate)
    {
        Objects.RequireNonNull(tokenCharPredicate, "predicate must not be null.");
        return new AnonymousCharTokenizer(factory, tokenCharPredicate);
    }

    private sealed class AnonymousCharTokenizer : CharTokenizer
    {
        protected override bool IsTokenChar(int c)
        {
            return tokenCharPredicate(c);
        }

        private readonly Lucene.Util.AttributeFactory factory;
        private readonly Func<int, bool> tokenCharPredicate;
        public AnonymousCharTokenizer(Lucene.Util.AttributeFactory factory, Func<int, bool> tokenCharPredicate) : base(factory)
        {
            this.factory = factory;
            this.tokenCharPredicate = tokenCharPredicate;
        }
    }

    /// <summary>
    /// Creates a new instance of CharTokenizer using a custom predicate, supplied as method reference
    /// or lambda expression. The predicate should return {@code true} for all valid token separator
    /// characters. This method is provided for convenience to easily use predicates that are negated
    /// (they match the separator characters, not the token characters).
    /// 
    /// <p>This factory is intended to be used with lambdas or method references. E.g., an elegant way
    /// to create an instance which behaves exactly as {@link WhitespaceTokenizer} is:
    /// 
    /// <pre><code class="language-java">
    /// Tokenizer tok = CharTokenizer.fromSeparatorCharPredicate(Character::isWhitespace);
    /// </code></pre>
    /// </summary>
    public static CharTokenizer FromSeparatorCharPredicate(Func<int, bool> separatorCharPredicate)
    {
        return FromSeparatorCharPredicate(DEFAULT_TOKEN_ATTRIBUTE_FACTORY, separatorCharPredicate);
    }

    /// <summary>
    /// Creates a new instance of CharTokenizer with the supplied attribute factory using a custom
    /// predicate, supplied as method reference or lambda expression. The predicate should return
    /// {@code true} for all valid token separator characters.
    /// 
    /// <p>This factory is intended to be used with lambdas or method references. E.g., an elegant way
    /// to create an instance which behaves exactly as {@link WhitespaceTokenizer} is:
    /// 
    /// <pre><code class="language-java">
    /// Tokenizer tok = CharTokenizer.fromSeparatorCharPredicate(factory, Character::isWhitespace);
    /// </code></pre>
    /// </summary>
    public static CharTokenizer FromSeparatorCharPredicate(AttributeFactory factory, Func<int, bool> separatorCharPredicate)
    {
        Objects.RequireNonNull(separatorCharPredicate, "predicate must not be null.");
        return FromTokenCharPredicate(factory, c => !separatorCharPredicate(c));
    }

    private int offset = 0, bufferIndex = 0, dataLen = 0, finalOffset = 0;
    public static readonly int DEFAULT_MAX_WORD_LEN = 255;
    private static readonly int IO_BUFFER_SIZE = 4096;
    private readonly int maxTokenLen;
    private CharTermAttribute termAtt;
    private OffsetAttribute offsetAtt;
    private readonly CharacterBuffer ioBuffer = CharacterUtils.NewCharacterBuffer(IO_BUFFER_SIZE);
    /// <summary>
    /// Returns true iff a codepoint should be included in a token. This tokenizer generates as tokens
    /// adjacent sequences of codepoints which satisfy this predicate. Codepoints for which this is
    /// false are used to define token boundaries and are not included in tokens.
    /// </summary>
    protected abstract bool IsTokenChar(int c);
    public override bool IncrementToken()
    {
        ClearAttributes();
        int length = 0;
        // this variable is always initialized
        int start = -1;
        int end = -1;
        char[] buffer = termAtt.Buffer;
        while (true)
        {
            if (bufferIndex >= dataLen)
            {
                offset += dataLen;
                // read supplementary char aware with CharacterUtils
                CharacterUtils.Fill(ioBuffer, input);
                if (ioBuffer.GetLength() == 0)
                {
                    // so next offset += dataLen won't decrement offset
                    dataLen = 0;
                    if (length > 0)
                    {
                        break;
                    }
                    else
                    {
                        finalOffset = CorrectOffset(offset);
                        return false;
                    }
                }

                dataLen = ioBuffer.GetLength();
                bufferIndex = 0;
            }

            // use CharacterUtils here to support < 3.1 UTF-16 code unit behavior if the char based
            // methods are gone
            int c = Character.CodePointAt(ioBuffer.GetBuffer(), bufferIndex, ioBuffer.GetLength());
            int charCount = Character.CharCount(c);
            bufferIndex += charCount;
            if (IsTokenChar(c))
            {
                // if it's a token char
                if (length == 0)
                {
                    // start of token
                    if (Asserts.Enabled && !(start == -1))
                        throw new InvalidOperationException("start==-1");
                    start = offset + bufferIndex - charCount;
                    end = start;
                }
                else if (length >= buffer.Length - 1)
                {
                    // supplementary could run out of bounds?
                    // make sure a supplementary fits in the buffer
                    buffer = termAtt.ResizeBuffer(2 + length);
                }

                end += charCount;
                // buffer it, normalized
                length += Character.ToChars(c, buffer, length);
                // buffer overflow! make sure to check for >= surrogate pair could break == test
                if (length >= maxTokenLen)
                {
                    break;
                }
            }
            else if (length > 0)
            {
                // at non-Letter w/ chars
                // return 'em
                break;
            }
        }

        termAtt.SetLength(length);
        if (Asserts.Enabled && !(start != -1))
            throw new InvalidOperationException("start!=-1");
        offsetAtt.SetOffset(CorrectOffset(start), finalOffset = CorrectOffset(end));
        return true;
    }

    public override void End()
    {
        base.End();
        // set final offset
        offsetAtt.SetOffset(finalOffset, finalOffset);
    }

    public override void Reset()
    {
        base.Reset();
        bufferIndex = 0;
        offset = 0;
        dataLen = 0;
        finalOffset = 0;
        // make sure to reset the IO buffer!!
        ioBuffer.Reset();
    }
}