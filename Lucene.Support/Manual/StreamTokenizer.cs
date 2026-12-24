using System.Text;

namespace Lucene.Support;

/// <summary>
/// Java's StreamTokenizer after resetSyntax(): words, white space, comments to the end of the line, and every other character for
/// itself. No numbers and no quotes, which nobody here asks for
/// </summary>
public sealed class StreamTokenizer(TextReader reader)
{
    public const int TokenType_EndOfStream = -1;
    public const int TokenType_EndOfLine = '\n';
    public const int TokenType_Number = -2;
    public const int TokenType_Word = -3;

    private enum Kind : byte { Ordinary, White, Word, Comment }

    private readonly Kind[] kinds = new Kind[256];
    private readonly StringBuilder word = new();
    private bool pushedBack;

    public int TokenType { get; private set; } = -4; // no token yet
    public string? StringValue { get; private set; }
    public int LineNumber { get; private set; } = 1;

    public void ResetSyntax() => Array.Clear(kinds);
    public void WordChars(int low, int high) => kinds.AsSpan(low, high - low + 1).Fill(Kind.Word);
    public void WhitespaceChars(int low, int high) => kinds.AsSpan(low, high - low + 1).Fill(Kind.White);
    public void CommentChar(int c) => kinds[c] = Kind.Comment;
    public void PushBack() => pushedBack = TokenType != -4;

    private Kind KindOf(int c) => c < 256 ? kinds[c] : Kind.Word;

    public int NextToken()
    {
        if (pushedBack)
        {
            pushedBack = false;
            return TokenType;
        }

        StringValue = null;
        while (reader.Peek() is >= 0 and int c)
        {
            switch (KindOf(c))
            {
                case Kind.White:
                    reader.Read();
                    if (c == '\r' && reader.Peek() == '\n')
                        reader.Read();
                    if (c is '\r' or '\n')
                        LineNumber++;
                    continue;
                case Kind.Comment:
                    while (reader.Peek() is >= 0 and not ('\n' or '\r'))
                        reader.Read();
                    continue;
                case Kind.Word:
                    word.Clear();
                    while (reader.Peek() is >= 0 and int next && KindOf(next) == Kind.Word)
                        word.Append((char)reader.Read());
                    StringValue = word.ToString();
                    return TokenType = TokenType_Word;
                default:
                    return TokenType = reader.Read();
            }
        }

        return TokenType = TokenType_EndOfStream;
    }
}
