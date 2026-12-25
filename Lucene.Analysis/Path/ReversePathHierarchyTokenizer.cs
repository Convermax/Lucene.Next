using System.Text;
using Lucene.Analysis.TokenAttributes;
using Lucene.Internal.Hppc;
using Lucene.Util;

namespace Lucene.Analysis.Path;

/// <summary>
/// <para>
/// Tokenizer for domain-like hierarchies.
/// </para>
/// <para>
/// Take something like:
/// </para>
/// <code>
/// www.site.co.uk
/// </code>
/// <para>
/// and make:
/// </para>
/// <code>
/// www.site.co.uk
/// site.co.uk
/// co.uk
/// uk
/// </code>
/// </summary>
[IgnoreRandomChains(reason: "broken offsets")]
public class ReversePathHierarchyTokenizer : Tokenizer
{
    public ReversePathHierarchyTokenizer() : this(DEFAULT_BUFFER_SIZE, DEFAULT_DELIMITER, DEFAULT_DELIMITER, DEFAULT_SKIP)
    {
    }

    public ReversePathHierarchyTokenizer(int skip) : this(DEFAULT_BUFFER_SIZE, DEFAULT_DELIMITER, DEFAULT_DELIMITER, skip)
    {
    }

    public ReversePathHierarchyTokenizer(int bufferSize, char delimiter) : this(bufferSize, delimiter, delimiter, DEFAULT_SKIP)
    {
    }

    public ReversePathHierarchyTokenizer(char delimiter, char replacement) : this(DEFAULT_BUFFER_SIZE, delimiter, replacement, DEFAULT_SKIP)
    {
    }

    public ReversePathHierarchyTokenizer(int bufferSize, char delimiter, char replacement) : this(bufferSize, delimiter, replacement, DEFAULT_SKIP)
    {
    }

    public ReversePathHierarchyTokenizer(char delimiter, int skip) : this(DEFAULT_BUFFER_SIZE, delimiter, delimiter, skip)
    {
    }

    public ReversePathHierarchyTokenizer(char delimiter, char replacement, int skip) : this(DEFAULT_BUFFER_SIZE, delimiter, replacement, skip)
    {
    }

    public ReversePathHierarchyTokenizer(AttributeFactory factory, char delimiter, char replacement, int skip) : this(factory, DEFAULT_BUFFER_SIZE, delimiter, replacement, skip)
    {
    }

    public ReversePathHierarchyTokenizer(int bufferSize, char delimiter, char replacement, int skip) : this(DEFAULT_TOKEN_ATTRIBUTE_FACTORY, bufferSize, delimiter, replacement, skip)
    {
    }

    public ReversePathHierarchyTokenizer(AttributeFactory factory, int bufferSize, char delimiter, char replacement, int skip) : base(factory)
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
        resultTokenBuffer = new char[bufferSize];
        delimiterPositions = new IntArrayList(bufferSize / 10);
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
    private int endPosition = 0;
    private int finalOffset = 0;
    private int skipped = 0;
    private StringBuilder resultToken;
    private IntArrayList delimiterPositions;
    private int delimitersCount = -1;
    private char[] resultTokenBuffer;
    public override bool IncrementToken()
    {
        ClearAttributes();
        if (delimitersCount == -1)
        {
            int length = 0;
            delimiterPositions.Add(0);
            while (true)
            {
                int c = input.Read();
                if (c < 0)
                {
                    break;
                }

                length++;
                if (c == delimiter)
                {
                    delimiterPositions.Add(length);
                    resultToken.Append(replacement);
                }
                else
                {
                    resultToken.Append((char)c);
                }
            }

            delimitersCount = delimiterPositions.Count();
            if (delimiterPositions[delimitersCount - 1] < length)
            {
                delimiterPositions.Add(length);
                delimitersCount++;
            }

            if (resultTokenBuffer.Length < resultToken.Length)
            {
                resultTokenBuffer = new char[resultToken.Length];
            }

            resultToken.GetChars(0, resultToken.Length, resultTokenBuffer, 0);
            resultToken.SetLength(0);
            int idx = delimitersCount - 1 - skip;
            if (idx >= 0)
            {
                // otherwise it's ok, because we will skip and return false
                endPosition = delimiterPositions[idx];
            }

            finalOffset = CorrectOffset(length);
        }

        posIncAtt.SetPositionIncrement(1);
        while (skipped < delimitersCount - skip - 1)
        {
            int start = delimiterPositions[skipped];
            termAtt.CopyBuffer(resultTokenBuffer, start, endPosition - start);
            offsetAtt.SetOffset(CorrectOffset(start), CorrectOffset(endPosition));
            skipped++;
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
        resultToken.SetLength(0);
        finalOffset = 0;
        endPosition = 0;
        skipped = 0;
        delimitersCount = -1;
        delimiterPositions.Clear();
    }
}
