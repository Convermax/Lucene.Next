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

namespace Lucene.Analysis.Path;
[IgnoreRandomChains(reason: "broken offsets")]
public class PathHierarchyTokenizer : Tokenizer
{
    public PathHierarchyTokenizer() : this(DEFAULT_BUFFER_SIZE, DEFAULT_DELIMITER, DEFAULT_DELIMITER, DEFAULT_SKIP)
    {
    }

    public PathHierarchyTokenizer(int skip) : this(DEFAULT_BUFFER_SIZE, DEFAULT_DELIMITER, DEFAULT_DELIMITER, skip)
    {
    }

    public PathHierarchyTokenizer(int bufferSize, char delimiter) : this(bufferSize, delimiter, delimiter, DEFAULT_SKIP)
    {
    }

    public PathHierarchyTokenizer(char delimiter, char replacement) : this(DEFAULT_BUFFER_SIZE, delimiter, replacement, DEFAULT_SKIP)
    {
    }

    public PathHierarchyTokenizer(char delimiter, char replacement, int skip) : this(DEFAULT_BUFFER_SIZE, delimiter, replacement, skip)
    {
    }

    public PathHierarchyTokenizer(AttributeFactory factory, char delimiter, char replacement, int skip) : this(factory, DEFAULT_BUFFER_SIZE, delimiter, replacement, skip)
    {
    }

    public PathHierarchyTokenizer(int bufferSize, char delimiter, char replacement, int skip) : this(DEFAULT_TOKEN_ATTRIBUTE_FACTORY, bufferSize, delimiter, replacement, skip)
    {
    }

    public PathHierarchyTokenizer(AttributeFactory factory, int bufferSize, char delimiter, char replacement, int skip) : base(factory)
    {

        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        posIncAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        if (bufferSize < 0)
        {
            throw new ArgumentException("bufferSize cannot be negative");
        }

        if (skip < 0)
        {
            throw new ArgumentException("skip cannot be negative");
        }

        termAtt.ResizeBuffer(bufferSize);
        this.delimiter = delimiter;
        this.replacement = replacement;
        this.skip = skip;
        resultToken = new StringBuilder(bufferSize);
    }

    private static readonly int DEFAULT_BUFFER_SIZE = 1024;
    public static readonly char DEFAULT_DELIMITER = '/';
    public static readonly int DEFAULT_SKIP = 0;
    private readonly char delimiter;
    private readonly char replacement;
    private readonly int skip;
    private readonly CharTermAttribute termAtt;
    private readonly OffsetAttribute offsetAtt;
    private readonly PositionIncrementAttribute posIncAtt;
    private int startPosition = 0;
    private int skipped = 0;
    private bool endDelimiter = false;
    private StringBuilder resultToken;
    private int charsRead = 0;
    public override bool IncrementToken()
    {
        ClearAttributes();
        termAtt.Append(resultToken);
        posIncAtt.SetPositionIncrement(1);
        int length = 0;
        bool added = false;
        if (endDelimiter)
        {
            termAtt.Append(replacement);
            length++;
            endDelimiter = false;
            added = true;
        }

        while (true)
        {
            int c = input.Read();
            if (c >= 0)
            {
                charsRead++;
            }
            else
            {
                if (skipped > skip)
                {
                    length += resultToken.Length;
                    termAtt.SetLength(length);
                    offsetAtt.SetOffset(CorrectOffset(startPosition), CorrectOffset(startPosition + length));
                    if (added)
                    {
                        resultToken.SetLength(0);
                        resultToken.Append(termAtt.Buffer(), 0, length);
                    }

                    return added;
                }
                else
                {
                    return false;
                }
            }

            if (!added)
            {
                added = true;
                skipped++;
                if (skipped > skip)
                {
                    termAtt.Append(c == delimiter ? replacement : (char)(c));
                    length++;
                }
                else
                {
                    startPosition++;
                }
            }
            else
            {
                if (c == delimiter)
                {
                    if (skipped > skip)
                    {
                        endDelimiter = true;
                        break;
                    }

                    skipped++;
                    if (skipped > skip)
                    {
                        termAtt.Append(replacement);
                        length++;
                    }
                    else
                    {
                        startPosition++;
                    }
                }
                else
                {
                    if (skipped > skip)
                    {
                        termAtt.Append((char)(c));
                        length++;
                    }
                    else
                    {
                        startPosition++;
                    }
                }
            }
        }

        length += resultToken.Length;
        termAtt.SetLength(length);
        offsetAtt.SetOffset(CorrectOffset(startPosition), CorrectOffset(startPosition + length));
        resultToken.SetLength(0);
        resultToken.Append(termAtt.Buffer(), 0, length);
        return true;
    }

    public override void End()
    {
        base.End();
        // set final offset
        int finalOffset = CorrectOffset(charsRead);
        offsetAtt.SetOffset(finalOffset, finalOffset);
    }

    public override void Reset()
    {
        base.Reset();
        resultToken.SetLength(0);
        charsRead = 0;
        endDelimiter = false;
        skipped = 0;
        startPosition = 0;
    }
}