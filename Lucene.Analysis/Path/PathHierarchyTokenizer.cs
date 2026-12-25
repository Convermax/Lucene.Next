using System.Text;
using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis.Path;

/// <summary>
/// <para>
/// Tokenizer for path-like hierarchies.
/// </para>
/// <para>
/// Take something like:
/// </para>
/// <code>
///  /something/something/else
/// </code>
/// <para>
/// and make:
/// </para>
/// <code>
///  /something
///  /something/something
///  /something/something/else
/// </code>
/// </summary>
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
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        offsetAtt = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
        posIncAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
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
    private readonly ICharTermAttribute termAtt;
    private readonly IOffsetAttribute offsetAtt;
    private readonly IPositionIncrementAttribute posIncAtt;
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
                        resultToken.Append(termAtt.Buffer, 0, length);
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
                    termAtt.Append(c == delimiter ? replacement : (char)c);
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
                        termAtt.Append((char)c);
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
        resultToken.Append(termAtt.Buffer, 0, length);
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
