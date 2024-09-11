using Lucene.Analysis;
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

namespace Lucene.Analysis.Standard;
public sealed class StandardTokenizer : Tokenizer
{
    /// <summary>
    /// A private instance of the JFlex-constructed scanner
    /// </summary>
    private StandardTokenizerImpl scanner;
    /// <summary>
    /// Alpha/numeric token type
    /// </summary>
    public static readonly int ALPHANUM = 0;
    /// <summary>
    /// Numeric token type
    /// </summary>
    public static readonly int NUM = 1;
    /// <summary>
    /// Southeast Asian token type
    /// </summary>
    public static readonly int SOUTHEAST_ASIAN = 2;
    /// <summary>
    /// Ideographic token type
    /// </summary>
    public static readonly int IDEOGRAPHIC = 3;
    /// <summary>
    /// Hiragana token type
    /// </summary>
    public static readonly int HIRAGANA = 4;
    /// <summary>
    /// Katakana token type
    /// </summary>
    public static readonly int KATAKANA = 5;
    /// <summary>
    /// Hangul token type
    /// </summary>
    public static readonly int HANGUL = 6;
    /// <summary>
    /// Emoji token type.
    /// </summary>
    public static readonly int EMOJI = 7;
    /// <summary>
    /// String token types that correspond to token type int constants
    /// </summary>
    public static readonly string[] TOKEN_TYPES = new string[]
    {
        "<ALPHANUM>",
        "<NUM>",
        "<SOUTHEAST_ASIAN>",
        "<IDEOGRAPHIC>",
        "<HIRAGANA>",
        "<KATAKANA>",
        "<HANGUL>",
        "<EMOJI>"
    };
    /// <summary>
    /// Absolute maximum sized token
    /// </summary>
    public static readonly int MAX_TOKEN_LENGTH_LIMIT = 1024 * 1024;
    private int skippedPositions;
    private int maxTokenLength = StandardAnalyzer.DEFAULT_MAX_TOKEN_LENGTH;
    /// <summary>
    /// Set the max allowed token length. Tokens larger than this will be chopped up at this token
    /// length and emitted as multiple tokens. If you need to skip such large tokens, you could
    /// increase this max length, and then use {@code LengthFilter} to remove long tokens. The default
    /// is {@link StandardAnalyzer#DEFAULT_MAX_TOKEN_LENGTH}.
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if the given length is outside of the range [1, {@value
    ///     #MAX_TOKEN_LENGTH_LIMIT}].</exception>
    public void SetMaxTokenLength(int length)
    {
        if (length < 1)
        {
            throw new ArgumentException("maxTokenLength must be greater than zero");
        }
        else if (length > MAX_TOKEN_LENGTH_LIMIT)
        {
            throw new ArgumentException("maxTokenLength may not exceed " + MAX_TOKEN_LENGTH_LIMIT);
        }

        if (length != maxTokenLength)
        {
            maxTokenLength = length;
            scanner.SetBufferSize(length);
        }
    }

    /// <summary>
    /// Returns the current maximum token length
    /// </summary>
    /// <remarks>@see#setMaxTokenLength</remarks>
    public int GetMaxTokenLength()
    {
        return maxTokenLength;
    }

    /// <summary>
    /// Creates a new instance of the {@link org.apache.lucene.analysis.standard.StandardTokenizer}.
    /// Attaches the <code>input</code> to the newly created JFlex scanner.
    /// 
    /// <p>See http://issues.apache.org/jira/browse/LUCENE-1068
    /// </summary>
    public StandardTokenizer()
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        posIncrAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        typeAtt = AddAttribute<TypeAttribute>(typeof(TypeAttribute));
        Init();
    }

    /// <summary>
    /// Creates a new StandardTokenizer with a given {@link org.apache.lucene.util.AttributeFactory}
    /// </summary>
    public StandardTokenizer(AttributeFactory factory) : base(factory)
    {
        Init();
    }

    private void Init()
    {
        this.scanner = new StandardTokenizerImpl(input);



}

    // this tokenizer generates four attributes:
    // term offset, positionIncrement and type
    private readonly CharTermAttribute termAtt;
    private readonly OffsetAttribute offsetAtt;
    private readonly PositionIncrementAttribute posIncrAtt;
    private readonly TypeAttribute typeAtt;
    /*
     * (non-Javadoc)
     *
     * @see org.apache.lucene.analysis.TokenStream#next()
     */
    public override bool IncrementToken()
    {
        ClearAttributes();
        skippedPositions = 0;
        while (true)
        {
            int tokenType = scanner.GetNextToken();
            if (tokenType == StandardTokenizerImpl.YYEOF)
            {
                return false;
            }

            if (scanner.Yylength() <= maxTokenLength)
            {
                posIncrAtt.SetPositionIncrement(skippedPositions + 1);
                scanner.GetText(termAtt);
                int start = scanner.Yychar();
                offsetAtt.SetOffset(CorrectOffset(start), CorrectOffset(start + termAtt.Length));
                typeAtt.SetType(StandardTokenizer.TOKEN_TYPES[tokenType]);
                return true;
            }
            else
                // When we skip a too-long term, we still increment the
                // position increment
                skippedPositions++;
        }
    }

    public override void End()
    {
        base.End();
        // set final offset
        int finalOffset = CorrectOffset(scanner.Yychar() + scanner.Yylength());
        offsetAtt.SetOffset(finalOffset, finalOffset);
        // adjust any skipped tokens
        posIncrAtt.SetPositionIncrement(posIncrAtt.GetPositionIncrement() + skippedPositions);
    }

    public override void Dispose()
    {
        base.Dispose();
        scanner.Yyreset(input);
    }

    public override void Reset()
    {
        base.Reset();
        scanner.Yyreset(input);
        skippedPositions = 0;
    }
}