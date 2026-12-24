using System.Text.RegularExpressions;

/// <summary>
/// What a piece of Java is. The order is that of the groups in the pattern of <see cref="Java"/>; Raw is for text that a translator writes itself.
/// </summary>
enum Kind { None, Space, NewLine, DocComment, BlockComment, LineComment, TextBlock, String, Char, Number, Name, Operator, Raw }

/// <summary>A piece of Java, with what a translator has to know about the place where it stood.</summary>
sealed class Token(Kind kind, string text, bool first = false, bool blank = false, int line = 0)
{
    public Kind Kind = kind;
    public string Text = text;

    /// <summary>Whether it is the first one in its line, and whether an empty line stands before it.</summary>
    public bool First = first, Blank = blank;

    /// <summary>What a translator has found out about it.</summary>
    public string? Mark { get; set; }

    public readonly int Line = line;

    public override string ToString() => Text;
}

static partial class Java
{
    [GeneratedRegex(""""
        \G(?:
          (?<Space>[ \t\r\f]+) | (?<NewLine>\n) | (?<DocComment>/\*\*.*?\*/) | (?<BlockComment>/\*.*?\*/) | (?<LineComment>//[^\n]*)
        | (?<TextBlock>"""\s*\n.*?""") | (?<String>"(?:\\.|[^"\\])*") | (?<Char>'(?:\\.|[^'\\])+')
        | (?<Number>0[xX][0-9a-fA-F_]+[lL]? | 0[bB][01_]+[lL]? | (?:\d[\d_]*\.?[\d_]*|\.\d[\d_]*)(?:[eE][+-]?\d+)?[fFdDlL]?)
        | (?<Name>[A-Za-z_$][\w$]*)
        | (?<Operator>>>>=|<<=|>>=|>>>|\.\.\.|->|::|\+\+|--|&&|\|\||[-+*/%&|^!=<>]=|<<|>>|[-+*/%&|^!~=<>?:;,.(){}\[\]@])
        )
        """", RegexOptions.IgnorePatternWhitespace | RegexOptions.Singleline)]
    private static partial Regex Pattern { get; }

    /// <summary>The pieces of a text, without the white space between them.</summary>
    public static List<Token> Scan(string java)
    {
        List<Token> found = [];
        int newLines = 1, line = 1;
        for (int at = 0; at < java.Length;)
        {
            Match match = Pattern.Match(java, at);
            if (!match.Success) throw new FormatException($"line {line} cannot be read: {java[at..Math.Min(java.Length, at + 40)]}");
            at += match.Length;
            Kind kind = (Kind)Enumerable.Range(1, match.Groups.Count - 1).First(group => match.Groups[group].Success);
            if (kind == Kind.NewLine) newLines++;
            else if (kind != Kind.Space)
            {
                found.Add(new(kind, match.Value, first: newLines > 0, blank: newLines > 1, line));
                newLines = 0;
            }

            line += match.ValueSpan.Count('\n');
        }

        return found;
    }

    /// <summary>The place of the bracket that closes the one at a place.</summary>
    public static int Close(this List<Token> tokens, int at, string open = "(", string close = ")")
    {
        for (int i = at, depth = 0; i < tokens.Count; i++)
        {
            if (tokens[i].Kind != Kind.Operator) continue;
            if (tokens[i].Text == open) depth++;
            else if (tokens[i].Text == close && --depth == 0) return i;
        }

        throw new FormatException($"line {tokens[at].Line}: {open} is never closed: {string.Join(' ', tokens.Skip(at).Take(12))}");
    }
}
