using static Lucene.Analysis.Standard.StandardTokenizer;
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

namespace Lucene.Analysis.Core;
public sealed class KeywordTokenizer : Tokenizer
{
    /// <summary>
    /// Default read buffer size
    /// </summary>
    public static readonly int DEFAULT_BUFFER_SIZE = 256;
    private bool done = false;
    private int finalOffset;
    private CharTermAttribute termAtt;
    private OffsetAttribute offsetAtt;
    public KeywordTokenizer() : this(DEFAULT_BUFFER_SIZE)
    {
    }

    public KeywordTokenizer(int bufferSize)
    {
        Init();
        if (bufferSize > MAX_TOKEN_LENGTH_LIMIT || bufferSize <= 0)
        {
            throw new ArgumentException("maxTokenLen must be greater than 0 and less than " + MAX_TOKEN_LENGTH_LIMIT + " passed: " + bufferSize);
        }

        termAtt.ResizeBuffer(bufferSize);
    }

    public KeywordTokenizer(AttributeFactory factory, int bufferSize) : base(factory)
    {
        Init();
        if (bufferSize > MAX_TOKEN_LENGTH_LIMIT || bufferSize <= 0)
        {
            throw new ArgumentException("maxTokenLen must be greater than 0 and less than " + MAX_TOKEN_LENGTH_LIMIT + " passed: " + bufferSize);
        }

        termAtt.ResizeBuffer(bufferSize);
    }
    private void Init()
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
    }

    public override bool IncrementToken()
    {
        if (!done)
        {
            ClearAttributes();
            done = true;
            int upto = 0;
            char[] buffer = termAtt.Buffer();
            while (true)
            {
                int length = input.Read(buffer, upto, buffer.Length - upto);
                if (length == -1)
                    break;
                upto += length;
                if (upto == buffer.Length)
                    buffer = termAtt.ResizeBuffer(1 + buffer.Length);
            }

            termAtt.SetLength(upto);
            finalOffset = CorrectOffset(upto);
            offsetAtt.SetOffset(CorrectOffset(0), finalOffset);
            return true;
        }

        return false;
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
        this.done = false;
    }
}