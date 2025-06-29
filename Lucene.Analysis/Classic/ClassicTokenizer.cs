using J2N;
using J2N.Collections;
using J2N.IO;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading;
using J2N.Threading.Atomic;
using Lucene.Analysis;
using Lucene.Analysis.Standard;
using Lucene.Analysis.Tokenattributes;
using Lucene.Util;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Diagnostics.Tracing;
using System.Linq;
using System.Net;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Analysis.Classic;
public sealed class ClassicTokenizer : Tokenizer
{
    /// <summary>
    /// A private instance of the JFlex-constructed scanner
    /// </summary>
    private ClassicTokenizerImpl scanner;
    public static readonly int ALPHANUM = 0;
    public static readonly int APOSTROPHE = 1;
    public static readonly int ACRONYM = 2;
    public static readonly int COMPANY = 3;
    public static readonly int EMAIL = 4;
    public static readonly int HOST = 5;
    public static readonly int NUM = 6;
    public static readonly int CJ = 7;
    public static readonly int ACRONYM_DEP = 8;
    /// <summary>
    /// String token types that correspond to token type int constants
    /// </summary>
    public static readonly string[] TOKEN_TYPES = new string[]
    {
        "<ALPHANUM>",
        "<APOSTROPHE>",
        "<ACRONYM>",
        "<COMPANY>",
        "<EMAIL>",
        "<HOST>",
        "<NUM>",
        "<CJ>",
        "<ACRONYM_DEP>"
    };
    private int skippedPositions;
    private int maxTokenLength = StandardAnalyzer.DEFAULT_MAX_TOKEN_LENGTH;
    /// <summary>
    /// Set the max allowed token length. Any token longer than this is skipped.
    /// </summary>
    public void SetMaxTokenLength(int length)
    {
        if (length < 1)
        {
            throw new ArgumentException("maxTokenLength must be greater than zero");
        }

        this.maxTokenLength = length;
    }

    /// <summary>
    /// </summary>
    /// <remarks>@see#setMaxTokenLength</remarks>
    public int GetMaxTokenLength()
    {
        return maxTokenLength;
    }

    /// <summary>
    /// Creates a new instance of the {@link ClassicTokenizer}. Attaches the <code>input</code> to the
    /// newly created JFlex scanner.
    /// 
    /// <p>See http://issues.apache.org/jira/browse/LUCENE-1068
    /// </summary>
    public ClassicTokenizer()
    {
        Init();
    }

    /// <summary>
    /// Creates a new ClassicTokenizer with a given {@link org.apache.lucene.util.AttributeFactory}
    /// </summary>
    public ClassicTokenizer(AttributeFactory factory) : base(factory)
    {
        Init();
    }

    private void Init()
    {
        this.scanner = new ClassicTokenizerImpl(input);
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        posIncrAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        typeAtt = AddAttribute<TypeAttribute>(typeof(TypeAttribute));
    }

    // this tokenizer generates three attributes:
    // term offset, positionIncrement and type
    private CharTermAttribute termAtt;
    private OffsetAttribute offsetAtt;
    private PositionIncrementAttribute posIncrAtt;
    private TypeAttribute typeAtt;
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
            if (tokenType == ClassicTokenizerImpl.YYEOF)
            {
                return false;
            }

            if (scanner.Yylength() <= maxTokenLength)
            {
                posIncrAtt.SetPositionIncrement(skippedPositions + 1);
                scanner.GetText(termAtt);
                int start = scanner.Yychar();
                offsetAtt.SetOffset(CorrectOffset(start), CorrectOffset(start + termAtt.Length));
                if (tokenType == ClassicTokenizer.ACRONYM_DEP)
                {
                    typeAtt.SetType(ClassicTokenizer.TOKEN_TYPES[ClassicTokenizer.HOST]);
                    // remove extra '.'
                    termAtt.SetLength(termAtt.Length - 1);
                }
                else
                {
                    typeAtt.SetType(ClassicTokenizer.TOKEN_TYPES[tokenType]);
                }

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