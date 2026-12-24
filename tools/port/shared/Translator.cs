using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Types = System.Collections.Immutable.ImmutableDictionary<string, Declared>;

/// <summary>What a declaration says: the type without arguments, whether it is an array, and the type as it is written.</summary>
readonly record struct Declared(string Type, bool IsArray, string Full);

/// <summary>What a body belongs to: a class with a base, one without, an anonymous one (whose base may be an interface), and so on.</summary>
enum Body { Code, Class, Plain, Sealed, SealedPlain, Interface, Enum }

/// <summary>An anonymous class that was taken out of the code, to be written after the member that creates it.</summary>
sealed record Lifted(string Name, List<Token> Base, List<Token> Arguments, List<Token> Members, List<(string Type, string Name)> Captured);

/// <summary>Short ways to make tokens and to look at a list of them.</summary>
static class TokenList
{
    public static Token Name(string text, bool first = false, bool blank = false) => new(Kind.Name, text, first, blank);

    public static Token Operator(string text, bool first = false) => new(Kind.Operator, text, first);

    public static Token Copy(this Token token) => new(token.Kind, token.Text);

    public static IEnumerable<Token> Copies(this IEnumerable<Token> tokens) => tokens.Select(Copy);

    public static bool IsComment(this Token token) => token.Kind is Kind.DocComment or Kind.LineComment or Kind.BlockComment;

    /// <summary>The token at a place; a place before the first counts from the end.</summary>
    public static Token At(this List<Token> tokens, int at) => tokens[at < 0 ? tokens.Count + at : at];

    /// <summary>The part between two places, however far they are outside of the list; negative places count from the end.</summary>
    public static List<T> Between<T>(this List<T> list, int from, int to = int.MaxValue)
    {
        from = Math.Clamp(from < 0 ? from + list.Count : from, 0, list.Count);
        to = Math.Clamp(to < 0 ? to + list.Count : to, 0, list.Count);
        return to > from ? list.GetRange(from, to - from) : [];
    }

    /// <summary>Puts other elements where the part between two places is.</summary>
    public static void Splice<T>(this List<T> list, int from, int to, IEnumerable<T> elements)
    {
        List<T> inserted = [.. elements];
        from = Math.Clamp(from, 0, list.Count);
        to = Math.Clamp(to, from, list.Count);
        list.RemoveRange(from, to - from);
        list.InsertRange(from, inserted);
    }

    /// <summary>Whether the tokens from a place on have these texts.</summary>
    public static bool Reads(this List<Token> tokens, int at, params ReadOnlySpan<string> texts)
    {
        if (at < 0 || at + texts.Length > tokens.Count) return false;
        for (int i = 0; i < texts.Length; i++)
        {
            if (tokens[at + i].Text != texts[i]) return false;
        }

        return true;
    }

    /// <summary>How an operator changes the depth of the brackets.</summary>
    public static int Nesting(string text, string open = "([{", string close = ")]}") =>
        text.Length != 1 ? 0 : open.Contains(text[0]) ? 1 : close.Contains(text[0]) ? -1 : 0;
}

/// <summary>The names in sight while the tokens go by: each <see cref="Step"/> takes the next one.</summary>
sealed class Scope(List<Token> tokens, Types types)
{
    private readonly SortedDictionary<int, Declared> declarations = Declarations.Places(tokens);
    private readonly List<(Types Types, int Depth, Types? Before, bool Given)> saved = [];
    private Types current = types;
    private Types before = types; // without the parameters of the member that is being read
    private bool given; // an = in the statement so far: a brace in it does not end what it declares
    private int depth, next;

    public Types Step(int to)
    {
        while (next <= to)
        {
            int at = next++;
            Token token = tokens[at];
            if (declarations.TryGetValue(at, out Declared declared)) current = current.SetItem(token.Text, declared);
            if (token.Kind != Kind.Operator) continue;
            switch (token.Text)
            {
                case "(":
                    depth++;
                    break;
                case ")":
                    depth--;
                    break;
                case "{":
                    bool inner = given || depth > 0; // an array, a lambda or an anonymous class
                    saved.Add((inner ? current : before, depth, inner ? before : null, given));
                    (before, depth, given) = (current, 0, false);
                    break;
                case "}" when saved.Count > 0:
                    var outer = saved[^1];
                    saved.RemoveAt(saved.Count - 1);
                    (current, depth, given) = (outer.Types, outer.Depth, outer.Given);
                    before = outer.Before ?? current;
                    break;
                case "=" when depth == 0:
                    given = true;
                    break;
                case ";" when depth == 0:
                    (before, given) = (current, false);
                    break;
            }
        }

        return current;
    }
}

/// <summary>What a piece of code declares.</summary>
static class Declarations
{
    private static readonly HashSet<string> Primitives = ["int", "long", "float", "double", "byte", "short", "char", "boolean"];

    public static bool IsPrimitive(string name) => Primitives.Contains(name);

    /// <summary>The names a snippet declares, with their types: the first of a name counts.</summary>
    public static Types Of(List<Token> tokens)
    {
        Dictionary<string, Declared> types = [];
        foreach (var (at, declared) in Places(tokens)) types.TryAdd(tokens[at].Text, declared);
        foreach (var (name, declared) in Methods(tokens)) types[name + "("] = declared;
        return types.ToImmutableDictionary();
    }

    /// <summary>The methods a text declares, by their C# names, with the types they return; one with two types counts as unknown.</summary>
    private static Dictionary<string, Declared> Methods(List<Token> t)
    {
        Dictionary<string, Declared> found = [];
        for (int i = 1; i < t.Count - 1; i++)
        {
            Token previous = t[i - 1];
            if (t[i].Kind != Kind.Name || t[i + 1].Text != "(" || Translator.IsStatementWord(t[i].Text)) continue;
            bool typed = previous.Kind == Kind.Name && !Translator.IsStatementWord(previous.Text) && !Translator.IsModifier(previous.Text)
                || previous is { Mark: "gen", Text: ">" } || previous.Text == "]";
            if (!typed) continue;
            int k = i - 1, depth = 0;
            bool array = false;
            while (k > 0 && t[k].Text is "]" or "[") (k, array) = (k - 1, true);
            while (k > 0 && (depth != 0 || t[k].Text == ">"))
            {
                depth += TokenList.Nesting(t[k].Text, ">", "<");
                k--;
            }

            if (t[k].Kind != Kind.Name || t[k].Text == "new" || k != 0 && t[k - 1].Text == "new") continue;
            string name = Translator.Capitalized(t[i].Text);
            Declared declared = new(t[k].Text, array, string.Concat(t.Between(k, i)));
            bool agrees = !found.TryGetValue(name, out Declared other) || other.Type == declared.Type && other.IsArray == declared.IsArray;
            found[name] = agrees ? declared : new("call", false, "");
        }

        return found;
    }

    /// <summary>The place of each name a snippet declares, with its type.</summary>
    public static SortedDictionary<int, Declared> Places(List<Token> t)
    {
        SortedDictionary<int, Declared> types = [];
        for (int i = 0; i < t.Count - 1; i++)
        {
            if (t[i].Kind != Kind.Name || !(IsPrimitive(t[i].Text) || char.IsUpper(t[i].Text[0]))) continue;
            int k = i + 1;
            if (t[k] is { Text: "<", Mark: "gen" }) k = t.Close(k, "<", ">") + 1;
            bool array = false;
            while (k + 1 < t.Count && t[k].Text == "[" && t[k + 1].Text == "]") (k, array) = (k + 2, true);
            if (k + 1 < t.Count && t[k].Text == "...") (k, array) = (k + 1, true);
            if (k + 1 >= t.Count || t[k].Kind != Kind.Name || Translator.IsStatementWord(t[k].Text) || t[k + 1].Text is not ("=" or ";" or "," or ")" or ":"))
            {
                continue;
            }

            int start = i;
            while (start > 1 && t[start - 1].Text == "." && t[start - 2].Kind == Kind.Name && char.IsUpper(t[start - 2].Text[0])) start -= 2; // Outer.Inner
            types[k] = new(t[i].Text, array, string.Concat(t.Between(start, k)));
            while (k + 3 < t.Count && t[k + 1].Text == "," && t[k + 2].Kind == Kind.Name && t[k + 3].Text is "," or ";" or "=")
            {
                k += 2;
                types[k] = new(t[i].Text, array, array ? t[i].Text + "[]" : t[i].Text);
            }
        }

        return types;
    }

    /// <summary>
    /// For a place inside a class body: the names declared before it in its member, the fields of the class, and its name; no
    /// fields where the member is static. Tokens without a class around them are the body of one.
    /// </summary>
    public static (Types Local, Types Fields, string Outer) Around(List<Token> t, int i, string name)
    {
        var (start, outer) = EnclosingClass(t, i, name);
        int member = start;
        for (int k = start; k < t.Count;)
        {
            if (t[k].Text is "{" or "(")
            {
                int end = Skip(t, k);
                if (k < i && i <= end) break;
                if (t[k].Text == "{") member = end + 1;
                k = end + 1;
                continue;
            }

            if (t[k].Text == "}" || k >= i) break;
            if (t[k].Text == ";") member = k + 1;
            k++;
        }

        // the class body without what stands in brackets
        List<Token> flat = [];
        for (int k = start; k < t.Count && t[k].Text != "}";)
        {
            if (t[k].Text is "{" or "(")
            {
                k = Skip(t, k) + 1;
                if (t[k - 1].Text == "}") flat.Add(TokenList.Operator(";"));
                continue;
            }

            flat.Add(t[k++]);
        }

        List<Token> own = t.Between(member, i);
        bool isStatic = own.TakeWhile(x => x.Text is not ("(" or "{" or "=")).Any(x => x.Text == "static");
        Dictionary<string, Declared> fields = [];
        List<Token> statement = [];
        foreach (Token token in flat)
        {
            if (token.Text != ";")
            {
                statement.Add(token);
                continue;
            }

            if (!statement.Any(x => x.Text == "static"))
            {
                foreach (var (field, declared) in Of([.. statement, token])) fields[field] = declared;
            }

            statement = [];
        }

        Types local = new Scope(own, Types.Empty).Step(i - member - 1);
        return (local, isStatic ? Types.Empty : fields.ToImmutableDictionary(), outer);
    }

    private static int Skip(List<Token> t, int at) => t.Close(at, t[at].Text, t[at].Text == "{" ? "}" : ")");

    /// <summary>Where the body of the class around a place begins, and the name of that class.</summary>
    private static (int Start, string Name) EnclosingClass(List<Token> t, int i, string name)
    {
        List<int> opens = [];
        for (int j = i - 1, depth = 0; j >= 0; j--)
        {
            if (t[j].Text == "}") depth++;
            else if (t[j].Text == "{")
            {
                if (depth > 0) depth--;
                else opens.Add(j);
            }
        }

        foreach (int open in opens)
        {
            int k = open - 1;
            while (k >= 0 && t[k].Text is not (";" or "{" or "}")) k--;
            for (int head = k + 1; head < open; head++)
            {
                if (t[head].Text is "class" or "interface" or "enum" or "record" && t[head + 1].Kind == Kind.Name) return (open + 1, t[head + 1].Text);
            }
        }

        return (0, name);
    }
}

/// <summary>Puts the tokens into lines.</summary>
static partial class Layout
{
    private static readonly HashSet<string> Control = ["if", "for", "foreach", "while", "switch", "catch", "using", "lock"];

    [GeneratedRegex(@"^(case .*|default|\w+)$")]
    private static partial Regex LabelText { get; }

    [GeneratedRegex(@"^(if|for|foreach|while|using|else if|lock) ?\(")]
    private static partial Regex ControlHead { get; }

    private enum Brace { Block, Lambda, Arms, Init }

    public static List<string> Show(List<Token> t, int level)
    {
        MarkCastsAndSigns(t);
        List<string> lines = [];
        string current = "";
        List<(Brace Kind, int Depth, int Pad)> stack = [(Brace.Block, 0, level)];
        int pad = level, depth = 0, single = 0;
        bool after = false;
        Token? previous = null;

        void Flush()
        {
            if (current.Trim() != "") lines.Add(Indent(pad + single) + current.Trim());
            (current, single) = ("", 0);
        }

        void Open(Brace kind)
        {
            stack.Add((kind, depth, pad));
            Flush();
            lines.Add(Indent(pad) + "{");
            pad++;
            depth = 0;
        }

        for (int i = 0; i < t.Count; i++)
        {
            Token x = t[i];
            Token? n = i + 1 < t.Count ? t[i + 1] : null;
            if (x.IsComment())
            {
                if (x.Kind != Kind.DocComment && !x.First && lines.Count > 0 && current == "") lines[^1] += " " + x.Text;
                else if (depth != 0 || current.Trim() != "")
                {
                    if (x.Kind == Kind.LineComment && current.Trim() != "") current += " /* " + x.Text[2..].Trim() + " */ ";
                    else current += " " + x.Text + " ";
                }
                else
                {
                    if (x.Blank && lines.Count > 0 && lines[^1].Trim() is not ("{" or "")) lines.Add("");
                    IEnumerable<string> text = x.Kind == Kind.DocComment ? Documentation(x.Text) : x.Text.Split('\n');
                    lines.AddRange(text.Select(line => line.Trim() != "" ? Indent(pad) + line.Trim() : ""));
                    after = false;
                }

                continue;
            }

            if (current == "" && depth == 0)
            {
                bool gap = after && x.Text is not ("}" or "else" or "catch" or "finally" or "while" or ")" or ";" or ",")
                    || x.Blank && lines.Count > 0 && lines[^1].Trim() is not ("{" or "") && !lines[^1].Trim().StartsWith("//");
                if (gap && lines.Count > 0 && lines[^1] != "") lines.Add("");
                after = false;
            }

            if (x.Mark == "arms")
            {
                Open(Brace.Arms);
                previous = x;
                continue;
            }

            if (x is { Text: "{", Kind: Kind.Operator })
            {
                string p = previous?.Text ?? "";
                if (p is "=" or "{" or "," or "]" or "(" or "return" || stack[^1].Kind == Brace.Init)
                {
                    bool nested = stack[^1].Kind == Brace.Init && p is "{" or ",";
                    current += p == "=" ? " new[] " : nested ? "new[] " : "";
                    current = current.TrimEnd() + " { ";
                    stack.Add((Brace.Init, depth, pad));
                }
                else Open(p == "=>" ? Brace.Lambda : Brace.Block);

                previous = x;
                continue;
            }

            if (x is { Text: "}", Kind: Kind.Operator })
            {
                if (stack.Count == 0) throw new FormatException("a brace closes that was never opened");
                (Brace kind, depth, int before) = stack[^1];
                stack.RemoveAt(stack.Count - 1);
                previous = x;
                if (kind == Brace.Init)
                {
                    current = current.TrimEnd().TrimEnd(',') + " }";
                    continue;
                }

                Flush();
                pad = before;
                while (lines.Count > 0 && lines[^1] == "") lines.RemoveAt(lines.Count - 1);
                if (kind is Brace.Lambda or Brace.Arms)
                {
                    current = "}";
                    continue;
                }

                lines.Add(Indent(pad) + "}");
                after = true;
                continue;
            }

            if (x is { Text: "(", Kind: Kind.Operator }) depth++;
            else if (x is { Text: ")", Kind: Kind.Operator }) depth--;
            if (x.Text == ":" && depth == 0 && LabelText.IsMatch(current.Trim()) && !current.Contains('?')) x.Mark = "label";
            current += Space(previous, x, current) + x.Text;
            if (x.Text == ";" && depth == 0 && stack[^1].Kind != Brace.Init || x.Text == "," && depth == 0 && stack[^1].Kind == Brace.Arms) Flush();
            else if (x.Mark == "label" || x.Kind == Kind.Raw) Flush();
            else if (x.Text == ")" && depth == 0 && n is not null && n.Text is not ("{" or ";") && ControlHead.IsMatch(current.Trim())
                    && n.Text is not ("." or "&&" or "||" or "?" or "=" or "+" or "-") && n.Kind != Kind.Operator
                || x.Text == "else" && n is not null && n.Text is not ("{" or "if"))
            {
                // a body without braces goes on a line of its own, one step in
                string head = current.Trim();
                Flush();
                single = head.StartsWith("using") && n.Text == "using" ? 0 : 1;
            }

            previous = x;
        }

        Flush();
        return Queries(Chained(Cases(lines)));
    }

    private static string Indent(int levels) => new(' ', 4 * Math.Max(0, levels));

    private static int Depth(string line) => line.Length - line.TrimStart().Length;

    /// <summary>Marks the brackets that close casts, and the signs that stand before what they belong to.</summary>
    private static void MarkCastsAndSigns(List<Token> t)
    {
        for (int i = 0; i < t.Count; i++)
        {
            Token x = t[i];
            if (x is { Text: "(", Kind: Kind.Operator } && i + 2 < t.Count)
            {
                int k = t.Close(i);
                List<Token> inner = t.Between(i + 1, k);
                if (inner.Count > 0 && inner.All(y => y.Kind == Kind.Name || y.Text is "." or "[" or "]" or "<" or ">" or ",") && k + 1 < t.Count
                    && (i == 0 || t[i - 1].Kind == Kind.Operator && t[i - 1].Text is not (")" or "]") || t[i - 1].Text is "return" or "case" or "throw"))
                {
                    Token n = t[k + 1];
                    string name = inner[0].Text;
                    if (n.Text == "where") continue;
                    bool type = Declarations.IsPrimitive(name) || name is "bool" or "string" or "object"
                        || char.IsUpper(name[0])
                        && (n.Kind is Kind.Name or Kind.String or Kind.Number or Kind.Char && n.Text is not ("is" or "in") || n.Text == "(");
                    if (type && (n.Kind is Kind.Name or Kind.Number or Kind.String or Kind.Char || n.Text is "(" or "-" or "!" or "~")) t[k].Mark = "cast";
                }
            }

            if (x.Text is "-" or "+" or "!" or "~"
                && (i == 0 || t[i - 1].Kind == Kind.Operator && t[i - 1].Text is not (")" or "]") && t[i - 1].Mark != "cast"
                    || t[i - 1].Mark == "cast" || t[i - 1].Text is "return" or "case" or "=>"))
            {
                x.Mark = "unary";
            }
        }
    }

    /// <summary>What stands between two tokens of a line.</summary>
    private static string Space(Token? a, Token b, string line)
    {
        if (a is null || line == "" || line.EndsWith(' ')) return "";
        string x = a.Text, y = b.Text;
        if (a.Mark == "gen" && x == "<" || b.Mark == "gen" || a.Mark is "cast" or "unary") return "";
        if (x is "(" or "[" or "." or "!" or "~" or "@" || y is ")" or "]" or "," or ";" or "." or "[" or "[]") return "";
        if (y == "(")
        {
            bool apart = Control.Contains(x) || x is "return" or "throw" or "in" or "is" or "case" or "else" or "=>" or ","
                || a.Kind == Kind.Operator && x is not (")" or "]" or ">");
            return apart ? " " : "";
        }

        if (y is "++" or "--" && (a.Kind == Kind.Name || x is "]" or ")")) return "";
        if (x is "++" or "--" && b.Kind == Kind.Name) return "";
        if (x == "::" || y == "::") return "";
        if (y == ":" && b.Mark == "label") return "";
        return " ";
    }

    [GeneratedRegex(@"^\s*\*? ?")]
    private static partial Regex Margin { get; }

    [GeneratedRegex(@"\n(?=@)")]
    private static partial Regex NextTag { get; }

    /// <summary>A Javadoc comment as C# documentation.</summary>
    private static List<string> Documentation(string comment)
    {
        List<string> lines = [.. comment[3..^2].Split('\n').Select(line => Margin.Replace(line, "").TrimEnd())];
        while (lines.Count > 0 && lines[0] == "") lines.RemoveAt(0);
        while (lines.Count > 0 && lines[^1] == "") lines.RemoveAt(lines.Count - 1);
        int tags = lines.FindIndex(line => line.StartsWith('@'));
        if (tags < 0) tags = lines.Count;
        List<string> found = [];
        if (tags > 0) found = ["/// <summary>", .. lines.Take(tags).Select(line => "/// " + line)];
        while (found.Count > 1 && found[^1] == "/// ") found.RemoveAt(found.Count - 1);
        if (found.Count > 0) found.Add("/// </summary>");
        if (tags == lines.Count) return found;
        foreach (string tag in NextTag.Split(string.Join('\n', lines.Skip(tags))))
        {
            var (name, rest) = Partition(tag);
            rest = rest.Trim();
            var (first, description) = Partition(rest);
            string element = name switch
            {
                "@param" => $"<param name = \"{first}\">{description}</param>",
                "@return" => $"<returns>{rest}</returns>",
                "@throws" => $"<exception cref = \"{first}\">{description}</exception>",
                _ => $"<remarks>{tag.Trim()}</remarks>",
            };
            found.AddRange(element.Split('\n').Select(line => "/// " + line.Trim()));
        }

        return found;
    }

    private static (string Head, string Tail) Partition(string text) => text.Split(' ', 2) is [var head, var tail] ? (head, tail) : (text, "");

    [GeneratedRegex(@"^\s*(?:(?:public|protected|internal|private) )?[A-Z]\w*\(.*\)$")]
    private static partial Regex ConstructorHead { get; }

    [GeneratedRegex(@"^\s*(this|base)(\(.*\));( //.*)?$")]
    private static partial Regex ChainCall { get; }

    /// <summary>this(...) and super(...) at the start of a constructor go into its head; a comment before them stays.</summary>
    private static List<string> Chained(List<string> lines)
    {
        for (int i = 0; i + 2 < lines.Count; i++)
        {
            if (lines[i + 1].Trim() != "{" || !ConstructorHead.IsMatch(lines[i])) continue;
            int k = i + 2;
            while (k < lines.Count - 1 && lines[k].Trim().StartsWith("//")) k++;
            Match call = ChainCall.Match(lines[k]);
            if (!call.Success) continue;
            string keyword = call.Groups[1].Value, arguments = call.Groups[2].Value;
            if (arguments != "()" || keyword == "this") lines[i] += $" : {keyword}{arguments}";
            lines.RemoveAt(k);
            if (lines[k].Trim() == "") lines.RemoveAt(k);
        }

        return lines;
    }

    [GeneratedRegex(@"\bclass \w+[^:]*(?:: ([\w.]+))?")]
    private static partial Regex ClassHead { get; }

    /// <summary>Our Query compares with Equals(Query), its Equals(object) is sealed.</summary>
    private static List<string> Queries(List<string> lines)
    {
        List<(int Depth, bool Query)> inside = [];
        for (int i = 0; i < lines.Count; i++)
        {
            string line = lines[i], text = line.Trim();
            if (text == "") continue;
            int depth = Depth(line);
            while (inside.Count > 0 && depth <= inside[^1].Depth && text != "{") inside.RemoveAt(inside.Count - 1);
            Match head = ClassHead.Match(line);
            if (head.Success && !text.StartsWith("//"))
            {
                inside.Add((depth, head.Groups[1].Value.EndsWith("Query")));
            }
            else if (inside.Count > 0 && inside[^1].Query) lines[i] = Regex.Replace(line, @"(public override bool Equals\()object ", "${1}Query ");
        }

        return lines;
    }

    [GeneratedRegex(@"^(case .*|default):( //.*)?$")]
    private static partial Regex CaseLabel { get; }

    /// <summary>Indents what follows a case label.</summary>
    private static List<string> Cases(List<string> lines)
    {
        List<int> labels = [];
        for (int i = 0; i < lines.Count; i++)
        {
            if (lines[i].Trim() == "") continue;
            int depth = Depth(lines[i]) / 4;
            bool label = CaseLabel.IsMatch(lines[i].Trim());
            while (labels.Count > 0 && depth < labels[^1]) labels.RemoveAt(labels.Count - 1);
            if (label && (labels.Count == 0 || labels[^1] != depth)) labels.Add(depth);
            lines[i] = Indent(labels.Count - (label ? 1 : 0)) + lines[i];
        }

        return lines;
    }
}

/// <summary>
/// Translates a piece of Java into C# in the style of this code. It knows the types of a snippet only from its declarations.
/// One translator keeps what it has learned from one text for the next.
/// </summary>
sealed partial class Translator
{
    /// <summary>Names of ours with a twin that has type arguments: X for Java's X&lt;?&gt;.</summary>
    public HashSet<string> Plain { get; } = [];

    /// <summary>Names of C# interfaces, whose methods are not overridden.</summary>
    public HashSet<string> Interfaces { get; } = [];

    /// <summary>Names of the interfaces that ours has already.</summary>
    public HashSet<string> Existing { get; } = [];

    /// <summary>The names of anonymous classes that are in use.</summary>
    private readonly HashSet<string> taken = [];

    private static readonly Dictionary<string, string> TypeNames = MakeTypeNames();

    private static readonly Dictionary<string, string> Boxed = new()
    {
        ["Integer"] = "int", ["Long"] = "long", ["Float"] = "float", ["Double"] = "double", ["Short"] = "short", ["Byte"] = "sbyte", ["Character"] = "char",
    };

    private static readonly Dictionary<string, string> Constants = new()
    {
        ["MAX_VALUE"] = "MaxValue", ["MIN_VALUE"] = "MinValue", ["POSITIVE_INFINITY"] = "PositiveInfinity", ["NEGATIVE_INFINITY"] = "NegativeInfinity",
        ["NaN"] = "NaN",
    };

    private static readonly Dictionary<string, string> Statics = new()
    {
        ["List.copyOf"] = "ListUtils.CopyOf", ["Column.Density"] = "Column.DensityEnum", ["Density.DENSE"] = "Column.DensityEnum.DENSE",
        ["Density.SPARSE"] = "Column.DensityEnum.SPARSE", ["IOContext.FileOpenHint"] = "object",
        ["Float.floatToIntBits"] = "FloatUtils.FloatToIntBits", ["Float.intBitsToFloat"] = "FloatUtils.IntBitsToFloat",
        ["Float.floatToRawIntBits"] = "FloatUtils.FloatToRawIntBits", ["Double.doubleToLongBits"] = "BitConverter.DoubleToInt64Bits",
        ["Double.longBitsToDouble"] = "BitConverter.Int64BitsToDouble", ["Long.valueOf"] = "(object)", ["VectorScorer.Bulk"] = "VectorScorer.BulkClass",
        ["Bulk.fromRandomScorerDense"] = "VectorScorer.BulkClass.FromRandomScorerDense",
        ["Bulk.fromRandomScorerSparse"] = "VectorScorer.BulkClass.FromRandomScorerSparse",
        ["Long.SIZE"] = "(sizeof(long) * 8)", ["Integer.SIZE"] = "(sizeof(int) * 8)", ["Long.compareUnsigned"] = "LongUtils.CompareUnsigned",
        ["Character.MAX_RADIX"] = "Character.MaxRadix", ["Store.NO"] = "Field.Store.NO", ["Store.YES"] = "Field.Store.YES",
        ["java.util.Arrays.toString"] = "Arrays.ToString", ["ByteOrder.LITTLE_ENDIAN"] = "ByteOrder.LittleEndian",
        ["ByteOrder.BIG_ENDIAN"] = "ByteOrder.BigEndian", ["Float.float16ToFloat"] = "FloatUtils.Float16ToFloat",
        ["Float.floatToFloat16"] = "FloatUtils.FloatToFloat16", ["Integer.compare"] = "Integer.Compare", ["Long.compare"] = "Long.Compare",
        ["Float.compare"] = "FloatUtils.Compare", ["Double.compare"] = "DoubleUtils.Compare", ["Integer.parseInt"] = "int.Parse",
        ["Long.parseLong"] = "long.Parse", ["Short.parseShort"] = "short.Parse", ["Integer.toString"] = "JavaText.Format",
        ["Long.toString"] = "JavaText.Format", ["String.valueOf"] = "JavaText.Format", ["Float.isNaN"] = "float.IsNaN",
        ["Double.isNaN"] = "double.IsNaN", ["Float.isFinite"] = "float.IsFinite", ["Double.isFinite"] = "double.IsFinite",
        ["Math.nextUp"] = "MathUtils.NextUp", ["Math.nextDown"] = "MathUtils.NextDown", ["Math.round"] = "MathUtils.Round",
        ["Math.toIntExact"] = "MathUtils.ToIntExact", ["Math.ceilDiv"] = "MathUtils.CeilDiv", ["Math.floorDiv"] = "MathUtils.FloorDiv",
        ["Math.floorMod"] = "MathUtils.FloorMod", ["Math.abs"] = "Math.Abs", ["Math.ceil"] = "Math.Ceiling",
        ["Character.toLowerCase"] = "CharUtils.ToLower", ["Character.toUpperCase"] = "CharUtils.ToUpper", ["System.nanoTime"] = "JavaSystem.NanoTime",
        ["System.currentTimeMillis"] = "JavaSystem.CurrentTimeMillis", ["System.arraycopy"] = "Array.Copy", ["List.of"] = "ListUtils.Of",
        ["Arrays.asList"] = "Arrays.AsList", ["Arrays.equals"] = "Arrays.Equals", ["Arrays.toString"] = "Arrays.ToString",
        ["Arrays.fill"] = "Arrays.Fill", ["Arrays.sort"] = "Arrays.Sort", ["Arrays.copyOf"] = "Arrays.CopyOf",
        ["Arrays.copyOfRange"] = "Arrays.CopyOfRange", ["Arrays.stream"] = "Arrays.Stream", ["Arrays.hashCode"] = "Arrays.GetHashCode",
        ["Thread.sleep"] = "Thread.Sleep", ["Thread.currentThread"] = "Thread.CurrentThread",
    };

    private static readonly Dictionary<string, string> MethodNames = new()
    {
        ["asShortBuffer"] = "AsShortBuffer", ["asIntBuffer"] = "AsIntBuffer", ["asLongBuffer"] = "AsLongBuffer", ["asFloatBuffer"] = "AsFloatBuffer",
        ["close"] = "Dispose", ["iterator"] = "GetEnumerator", ["hashCode"] = "GetHashCode", ["getClass"] = "GetType", ["toArray"] = "ToArray",
        // JavaCC and JFlex write these in the style of C
        ["add_escapes"] = "AddEscapes", ["enable_tracing"] = "EnableTracing", ["disable_tracing"] = "DisableTracing", ["trace_enabled"] = "TraceEnabled",
        ["jj_consume_token"] = "JjConsumeToken", ["jj_scan_token"] = "JjScanToken", ["jj_ntk_f"] = "JjNtkF", ["jj_save"] = "JjSave",
        ["jj_add_error_token"] = "JjAddErrorToken", ["jj_rescan_token"] = "JjRescanToken",
        ["zzUnpackcmap_top"] = "ZzUnpackcmapTop", ["zzUnpackcmap_blocks"] = "ZzUnpackcmapBlocks",
    };

    private static readonly HashSet<string> Keywords =
    [
        .. "in out ref is as object string params delegate operator event lock base fixed checked unchecked decimal using namespace internal".Split(),
        .. "virtual override readonly struct uint ulong ushort sbyte typeof sizeof stackalloc explicit implicit extern goto foreach unsafe".Split(),
    ];

    private static readonly HashSet<string> StatementWords =
        [.. "if for while switch catch return new throw else do try synchronized case instanceof assert super this".Split()];

    private static readonly HashSet<string> Modifiers =
        [.. "public protected private static final abstract native transient volatile synchronized default sealed".Split()];

    private static readonly HashSet<string> Maps =
        ["Map", "HashMap", "LinkedHashMap", "TreeMap", "SortedMap", "NavigableMap", "ConcurrentHashMap", "ConcurrentMap"];

    private static readonly HashSet<string> Collections =
        [.. Maps, "List", "ArrayList", "Set", "HashSet", "Collection", "LinkedHashSet", "TreeSet", "Deque", "ArrayDeque", "Queue"];

    private static readonly HashSet<string> References = ["BytesRef", "CharsRef", "IntsRef", "LongsRef"];

    /// <summary>Java's functional interfaces, each with its method; the ones found in a text are added.</summary>
    private readonly Dictionary<string, string> delegates = new()
    {
        ["QueryTimeout"] = "shouldExit", ["DocMap"] = "get", ["LongUnaryOperator"] = "applyAsLong", ["IntUnaryOperator"] = "applyAsInt",
        ["IntSupplier"] = "getAsInt", ["BooleanSupplier"] = "getAsBoolean", ["ByteArrayComparator"] = "compare", ["ByteArrayPredicate"] = "test",
        ["FloatToFloatFunction"] = "apply", ["Runnable"] = "run", ["IORunnable"] = "run", ["Supplier"] = "get", ["IOSupplier"] = "get",
        ["Callable"] = "call", ["Function"] = "apply", ["IOFunction"] = "apply", ["BiFunction"] = "apply", ["UnaryOperator"] = "apply",
        ["IntFunction"] = "apply", ["LongFunction"] = "apply", ["IntToIntFunction"] = "apply", ["Consumer"] = "accept", ["BiConsumer"] = "accept",
        ["IOConsumer"] = "accept", ["IOIntConsumer"] = "accept", ["LongConsumer"] = "accept", ["Predicate"] = "test", ["BiPredicate"] = "test",
        ["IntPredicate"] = "test", ["LongPredicate"] = "test", ["LongSupplier"] = "getAsLong", ["ToIntFunction"] = "applyAsInt",
        ["ToLongFunction"] = "applyAsLong", ["ToDoubleFunction"] = "applyAsDouble", ["IntToLongFunction"] = "applyAsLong",
        ["DoubleToLongFunction"] = "applyAsLong",
    };

    private static Dictionary<string, string> MakeTypeNames()
    {
        Dictionary<string, string> types = new()
        {
            ["NoSuchFileException"] = "FileNotFoundException", ["FileOpenHint"] = "object", ["UncheckedIOException"] = "IOException",
            ["LongUnaryOperator"] = "Func<long, long>", ["IntUnaryOperator"] = "Func<int, int>", ["IntSupplier"] = "Func<int>",
            ["BooleanSupplier"] = "Func<bool>", ["ShortBuffer"] = "ShortBuffer", ["IntBuffer"] = "IntBuffer", ["LongBuffer"] = "LongBuffer",
            ["FloatBuffer"] = "SingleBuffer", ["boolean"] = "bool", ["String"] = "string", ["Object"] = "object", ["byte"] = "byte",
            ["Integer"] = "int", ["Long"] = "long", ["Float"] = "float", ["Double"] = "double", ["Boolean"] = "bool", ["Byte"] = "byte",
            ["Short"] = "short", ["Character"] = "char", ["List"] = "IList", ["ArrayList"] = "List", ["ConcurrentHashMap"] = "ConcurrentDictionary",
            ["ConcurrentMap"] = "ConcurrentDictionary", ["Map"] = "Dictionary", ["HashMap"] = "Dictionary", ["Set"] = "HashSet",
            ["Collection"] = "ICollection", ["Deque"] = "ArrayDeque", ["Iterator"] = "IEnumerator", ["Iterable"] = "IEnumerable", ["Comparator"] = "IComparer",
            ["Supplier"] = "Func", ["Function"] = "Func", ["BiFunction"] = "Func", ["Consumer"] = "Action", ["BiConsumer"] = "Action",
            ["Predicate"] = "Predicate", ["CharSequence"] = "ICharSequence", ["AtomicInteger"] = "AtomicInt32", ["Void"] = "JavaVoid",
            ["ClassCastException"] = "InvalidCastException", ["ArrayStoreException"] = "ArrayTypeMismatchException",
            ["ByteArrayOutputStream"] = "MemoryStream", ["AtomicLong"] = "AtomicInt64", ["Thread"] = "ThreadWrapper", ["InputStream"] = "Stream",
            ["OutputStream"] = "Stream", ["Reader"] = "TextReader", ["Closeable"] = "IDisposable", ["Throwable"] = "Exception", ["InterruptedException"] = "System.Threading.ThreadInterruptedException",
            ["ThreadInterruptedException"] = "Lucene.Util.ThreadInterruptedException", ["RuntimeException"] = "Exception", ["Error"] = "Exception",
            ["IllegalArgumentException"] = "ArgumentException", ["IllegalStateException"] = "InvalidOperationException",
            ["UnsupportedOperationException"] = "NotSupportedException",
            ["IndexOutOfBoundsException"] = "IndexOutOfRangeException", ["ArrayIndexOutOfBoundsException"] = "IndexOutOfRangeException",
            ["NullPointerException"] = "NullReferenceException", ["EOFException"] = "EndOfStreamException",
            ["AlreadyClosedException"] = "ObjectDisposedException", ["ArithmeticException"] = "OverflowException",
            ["NumberFormatException"] = "FormatException",
        };
        foreach (string boxed in (string[])["Integer", "Long", "Float", "Double", "Boolean"]) types[boxed + "?"] = types[boxed] + "?";
        return types;
    }

    public static bool IsStatementWord(string text) => StatementWords.Contains(text);

    public static bool IsModifier(string text) => Modifiers.Contains(text);

    public static string Capitalized(string name) => char.ToUpperInvariant(name[0]) + name[1..];

    private static string TypeName(string java) => TypeNames.GetValueOrDefault(java, java);

    private static string MethodName(string java) => MethodNames.TryGetValue(java, out string? name) ? name : Capitalized(java);

    private static string Escaped(string name) => Keywords.Contains(name) ? "@" + name : name;

    /// <summary>Marks the angle brackets of type arguments, and splits &gt;&gt; and &gt;&gt;&gt; where they close some.</summary>
    private static void Generics(List<Token> t)
    {
        for (int i = 0; i < t.Count; i++)
        {
            if (t[i].Text != "<" || !MayTakeTypeArguments(t, i)) continue;
            int depth = 0, k = i;
            for (; k < t.Count; k++)
            {
                Token x = t[k];
                if (x.Text == "<") depth++;
                else if (x.Kind == Kind.Operator && x.Text.All(c => c == '>'))
                {
                    if (x.Text.Length > 1) t.Splice(k, k + 1, x.Text.Select(_ => TokenList.Operator(">", x.First)));
                    if (--depth == 0) break;
                }
                else if (x.Kind != Kind.Name && x.Text is not ("?" or "," or "." or "[" or "]" or "&")) break;
            }

            if (depth == 0) MarkArguments(t, i, k);
        }
    }

    private static bool MayTakeTypeArguments(List<Token> t, int i)
    {
        if (i == 0) return true;
        Token previous = t[i - 1];
        return previous.Kind == Kind.Name && char.IsUpper(previous.Text[0]) || previous.Text is "." or "{" or "}" or ";"
            || IsModifier(previous.Text) || previous.IsComment();
    }

    private static void MarkArguments(List<Token> t, int open, int close)
    {
        foreach (Token x in t.Between(open, close + 1))
        {
            if (x.Text is "<" or ">") x.Mark = "gen";
            else if (x.Text == "?") x.Mark = "wild";
        }
    }

    private static void MarkArguments(List<Token> t, int open) => MarkArguments(t, open, t.Close(open, "<", ">"));

    /// <summary>new ArrayList&lt;&gt;() takes the type arguments of the variable it is assigned to.</summary>
    private static void Diamonds(List<Token> t)
    {
        DiamondsFromVariable(t);
        DiamondsFromReturnType(t);
        DiamondsFromArgument(t);
    }

    private static void DiamondsFromVariable(List<Token> t)
    {
        Dictionary<string, List<Token>> known = [];
        for (int i = 0; i < t.Count - 1; i++)
        {
            if (t[i].Kind != Kind.Name || t[i + 1] is not { Mark: "gen", Text: "<" }) continue;
            int k = t.Close(i + 1, "<", ">");
            bool declaresVariable = k > i + 2 && k + 2 < t.Count && t[k + 1].Kind == Kind.Name && t[k + 2].Text is "=" or ";" or "," or ")";
            if (declaresVariable) known[t[k + 1].Text] = t.Between(i + 2, k);
            string? variable = null;
            if (k == i + 2 && i > 2 && t[i - 1].Text == "new" && t[i - 2].Text == "=" && known.ContainsKey(t[i - 3].Text)) variable = t[i - 3].Text;
            else if (k == i + 2 && i > 6
                && string.Join(' ', t.Between(i - 6, i).Where(x => x.Text != "=")).StartsWith("Collections . ")
                && t[i - 2].Text == "(" && t[i - 6].Text == "=" && known.ContainsKey(t[i - 7].Text))
            {
                variable = t[i - 7].Text; // Collections.synchronizedList(new ArrayList<>())
            }

            if (variable is null) continue;
            t.Splice(k, k, known[variable].Copies());
            MarkArguments(t, i + 1);
        }
    }

    /// <summary>return new X&lt;&gt;(..) takes them from the X&lt;..&gt; the method returns.</summary>
    private static void DiamondsFromReturnType(List<Token> t)
    {
        for (int i = t.Count - 5; i > 1; i--)
        {
            if (t[i].Text != "new" || t[i - 1].Text != "return" || t[i + 2].Text != "<" || t[i + 3].Text != ">") continue;
            for (int j = i - 2; j >= 0; j--)
            {
                if (t[j].Text != t[i + 1].Text || t[j + 1] is not { Text: "<", Mark: "gen" } || t[j + 2].Text == ">") continue;
                int k = t.Close(j + 1, "<", ">");
                if (t[k + 1].Kind != Kind.Name || t[k + 2].Text != "(") continue;
                t.Splice(i + 3, i + 3, t.Between(j + 2, k).Copies());
                MarkArguments(t, i + 2);
                break;
            }
        }
    }

    /// <summary>new ArrayList&lt;&gt;(other) that is not assigned takes them from the other.</summary>
    private static void DiamondsFromArgument(List<Token> t)
    {
        Scope scope = new(t, Types.Empty);
        List<(int At, List<Token> Arguments)> wanted = [];
        for (int i = 1; i <= t.Count - 6; i++)
        {
            if (t[i].Text != "new" || !t.Reads(i + 2, "<", ">", "(") || t[i + 5].Kind != Kind.Name || t[i + 6].Text != ")") continue;

            string type = scope.Step(i + 4).TryGetValue(t[i + 5].Text, out Declared declared) ? declared.Full : "";
            int open = type.IndexOf('<');
            if (open >= 0 && type.EndsWith('>')) wanted.Add((i, Java.Scan(type[(open + 1)..^1])));
        }

        foreach (var (at, arguments) in Enumerable.Reverse(wanted))
        {
            t.Splice(at + 3, at + 3, arguments.Copies());
            MarkArguments(t, at + 2);
        }
    }

    /// <summary>class X&lt;T extends Y&gt; and &lt;T extends Y&gt; T f(): the type parameters follow the name, their bounds go into where clauses.</summary>
    private static void Bounds(List<Token> t)
    {
        for (int i = 0; i < t.Count - 2; i++)
        {
            bool header = t[i].Text is "class" or "interface" or "record" && t[i + 1].Kind == Kind.Name && t[i + 2].Text == "<"
                && (i == 0 || t[i - 1].Text != ".");
            bool method = t[i] is { Text: "<", Mark: "gen" }
                && (i == 0 || IsModifier(t[i - 1].Text) || t[i - 1].Text is "{" or "}" or ";" || t[i - 1].IsComment() || i > 1 && t[i - 2].Text == "@")
                && t.At(i - 1).Text != "new";
            if (!header && !method) continue;
            int open = header ? i + 2 : i;
            foreach (Token x in t.Between(open))
            {
                if (x.Text is "<" or ">") x.Mark = "gen";
                if (x.Text is not ("<" or ">" or "," or "." or "&" or "?" or "[" or "]") && x.Kind != Kind.Name) break;
            }

            int close = t.Close(open, "<", ">");
            var (names, clauses) = SplitBounds(t, open, close);
            int end;
            if (header)
            {
                t.Splice(open, close + 1, names);
                end = open + names.Count;
                while (end < t.Count && t[end].Text is not ("{" or ";")) end = t[end].Text == "(" ? t.Close(end) + 1 : end + 1;
            }
            else
            {
                // the parameters move from before the return type to after the name
                bool first = t[open].First;
                t.RemoveRange(open, close + 1 - open);
                if (first) t[open].First = true;
                end = open;
                while (t[end].Text != "(") end++;
                t.InsertRange(end, names);
                end = t.Close(end + names.Count) + 1;
            }

            t.Splice(end, end, clauses);
        }
    }

    private static (List<Token> Names, List<Token> Clauses) SplitBounds(List<Token> t, int open, int close)
    {
        List<Token> names = [], clauses = [], part = [];
        foreach (Token x in (IEnumerable<Token>)[.. t.Between(open + 1, close), TokenList.Operator(",")])
        {
            if (x.Text != "," || part.Sum(y => TokenList.Nesting(y.Text, "<", ">")) != 0)
            {
                part.Add(x);
                continue;
            }

            if (names.Count > 0) names.Add(TokenList.Operator(","));
            names.Add(part[0]);
            if (part.Count > 2)
            {
                clauses.AddRange([TokenList.Name("where"), TokenList.Name(part[0].Text), TokenList.Operator(":")]);
                clauses.AddRange(part.Skip(2).Select(y => y.Text == "&" ? TokenList.Operator(",") : y));
            }

            part = [];
        }

        return ([t[open], .. names, t[close]], clauses);
    }

    /// <summary>A synchronized method becomes a method with a synchronized block.</summary>
    private static void Locks(List<Token> t)
    {
        for (int i = 0; i < t.Count - 1; i++)
        {
            if (t[i].Text != "synchronized" || t[i + 1].Text == "(") continue;
            int e = i;
            while (t[e].Text is not ("{" or ";")) e++;
            if (t[e].Text == "{")
            {
                int end = t.Close(e, "{", "}");
                bool isStatic = t.Between(Math.Max(0, i - 3), e).Any(x => x.Kind == Kind.Name && IsModifier(x.Text) && x.Text == "static");
                string owner = ClassBefore(t, i);
                t.Insert(end, TokenList.Operator("}"));
                List<Token> locked = isStatic ? [TokenList.Name(owner), TokenList.Operator("."), TokenList.Name("class")] : [TokenList.Name("this")];
                t.InsertRange(e + 1,
                    [TokenList.Name("synchronized", first: true), TokenList.Operator("("), .. locked, TokenList.Operator(")"), TokenList.Operator("{")]);
                if (e + 7 < t.Count) t[e + (isStatic ? 8 : 6)].First = true;
            }

            if (t[i].First) (t[i + 1].First, t[i + 1].Blank) = (true, t[i].Blank);
            t.RemoveAt(i);
        }
    }

    private static string ClassBefore(List<Token> t, int i)
    {
        for (int k = i; k >= 0; k--)
        {
            if (t[k].Text is "class" or "enum" or "record" && t[k + 1].Kind == Kind.Name && (k == 0 || t[k - 1].Text != ".")) return t[k + 1].Text;
        }

        return "TODO";
    }

    /// <summary>Switch with arrows: as an expression it becomes C#'s own, as a statement each case gets its break.</summary>
    private static void Switches(List<Token> t)
    {
        for (int i = 0; i < t.Count; i++)
        {
            if (t[i] is not { Kind: Kind.Name, Text: "switch" } || t[i + 1].Text != "(") continue;
            int open = t.Close(i + 1) + 1, close = t.Close(open, "{", "}");
            bool value = i > 0 && t[i - 1].Text is "return" or "=" or "(" or "," or "->" or "?" or ":" or "+";
            if (Arms(t, open, close) is not { Count: > 0 } arms) continue;
            bool HasBlock() => arms.Any(arm => arm.Body[0].Text == "{");
            if (value && HasBlock() && t[i - 1].Text == "return" && t[close + 1].Text == ";")
            {
                // return switch (x) { case A -> { ..; yield y; } }: a statement whose cases return
                ReturnFromArms(arms);
                t.RemoveAt(close + 1);
                (t[i].First, t[i].Blank) = (t[i - 1].First, t[i - 1].Blank);
                t.RemoveAt(i - 1);
                (i, open, close, value) = (i - 1, open - 1, close - 1, false);
            }

            if (value && HasBlock()) continue;
            List<Token> cases = [.. arms.SelectMany(arm => value ? ExpressionArm(arm.Label, arm.Body) : StatementArm(arm.Label, arm.Body))];
            if (!value)
            {
                t.Splice(open + 1, close, cases);
                continue;
            }

            var (first, blank) = (t[i].First, t[i].Blank);
            if (t.Between(i + 2, open - 1).All(x => x.Kind == Kind.Name || x.Text is "." or "(" or ")"))
            {
                // the brackets around a simple selector go
                t.RemoveAt(open - 1);
                t.RemoveAt(i + 1);
                (open, close) = (open - 2, close - 2);
            }

            Token brace = TokenList.Operator("{");
            brace.Mark = "arms";
            t.Splice(i, close + 1, [.. t.Between(i + 1, open), TokenList.Name("switch"), brace, .. cases.Between(0, -1), TokenList.Operator("}")]);
            (t[i].First, t[i].Blank) = (first, blank);
        }
    }

    /// <summary>The labels and bodies between the braces of a switch, null where it has no arrows.</summary>
    private static List<(List<Token> Label, List<Token> Body)>? Arms(List<Token> t, int open, int close)
    {
        List<(List<Token>, List<Token>)> arms = [];
        for (int k = open + 1; k < close;)
        {
            int e = k;
            for (int depth = 0; e < close && !(depth == 0 && t[e].Text is "->" or ":"); e++) depth += TokenList.Nesting(t[e].Text, "([", ")]");
            if (e == close || t[e].Text == ":") return null;
            int f = e + 1;
            if (t[f].Text == "{") f = t.Close(f, "{", "}");
            else
            {
                for (int depth = 0; depth != 0 || t[f].Text != ";"; f++) depth += TokenList.Nesting(t[f].Text);
            }

            arms.Add((t.Between(k, e), t.Between(e + 1, f + 1)));
            k = f + 1;
        }

        return arms;
    }

    private static void ReturnFromArms(List<(List<Token> Label, List<Token> Body)> arms)
    {
        for (int n = 0; n < arms.Count; n++)
        {
            var (label, body) = arms[n];
            if (body[0].Text == "{")
            {
                foreach (Token x in body.Where(x => x is { Text: "yield", Kind: Kind.Name })) x.Text = "return";
            }
            else if (body[0].Text != "throw") arms[n] = (label, [TokenList.Name("return"), .. body]);
        }

        if (!arms.Any(arm => arm.Label[0].Text == "default"))
        {
            arms.Add(([TokenList.Name("default")], [.. Java.Scan("throw new IllegalStateException();").Copies()]));
        }
    }

    private static (List<Token> Notes, List<Token> Label) SplitNotes(List<Token> label) =>
        ([.. label.Where(x => x.Kind is Kind.LineComment or Kind.BlockComment)], [.. label.Where(x => x.Kind is not (Kind.LineComment or Kind.BlockComment))]);

    private static List<Token> ExpressionArm(List<Token> label, List<Token> body)
    {
        var (notes, words) = SplitNotes(label);
        List<Token> names = words[0].Text == "case" ? words.Between(1) : [];
        List<Token> pattern = names.Count > 0 ? [.. names.Select(x => x.Text == "," ? TokenList.Name("or") : x)] : [TokenList.Name("_")];
        return [.. notes, .. pattern, TokenList.Operator("->"), .. body.Between(0, -1), TokenList.Operator(",")];
    }

    private static List<Token> StatementArm(List<Token> label, List<Token> body)
    {
        var (notes, words) = SplitNotes(label);
        List<Token> arm = [.. notes, TokenList.Name(words[0].Text, first: true)];
        if (words[0].Text == "case")
        {
            foreach (Token x in words.Skip(1)) arm.AddRange(x.Text == "," ? [TokenList.Operator(":"), TokenList.Name("case")] : [x]);
        }

        arm.Add(TokenList.Operator(":"));
        arm.AddRange(body);
        bool leaves = body[0].Text is "return" or "throw" || body[0].Text == "{" && body.Between(-6).Any(x => x.Text is "return" or "throw");
        if (!leaves) arm.AddRange([TokenList.Name("break"), TokenList.Operator(";")]);
        return arm;
    }

    /// <summary>Long[] whose elements are compared with null is long?[].</summary>
    private static void Boxes(List<Token> t)
    {
        HashSet<string> mayBeNull = [];
        for (int i = 0; i < t.Count - 1; i++)
        {
            if (t[i].Kind != Kind.Name || t[i + 1].Text != "[") continue;
            int k = t.Close(i + 1, "[", "]") + 1;
            if (t.Reads(k, "==", "null") || t.Reads(k, "!=", "null")) mayBeNull.Add(t[i].Text);
        }

        for (int i = 0; i < t.Count - 3; i++)
        {
            if (!TypeNames.ContainsKey(t[i].Text + "?") || !t.Reads(i + 1, "[", "]") || !mayBeNull.Contains(t[i + 3].Text)) continue;
            if (t.Reads(i + 4, "=", "new", t[i].Text)) t[i + 6].Text += "?";
            t[i].Text += "?";
        }
    }

    /// <summary>How many arguments the call has whose bracket opens at a place.</summary>
    private static int Arguments(List<Token> t, int open)
    {
        int depth = 0, commas = 0;
        foreach (Token x in t.Between(open, t.Close(open)))
        {
            if (x.Kind != Kind.Operator) continue;
            depth += TokenList.Nesting(x.Text);
            if (x.Text == "," && depth == 1) commas++;
        }

        return commas + (t[open + 1].Text != ")" ? 1 : 0);
    }

    /// <summary>Renames the words and operators of Java to those of C#, one token after the other.</summary>
    private sealed partial class Substitution(Translator translator, List<Token> t, Types outer)
    {
        private readonly List<Token> output = [];
        private readonly Scope scope = new(t, outer);
        private Types types = outer;

        public List<Token> Run()
        {
            for (int i = 0; i < t.Count;) i = Take(i);
            return output;
        }

        private void Emit(Kind kind, string text, Token? like = null, string? mark = null) =>
            output.Add(new(kind, text, like?.First ?? false, like?.Blank ?? false) { Mark = mark });

        private void Word(string text, Token? like = null) => Emit(Kind.Name, text, like);

        private void Sign(string text, Token? like = null) => Emit(Kind.Operator, text, like);

        private List<Token> Inner(int from, int to) => new Substitution(translator, t.Between(from, to), types).Run();

        /// <summary>Translates what starts at a place and gives back the next one.</summary>
        private int Take(int i)
        {
            Token x = t[i];
            types = scope.Step(i);
            if (x.Mark == "declared")
            {
                Word(x.Text, x);
                return i + 1;
            }

            if (x is { Kind: Kind.Operator, Text: "@" } && t[i + 1].Kind == Kind.Name) return Annotation(i);
            string n = i + 1 < t.Count ? t[i + 1].Text : "";
            if (x.Kind != Kind.Name) return Symbol(i, x, n);
            return output.Count > 0 && output[^1].Text == "." ? Member(i, x, n) : Name(i, x, n);
        }

        private int Annotation(int i)
        {
            Token x = t[i];
            string name = t[i + 1].Text;
            int k = i + 2;
            while (k + 1 < t.Count && t[k].Text == "." && t[k + 1].Kind == Kind.Name) (name, k) = (name + "." + t[k + 1].Text, k + 2);
            if (k < t.Count && t[k].Text == "(") k = t.Close(k) + 1;
            if (name == "Override") Emit(Kind.Name, "override", x, "mod");
            else if (name == "Deprecated") Emit(Kind.Raw, "[Obsolete]", x);
            // what is said about it goes with it
            else if (name is "SuppressWarnings" or "SafeVarargs" && k < t.Count && t[k].Kind == Kind.LineComment && !t[k].First) k++;
            else if (name is not ("SuppressWarnings" or "SafeVarargs" or "FunctionalInterface" or "Test"))
            {
                string arguments = "";
                if (t[k - 1].Text == ")")
                {
                    string written = string.Concat(t.Between(i, k).Select(y => y.Text == "," ? ", " : y.Text));
                    arguments = written[Math.Min(written.Length, name.Length + 1)..].Replace("{", "").Replace("}", "");
                }

                Emit(Kind.Raw, "[" + name + arguments + "]", x);
            }

            return k;
        }

        /// <summary>A name that does not follow a dot.</summary>
        private int Name(int i, Token x, string n)
        {
            string name = x.Text;
            if (name == "org" && t.Reads(i, "org", ".", "apache", ".", "lucene", ".")) return Package(i, x);
            if (name == "throws")
            {
                while (t[i].Text is not ("{" or ";")) i++;
                return i;
            }

            string two = n == "." && i + 2 < t.Count ? name + "." + t[i + 2].Text : "";
            return Qualified(i, x, n, two) ?? Simple(i, x, n);
        }

        /// <summary>org.apache.lucene.x.Y</summary>
        private int Package(int i, Token x)
        {
            Word("Lucene", x);
            i += 5;
            while (t[i].Text == "." && char.IsLower(t[i + 1].Text[0]))
            {
                Sign(".");
                Word(Modules.Package(t[i + 1].Text));
                i += 2;
            }

            Sign(".");
            Word(t[i + 1].Text);
            return i + 2;
        }

        /// <summary>What has a name of its own together with what follows it; null where this is not one of those.</summary>
        private int? Qualified(int i, Token x, string n, string two)
        {
            string name = x.Text;
            if (two is "Long.toString" or "Integer.toString" && Arguments(t, i + 3) == 2) return Put("LongUtils.ToString", x, i + 3);
            if (two == "Arrays.binarySearch" && Arguments(t, i + 3) == 2) return Put("Array.BinarySearch", x, i + 3);
            if (Statics.TryGetValue(two, out string? replacement)) return Put(replacement, x, i + 3);
            if (name is "addAttribute" or "getAttribute" && n == "(" && t[i + 3].Text == "." && t[i + 4].Text == "class")
            {
                return Put($"{Capitalized(name)}<{t[i + 2].Text}>", x, i + 1);
            }

            if (Boxed.TryGetValue(name, out string? primitive) && n == ".")
            {
                string c = t[i + 2].Text;
                if (Constants.TryGetValue(c, out string? constant))
                {
                    if (c == "MIN_VALUE" && name is "Float" or "Double") constant = "Epsilon";
                    return Put(primitive + "." + constant, x, i + 3);
                }

                if (c == "BYTES") return Put("sizeof(" + primitive + ")", x, i + 3);
            }

            if (two is "System.out" or "System.err") return Put("JavaSystem." + Capitalized(two[7..]), x, i + 3);
            if (n == "." && char.IsUpper(name[0]))
            {
                if (i + 4 < t.Count && t.Reads(i + 2, "values", "(", ")") && !types.ContainsKey(name)) return Put($"Enum.GetValues<{name}>()", x, i + 5);
                if (i + 6 < t.Count && char.IsUpper(t[i + 2].Text[0]) && !IsAllUpper(t[i + 2].Text) && t.Reads(i + 3, ".", "values", "(", ")"))
                {
                    return Put($"Enum.GetValues<{name}.{t[i + 2].Text}>()", x, i + 7);
                }
            }

            if (name is "expectThrows" or "assertThrows" && n == "(" && t[i + 3].Text == "." && t[i + 4].Text == "class")
            {
                string expected = TypeName(t[i + 2].Text);
                Word($"ExpectThrows<{expected}>", x);
                Sign("(");
                Word($"typeof({expected})");
                return i + 5;
            }

            if (n == "." && i + 2 < t.Count && t[i + 2].Text == "class") return Put($"typeof({TypeName(name)})", x, i + 3);
            if (two == "Map.Entry" && t[i + 3].Mark == "gen") return Put("KeyValuePair", x, i + 3);
            if (name == "Class" && n == "<" && t[i + 1].Mark == "gen") return Put("Type", x, t.Close(i + 1, "<", ">") + 1);
            return null;
        }

        private int Put(string word, Token like, int next)
        {
            Word(word, like);
            return next;
        }

        private static bool IsAllUpper(string text) => text.Any(char.IsUpper) && !text.Any(char.IsLower);

        /// <summary>A name on its own.</summary>
        private int Simple(int i, Token x, string n)
        {
            string name = x.Text;
            if (name == "Entry" && translator.taken.Contains("Map.Entry") && t[i + 1].Mark == "gen") return Put("KeyValuePair", x, i + 1);
            if (name == "super") return Put("base", x, i + 1);
            if (name == "PrintStream" && n == "(" && i != 0 && t[i - 1].Text == "new" && Arguments(t, i + 1) == 3) return PrintStream(i, x);
            if (name == "UTF_8" && !types.ContainsKey(name)) return Put("Encoding.UTF8", x, i + 1);
            if (name == "AssertionError" && i != 0 && t[i - 1].Text == "new") return Put("InvalidOperationException", x, i + 1);
            if (name == "instanceof")
            {
                Sign("is", x);
                return i + 1;
            }

            if (name == "synchronized" && n == "(") return Put("lock", x, i + 1);
            if (name == "Occur" && (n == "." || i != 0)) return Put("BooleanClause.Occur", x, i + 1);
            if ((Boxed.ContainsKey(name) || name == "Boolean") && i + 1 < t.Count && t[i + 1].Kind == Kind.Name && !IsStatementWord(t[i + 1].Text))
            {
                return Put(TypeName(name) + "?", x, i + 1);
            }

            if (TypeNames.TryGetValue(name, out string? type) && n != "." && !(i != 0 && t[i - 1].Text == "class")) return Put(type, x, i + 1);
            if (IsStatementWord(name) || IsModifier(name)) return Put(name, x, i + 1);
            bool call = x.Mark != "delegate" && (n == "(" || n == "<" && t[i + 1].Mark == "gen") && char.IsLower(name[0]);
            if (call && !(output.Count > 0 && output[^1].Text == "new")) return Put(MethodName(name), x, i + 1);

            return Put(IsConcatenated(i, x, n) ? $"JavaText.Format({name})" : Escaped(name), x, i + 1);
        }

        /// <summary>Whether it is a float, double or boolean that is added to a string, where Java writes it in its own way.</summary>
        private bool IsConcatenated(int i, Token x, string n)
        {
            if (!types.TryGetValue(x.Text, out Declared declared) || declared.IsArray
                || declared.Type is not ("float" or "double" or "boolean" or "Float" or "Double" or "Boolean"))
            {
                return false;
            }

            bool IsString(int k) => k >= 0 && k < t.Count && t[k].Kind == Kind.String;
            return i > 1 && t[i - 1].Text == "+" && IsString(i - 2) && n is "+" or ")" or ";" or ","
                || n == "+" && IsString(i + 2) && t.At(i - 1).Text is "+" or "(" or "," or "return" or "=";
        }

        /// <summary>new PrintStream(stream, flush, encoding)</summary>
        private int PrintStream(int i, Token x)
        {
            int end = t.Close(i + 1);
            List<int> commas = [];
            for (int k = i + 2, depth = 0; k < end; k++)
            {
                depth += TokenList.Nesting(t[k].Text);
                if (t[k].Text == "," && depth == 0 && t[k].Mark is null) commas.Add(k);
            }

            Word("StreamWriter", x);
            Sign("(");
            output.AddRange(Inner(i + 2, commas[0]));
            Sign(",");
            output.AddRange(Inner(commas[1] + 1, end));
            Sign(")");
            Sign(".");
            Word("WithFlush");
            Sign("(");
            Sign(")");
            return t.Close(i + 1) + 1;
        }

        /// <summary>What stands before the dot that was put last.</summary>
        private Declared? Holder()
        {
            if (output.Count < 2) return null;
            Token x = output[^2];
            if (x.Text == ")")
            {
                int k = output.Count - 2;
                for (int depth = 0; k >= 0; k--)
                {
                    depth += TokenList.Nesting(output[k].Text, ")", "(");
                    if (depth == 0) break;
                }

                string method = k > 0 && output[k - 1].Kind == Kind.Name && (k < 2 || output[k - 2].Text != ".") ? output[k - 1].Text : "";
                return types.TryGetValue(method + "(", out Declared returned) ? returned : new Declared("call", false, "");
            }

            if (x.Kind != Kind.Name || !(output.Count < 3 || output[^3].Text != "." || output[^4].Text == "this")) return null;
            return types.TryGetValue(x.Text, out Declared declared) ? declared : null;
        }

        [GeneratedRegex(@"(?:Leaves|Clauses|GetChildren|Disjuncts) \( \)$")]
        private static partial Regex ReturnsCollection { get; }

        [GeneratedRegex(@",(Integer|Long|Float|Double|Boolean|Short|Byte|Character)>$")]
        private static partial Regex BoxedValue { get; }

        /// <summary>A name after a dot.</summary>
        private int Member(int i, Token x, string n)
        {
            string name = x.Text;
            Declared? holder = Holder();
            bool collection = holder is { IsArray: false } h && Collections.Contains(h.Type);
            string before = string.Join(' ', output.Between(-5, -1));
            if (before.EndsWith("( )") && ReturnsCollection.IsMatch(before)) collection = true;
            if (name == "length" && n != "(") return Put(IsOurLength(holder) ? "length" : "Length", x, i + 1);
            if (n == "(" && t[i + 2].Text == ")" && Property(i, x, holder, collection) is { } after) return after;
            if (name == "checkIndex" && n == "(" && holder?.Type == "CheckIndex") return Put("DoCheckIndex", x, i + 1); // not the name of its class
            if (name == "remove" && n == "(" && collection && Maps.Contains(holder!.Value.Type)
                && output.Count > 2 && output[^3].Text is not (";" or "{" or "}" or ")"))
            {
                return Put("RemoveAt", x, i + 1); // it gives the removed value back
            }

            if (name == "get" && n == "(" && collection)
            {
                // null for a missing key, as in Java
                if (Maps.Contains(holder!.Value.Type) && !BoxedValue.IsMatch(holder.Value.Full)) return Put("GetValueOrDefault", x, i + 1);
                return Indexer(i);
            }

            if (n == "(")
            {
                // counted for every call, so that a bracket that is never closed stops the translation
                int count = Arguments(t, i + 1);
                bool range = name == "substring" && count == 2 || name == "append" && count == 3;
                if (range && !(types.TryGetValue(t[i + 2].Text, out Declared first) && first.IsArray))
                {
                    return Put(Capitalized(name) + "FromTo", x, i + 1);
                }
            }

            if (name == "toArray" && n == "(" && (t[i + 2].Text == "new" || t.Between(i + 2, t.Close(i + 1)).Any(y => y.Text == "::")))
            {
                Word("ToArray", x);
                Sign("(");
                Sign(")");
                return t.Close(i + 1) + 1;
            }

            bool call = x.Mark != "delegate" && (n == "(" || n == "<" && t[i + 1].Mark == "gen" && char.IsLower(name[0]));
            return Put(call ? MethodName(name) : Escaped(name), x, i + 1);
        }

        private static bool IsOurLength(Declared? holder) =>
            holder is { IsArray: false } h
            && (References.Contains(h.Type) || h.Type.Length > 0 && char.IsUpper(h.Type[0]) && h.Type is not ("String" or "CharSequence"));

        /// <summary>A call without arguments that is something else in C#; null where it is not one.</summary>
        private int? Property(int i, Token x, Declared? holder, bool collection)
        {
            string name = x.Text;
            if (name == "size" && collection) return Put("Count", x, i + 3);
            if (name == "clone" && holder is { IsArray: true } array && output[^2].Kind == Kind.Name)
            {
                // an array: C# gives an object back
                int k = output.Count > 3 && output[^4].Text == "this" && output[^3].Text == "." ? output.Count - 4 : output.Count - 2;
                string type = TypeName(array.Type) + string.Concat(Enumerable.Repeat("[]", Regex.Count(array.Full, @"\[\]")));
                output.InsertRange(k, [TokenList.Operator("("), TokenList.Operator("("), TokenList.Name(type), TokenList.Operator(")")]);
                Word("Clone", x);
                Sign("(");
                Sign(")");
                Sign(")");
                return i + 3;
            }

            if (holder is not { } h) return null;
            if (name is "getKey" or "getValue" && h.Type == "Entry") return Put(name[3..], x, i + 3);
            if (name == "length" && h.Type == "String") return Put("Length", x, i + 3);
            if (h.Type.EndsWith("Buffer")
                && name is "array" or "arrayOffset" or "limit" or "position" or "remaining" or "hasRemaining" or "capacity")
            {
                return Put(Capitalized(name), x, i + 3);
            }

            return null;
        }

        /// <summary>list.get(i) is list[i].</summary>
        private int Indexer(int i)
        {
            int k = t.Close(i + 1);
            output.RemoveAt(output.Count - 1);
            Sign("[");
            output.AddRange(Inner(i + 2, k));
            Sign("]");
            return k + 1;
        }

        [GeneratedRegex(@"^(?:(is|has|get)[A-Z]|(size|length|name|cost|docID|toString|ramBytesUsed|maxDoc|numDocs|trim|close|getKey|getValue)$)")]
        private static partial Regex InstanceMethod { get; }

        /// <summary>Operators and literals.</summary>
        private int Symbol(int i, Token x, string n)
        {
            if (x.Text == "::" && MethodReference(i, x) is { } after) return after;
            if (x.Text is "==" or "!=" && n == "null" && i != 0 && t[i - 1].Kind == Kind.Name && types.TryGetValue(t[i - 1].Text, out Declared declared)
                && declared.Type is "AtomicInteger" or "AtomicLong" or "AtomicBoolean")
            {
                Sign(x.Text == "==" ? "is" : "is not", x); // the operator of Long and others compares the values and fails for null
                return i + 1;
            }

            if (x.Text == "->") Sign("=>", x);
            else if (x.Text == "...") VarArgs(x);
            else if (x.Mark == "wild")
            {
                if (n is "extends" or "super") return i + 2;
                Word("object", x);
            }
            else if (x.Kind == Kind.Number && NegativeHex.IsMatch(x.Text) && !(output.Count > 2 && output[^1].Text == ")" && output[^3].Text == "("))
            {
                Emit(Kind.Number, $"unchecked((int){x.Text})", x); // a negative int in Java, a uint here
            }
            else if (x.Kind == Kind.Number) Emit(Kind.Number, Number(x.Text), x);
            else if (x.Kind == Kind.TextBlock) Emit(Kind.String, TextBlock(x.Text), x);
            else output.Add(x);
            return i + 1;
        }

        private int? MethodReference(int i, Token x)
        {
            if (output.Count == 0) return null;
            Token target = output[^1];
            if (t[i + 1].Text == "sum" && t.At(i - 1).Text is "Long" or "Integer" or "Double")
            {
                output.RemoveAt(output.Count - 1);
                return Put("(a, b) => a + b", x, i + 2);
            }

            if (target.Kind == Kind.Name && char.IsUpper(target.Text[0]) && InstanceMethod.IsMatch(t[i + 1].Text))
            {
                // an instance method of the argument
                output.RemoveAt(output.Count - 1);
                Word("x", x);
                Sign("=>");
                Word("x");
                Sign(".");
                Word(MethodName(t[i + 1].Text));
                Sign("(");
                Sign(")");
                return i + 2;
            }

            bool value = target.Text is ")" or "]" or "this" || target.Kind == Kind.Name && char.IsLower(target.Text[0]) && !target.Text.Contains('.');
            if (!value || t[i + 1].Text == "new") return null;
            Sign(".", x);
            Word(MethodName(t[i + 1].Text));
            return i + 2;
        }

        private void VarArgs(Token x)
        {
            Sign("[]", x);
            int k = output.Count - 1;
            for (int depth = 0; k > 0 && (depth != 0 || output[k - 1].Text is not ("(" or ","));)
            {
                k--;
                depth += TokenList.Nesting(output[k].Text, ">", "<");
            }

            output.Insert(k, TokenList.Name("params"));
        }

        [GeneratedRegex(@"\A0[xX][89a-fA-F][0-9a-fA-F]{7}\z")]
        private static partial Regex NegativeHex { get; }

        private static string Number(string java)
        {
            if (java.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) return java;
            string suffixed = Regex.Replace(java, "[fdl]$", suffix => suffix.Value.ToUpperInvariant());
            return Regex.Replace(suffixed, @"\.(?=[FDL]?$)", ".0");
        }

        private static string TextBlock(string java)
        {
            string[] lines = java[3..^3].Split('\n')[1..];
            int pad = lines.Where(line => line.Trim() != "").Select(line => line.Length - line.TrimStart().Length).DefaultIfEmpty(0).Min();
            string body = string.Join('\n', lines.Select(line => line[Math.Min(pad, line.Length)..].TrimEnd()));
            string joined = Regex.Replace(body, @"\\\n", "");
            string quoted = Regex.Replace(joined, "(\\\\.)|\"", match => match.Groups[1].Success ? match.Groups[1].Value : "\\\"");
            return "\"" + quoted.Replace("\n", "\\n") + "\"";
        }
    }

    private List<Token> Substitute(List<Token> t, Types types) => new Substitution(this, t, types).Run();

    /// <summary>it.hasNext() and it.next(), where each hasNext() has one next(). What stays as it is does not compile.</summary>
    private static void Iterators(List<Token> t)
    {
        Dictionary<string, List<int>> calls = [];
        for (int i = 0; i < t.Count - 4; i++)
        {
            if (t[i].Kind != Kind.Name || t[i + 2].Text is not ("hasNext" or "next") || t[i + 1].Text != "." || !t.Reads(i + 3, "(", ")")) continue;
            if (!calls.TryGetValue(t[i].Text, out List<int>? places)) calls[t[i].Text] = places = [];
            places.Add(i + 2);
        }

        bool Alternate(List<int> places) =>
            places.Count % 2 == 0 && places.Select((at, n) => t[at].Text == (n % 2 == 0 ? "hasNext" : "next")).All(same => same);
        foreach (int i in calls.Values.Where(Alternate).SelectMany(places => places).OrderDescending().ToList())
        {
            if (t[i].Text == "hasNext") t[i].Text = "moveNext";
            else
            {
                t[i].Text = "Current";
                t.RemoveRange(i + 1, 2);
            }
        }
    }

    /// <summary>catch (A | B e) { .. }: catch (Exception e) when (e is A or B).</summary>
    private static void Catches(List<Token> t)
    {
        for (int i = t.Count - 4; i >= 0; i--)
        {
            if (t[i].Text != "catch" || t[i + 1].Text != "(") continue;
            int k = t.Close(i + 1);
            List<List<Token>> parts = [[]];
            for (int j = i + 2; j < k - 1; j++)
            {
                if (t[j].Text == "@")
                {
                    j += 2;
                    if (t[j].Text == "(") j = t.Close(j) + 1;
                    j--;
                    continue;
                }

                if (t[j].Text == "|") parts.Add([]);
                else if (t[j].Text != "final") parts[^1].Add(t[j]);
            }

            if (parts.Count < 2) continue;
            // NoSuchFile and FileNotFound are one here, and an AssertionError is an Exception
            List<string> kinds = [.. parts.Select(part => TypeName(part[^1].Text))];
            parts = [.. parts.Where((_, n) => !kinds.Take(n).Contains(kinds[n]) && (kinds[n] == "Exception" || !kinds.Contains("Exception")))];
            if (parts.Count == 1)
            {
                t.Splice(i + 2, k - 1, parts[0]);
                continue;
            }

            IEnumerable<Token> test = parts.SelectMany((part, n) => n > 0 ? [TokenList.Operator("or"), .. part] : part);
            Token name = t[k - 1];
            if (name.Text == "_") name.Text = "e";
            t.Splice(i + 2, k + 1,
            [
                TokenList.Name("Exception"), name, t[k], TokenList.Operator("when"), TokenList.Operator("("), TokenList.Name(name.Text),
                TokenList.Operator("is"), .. test, TokenList.Operator(")"),
            ]);
        }
    }

    /// <summary>long[] a = {1, 2} takes the type along, and new long[a][b] fills its rows in a loop, where it is a statement.</summary>
    private static void Arrays(List<Token> t)
    {
        for (int i = 0; i < t.Count - 6; i++)
        {
            if (t[i].Kind == Kind.Name && t[i + 1].Text == "[" && t[i + 2].Text == "]" && (Declarations.IsPrimitive(t[i].Text) || char.IsUpper(t[i].Text[0])))
            {
                ArrayInitializer(t, i);
            }

            if (t.Reads(i, "=", "new") && t[i + 2].Kind == Kind.Name && t[i + 3].Text == "[" && t[i + 4].Text != "]" && t.At(i - 1).Kind == Kind.Name)
            {
                JaggedArray(t, i);
            }
        }
    }

    private static void ArrayInitializer(List<Token> t, int i)
    {
        int k = i + 1;
        while (t[k].Text == "[" && t[k + 1].Text == "]" && k + 4 < t.Count) k += 2;
        bool made = i != 0 && t[i - 1].Text == "new" && t[k].Text == "{" && k > i + 3;
        if (!made && !(t[k].Kind == Kind.Name && t[k + 1].Text == "=" && t[k + 2].Text == "{")) return;
        int sizes = (k - i - 1) / 2, depth = 0;
        for (int m = made ? k : k + 2; ; m++)
        {
            Token x = t[m];
            if (x is { Text: "{", Kind: Kind.Operator })
            {
                depth++;
                if (depth > sizes || t[m - 1].Text is not ("=" or "{" or ",")) continue; // not the one a new stands before
                IEnumerable<string> brackets = Enumerable.Repeat<string[]>(["[", "]"], sizes - depth + 1).SelectMany(pair => pair);
                List<Token> creation = [TokenList.Name("new"), TokenList.Name(t[i].Text), .. brackets.Select(c => TokenList.Operator(c))];
                (creation[0].First, x.First) = (x.First, false);
                t.InsertRange(m, creation);
                m += creation.Count;
            }
            else if (x is { Text: "}", Kind: Kind.Operator } && --depth == 0) return;
        }
    }

    private static void JaggedArray(List<Token> t, int i)
    {
        int a = t.Close(i + 3, "[", "]");
        if (t[a + 1].Text != "[" || t[a + 2].Text == "]") return;
        int b = t.Close(a + 1, "[", "]"), start = i;
        while (start > 0 && t[start - 1].Text is not (";" or "{" or "}") && !t[start - 1].IsComment()) start--;
        if (t[b + 1].Text != ";" || t.Between(start, i).Any(x => x.Text is "private" or "public" or "protected" or "static")) return;
        HashSet<string> used = [.. t.Where(x => x.Kind == Kind.Name).Select(x => x.Text)];
        string row = Enumerable.Range(1, 98).Select(c => $"row{c}").Prepend("row").First(candidate => !used.Contains(candidate));
        List<Token> name = [.. (t.At(i - 2).Text == "." ? t.Between(i - 3, i) : t.Between(i - 1, i)).Copies()];
        List<Token> size = t.Between(a + 2, b);
        t.RemoveRange(a + 2, size.Count);
        int end = a + 4;
        List<Token> loop =
        [
            .. Java.Scan($"\nfor (int {row} = 0; {row} < "), .. name.Copies(), TokenList.Operator("."), TokenList.Name("length"),
            TokenList.Operator(";"), .. Java.Scan($"{row}++) {{"), .. name.Copies(), .. Java.Scan($"[{row}] = new {t[i + 2].Text}["),
            .. size, .. Java.Scan("]; }"),
        ];
        t.Splice(end, end, loop);
        foreach (Token x in t.Between(end + 1).TakeWhile(x => x.Text != "}")) x.First = false;
    }

    /// <summary>A.B.class is one name before .class, as X.class is.</summary>
    private static void Literals(List<Token> t)
    {
        for (int i = t.Count - 3; i > 1; i--)
        {
            if (t[i].Text != "." || t[i + 1].Text != "class" || t[i - 1].Kind != Kind.Name || t[i - 2].Text != "." || !char.IsUpper(t[i - 1].Text[0])) continue;
            int k = i - 1;
            while (k > 1 && t[k - 1].Text == "." && t[k - 2].Kind == Kind.Name && char.IsUpper(t[k - 2].Text[0])) k -= 2;
            t[k].Text = string.Concat(t.Between(k, i));
            t.RemoveRange(k + 1, i - k - 1);
        }
    }

    /// <summary>Closeable c = () -&gt; ..: a lambda is no IDisposable, WrapperUtils makes one of it.</summary>
    private static void Closers(List<Token> t)
    {
        for (int i = t.Count - 7; i >= 0; i--)
        {
            if (t[i].Text is not ("Closeable" or "AutoCloseable") || t[i + 1].Kind != Kind.Name || t[i + 2].Text != "="
                || !(t[i + 3].Text == "(" && t[t.Close(i + 3) + 1].Text == "->" || t[i + 4].Text == "::"))
            {
                continue;
            }

            int e = i + 3;
            for (int depth = 0; t[e].Text != ";" || depth != 0; e++) depth += TokenList.Nesting(t[e].Text, "({", ")}");
            t.Insert(e, TokenList.Operator(")"));
            t.InsertRange(i + 3, [TokenList.Name("WrapperUtils"), TokenList.Operator("."), TokenList.Name("create"), TokenList.Operator("(")]);
        }
    }

    /// <summary>X&lt;?&gt; is the X without type arguments where there is one: an X&lt;object&gt; is never what an X&lt;float[]&gt; is.</summary>
    private void Wildcards(List<Token> t)
    {
        for (int i = t.Count - 4; i >= 0; i--)
        {
            if (Plain.Contains(t[i].Text) && t[i + 1] is { Text: "<", Mark: "gen" } && t[i + 2].Text == "?" && t[i + 3].Text == ">") t.RemoveRange(i + 1, 3);
        }
    }

    /// <summary>try { .. } catch (IOException e) { throw new UncheckedIOException(e); }: C# has no checked exceptions, so only what is in it.</summary>
    private static void Unchecked(List<Token> t)
    {
        for (int i = t.Count - 12; i >= 0; i--)
        {
            if (t[i].Text != "try" || t[i + 1].Text != "{") continue;
            int z = t.Close(i + 1, "{", "}");
            if (!t.Reads(z + 1, "catch", "(", "IOException")) continue;
            string name = t[z + 4].Text;
            if (!t.Reads(z + 5, ")", "{", "throw", "new", "UncheckedIOException", "(", name, ")", ";", "}")) continue;
            if (z + 15 < t.Count && t[z + 15].Text is "catch" or "finally") continue;
            (t[i + 2].First, t[i + 2].Blank) = (t[i].First, t[i].Blank);
            t.RemoveRange(z, 15);
            t.RemoveRange(i, 2);
        }
    }

    [GeneratedRegex("(Exception|Error)$")]
    private static partial Regex ExceptionName { get; }

    [GeneratedRegex("(Exception|Error|Throwable)$")]
    private static partial Regex ThrowableName { get; }

    /// <summary>java.util.Set is Set, and new X(e) of a caught e takes its message along.</summary>
    private static void Packages(List<Token> t)
    {
        for (int i = t.Count - 4; i >= 0; i--)
        {
            if (t[i].Kind != Kind.Name || t[i].Text is not ("java" or "javax") || t[i + 1].Text != "." || i != 0 && t[i - 1].Text == ".") continue;
            int k = i;
            while (k + 2 < t.Count && char.IsLower(t[k].Text[0]) && t[k + 1].Text == ".") k += 2;
            if (t[k].Kind != Kind.Name || !char.IsUpper(t[k].Text[0])) continue;
            (t[k].First, t[k].Blank) = (t[i].First, t[i].Blank);
            t.RemoveRange(i, k - i);
        }

        for (int i = t.Count - 4; i >= 0; i--)
        {
            if (t[i].Text != "Assert" || t[i + 1].Text != "." || !t[i + 2].Text.StartsWith("assert")) continue;
            (t[i + 2].First, t[i + 2].Blank) = (t[i].First, t[i].Blank);
            t.RemoveRange(i, 2);
        }

        Scope scope = new(t, Types.Empty);
        List<int> wraps = [];
        for (int i = 0; i < t.Count - 4; i++)
        {
            if (t[i].Text == "new" && ExceptionName.IsMatch(t[i + 1].Text) && t[i + 2].Text == "(" && t[i + 3].Kind == Kind.Name && t[i + 4].Text == ")"
                && ThrowableName.IsMatch(scope.Step(i + 3).TryGetValue(t[i + 3].Text, out Declared caught) ? caught.Type : "")
                && t[i + 1].Text is not ("ThreadInterruptedException" or "MergeException"))
            {
                wraps.Add(i + 3);
            }
        }

        foreach (int i in Enumerable.Reverse(wraps))
        {
            t.InsertRange(i, [TokenList.Name(t[i].Text), TokenList.Operator("."), TokenList.Name("Message"), TokenList.Operator(",")]);
        }
    }

    /// <summary>catch (Throwable t) { .. throw t; }: throw; keeps the stack.</summary>
    private static void Rethrows(List<Token> t)
    {
        for (int i = t.Count - 4; i >= 0; i--)
        {
            if (t[i].Text != "catch" || t[i + 1].Text != "(") continue;
            int k = t.Close(i + 1);
            string name = t[k - 1].Text;
            int e = t.Close(k + 1, "{", "}");
            if (Enumerable.Range(k, Math.Max(0, e - k)).Any(m => t[m].Text == name && t[m + 1].Text == "=")) continue;
            for (int m = e - 2; m > k; m--)
            {
                bool rethrown = t[m].Text == "throw" && t[m + 1].Text == name && t[m + 2].Text == ";";
                if (rethrown && !t.Between(k, m).Any(y => y.Text is "->" or "class")) t.RemoveAt(m + 1);
            }
        }
    }

    /// <summary>catch (IOException e) { .. } where nothing reads e: C# takes the type alone.</summary>
    private static void Unread(List<Token> t)
    {
        for (int i = t.Count - 4; i >= 0; i--)
        {
            if (t[i].Text != "catch" || t[i + 1].Text != "(") continue;
            int k = t.Close(i + 1);
            if (t[k + 1].Text == "{" && !t.Between(k, t.Close(k + 1, "{", "}")).Any(y => y.Text == t[k - 1].Text)) t.RemoveAt(k - 1);
        }
    }

    /// <summary>try (r) { .. } catch (..) { .. }: the resources are closed before the catch block runs, as if they stood in a try of their own.</summary>
    private static void Resources(List<Token> t)
    {
        for (int i = t.Count - 4; i >= 0; i--)
        {
            if (t[i].Text != "try" || t[i + 1].Text != "(") continue;
            int e = t.Close(t.Close(i + 1) + 1, "{", "}");
            if (e + 1 >= t.Count || t[e + 1].Text is not ("catch" or "finally")) continue;
            t.Insert(e + 1, TokenList.Operator("}"));
            t.InsertRange(i, [TokenList.Name("try", t[i].First, t[i].Blank), TokenList.Operator("{")]);
            t[i + 2].Blank = false;
        }
    }

    /// <summary>Integer.parseInt(s): .NET reads a number by the culture of the machine, unless it is told not to.</summary>
    private static void Numbers(List<Token> t)
    {
        for (int i = t.Count - 5; i >= 0; i--)
        {
            if (t[i].Text is "Integer" or "Long" or "Short" && t[i + 1].Text == "." && t[i + 2].Text is "parseInt" or "parseLong" or "parseShort"
                && t[i + 3].Text == "(" && Arguments(t, i + 3) == 1)
            {
                t.InsertRange(t.Close(i + 3), [TokenList.Operator(","), TokenList.Name("CultureInfo"), TokenList.Operator("."), TokenList.Name("InvariantCulture")]);
            }
        }
    }

    [GeneratedRegex(@"%([-0,+ #]*)(\d*)(?:\.(\d+))?([dsfxXecb%n])")]
    private static partial Regex Placeholder { get; }

    /// <summary>String.format("%d of %.2f", ..) and "..".formatted(..): the pattern of C#.</summary>
    private static void Formats(List<Token> t)
    {
        for (int i = 0; i < t.Count - 5; i++)
        {
            int k;
            if (t.Reads(i, "String", ".", "format", "("))
            {
                if (t[i + 4].Kind == Kind.String) k = i + 4;
                else if (i + 8 < t.Count && t[i + 4].Text == "Locale" && t[i + 7].Text == ",") k = i + 8;
                else continue;
            }
            else if (t[i].Text == "." && t[i + 1].Text == "formatted" && t.At(i - 1).Kind == Kind.String) k = i - 1;
            else continue;

            int argument = 0;
            for (; k >= -1 && k < t.Count && t.At(k).Kind == Kind.String; k += 2)
            {
                t.At(k).Text = Pattern(t.At(k).Text, ref argument);
                if (k + 2 >= t.Count || t.At(k + 1).Text != "+" || t.At(k + 2).Kind != Kind.String) break;
            }
        }
    }

    private static string Pattern(string format, ref int argument)
    {
        int next = argument;
        string pattern = Placeholder.Replace(format.Replace("{", "{{").Replace("}", "}}"), match =>
        {
            var (flags, width, digits, kind) = (match.Groups[1].Value, match.Groups[2].Value, match.Groups[3], match.Groups[4].Value);
            if (kind is "%" or "n") return kind == "%" ? "%" : "\\n";
            bool left = flags.Contains('-'), zeros = flags.Contains('0'), comma = flags.Contains(',');
            string precision = digits.Success ? digits.Value : "6";
            string style = kind switch
            {
                "f" => (comma ? "N" : "F") + precision,
                "e" => "e" + precision,
                "x" or "X" => kind,
                "d" => comma ? "N0" : "",
                _ => "",
            };
            if (zeros && width != "")
            {
                style = kind switch
                {
                    "d" => "D" + width,
                    "x" or "X" => kind + width,
                    _ => new string('0', Math.Max(0, int.Parse(width) - int.Parse(precision) - 1)) + "." + new string('0', int.Parse(precision)),
                };
                width = "";
            }

            string alignment = width == "" ? "" : "," + (left ? "-" : "") + width;
            return "{" + next++ + alignment + (style == "" ? "" : ":" + style) + "}";
        });
        argument = next;
        return pattern;
    }

    /// <summary>A nested interface with one method, which ours does not have as an interface, is a delegate here.</summary>
    private void Functional(List<Token> t)
    {
        List<int> places = [];
        for (int i = 0, opens = 0; i < t.Count; i++)
        {
            Token x = t[i];
            if (x.Kind == Kind.Operator) opens += TokenList.Nesting(x.Text, "{", "}");
            else if (x.Kind == Kind.Name && x.Text == "interface" && opens != 0 && t.At(i - 1).Text != "@" && !Existing.Contains(t[i + 1].Text)) places.Add(i);
        }

        foreach (int i in Enumerable.Reverse(places))
        {
            int b = i + 2;
            if (t[b] is { Text: "<", Mark: "gen" }) b = t.Close(b, "<", ">") + 1;
            if (t[b].Text != "{") continue;
            int e = t.Close(b, "{", "}");
            List<Token> body = [.. t.Between(b + 1, e).Where(y => !y.IsComment())];
            int p = Math.Max(0, body.FindIndex(y => y.Text == "("));
            if (p < 2 || body[^1].Text != ";" || body[0].Text == "<" || body.Count(y => y.Text == ";") != 1
                || body.Any(y => y.Text is "{" or "=" or "default" or "static" or "@"))
            {
                continue;
            }

            delegates[t[i + 1].Text] = body[p - 1].Text;
            Token word = TokenList.Name("delegate", t[i].First, t[i].Blank);
            word.Mark = "declared";
            foreach (Token y in body) y.First = y.Blank = false;
            t.Splice(i, e + 1, [word, .. body.Between(0, p - 1), .. t.Between(i + 1, b), .. body.Between(p, body.Close(p) + 1), body[^1]]);
        }
    }

    /// <summary>Java's functional interfaces are delegates here: r.run() is r().</summary>
    private void Delegates(List<Token> t, Types types)
    {
        Scope scope = new(t, types);
        List<int> found = [];
        for (int i = 1; i < t.Count - 2; i++)
        {
            Types near = scope.Step(i);
            if (t[i].Text == "." && t[i + 2].Text == "(" && near.TryGetValue(t[i - 1].Text, out Declared holder)
                && (i < 2 || t[i - 2].Text != "." || t.At(i - 3).Text == "this")
                && delegates.TryGetValue(holder.Type, out string? method) && method == t[i + 1].Text && !holder.IsArray)
            {
                found.Add(i);
            }
        }

        foreach (int i in Enumerable.Reverse(found))
        {
            t[i - 1].Mark = "delegate";
            t.RemoveRange(i, 2);
        }
    }

    /// <summary>for (T x : xs), try (X x = ...; Y y = ...), assert c : m.</summary>
    private static List<Token> Loops(List<Token> t)
    {
        for (int i = 0; i < t.Count; i++)
        {
            if (t[i] is { Kind: Kind.Name, Text: "for" } && t[i + 1].Text == "(") ForEach(t, i);
            if (t[i] is { Kind: Kind.Name, Text: "try" } && t[i + 1].Text == "(") Using(t, i);
            if (t[i] is { Kind: Kind.Name, Text: "assert" } && t[i + 1].Text is not ("=" or ".")) Assert(t, i);
        }

        return t;
    }

    private static void ForEach(List<Token> t, int i)
    {
        int close = t.Close(i + 1);
        for (int j = i + 2, depth = 0; j < close; j++)
        {
            if (t[j].Text is "(" or "[") depth++;
            else if (t[j].Text is ")" or "]") depth--;
            else if (depth == 0 && t[j].Text is ";" or "?") return;
            else if (depth == 0 && t[j].Text == ":")
            {
                t[i].Text = "foreach";
                (t[j].Kind, t[j].Text) = (Kind.Operator, "in");
                return;
            }
        }
    }

    private static void Using(List<Token> t, int i)
    {
        int close = t.Close(i + 1);
        t[i].Text = "using";
        for (int j = close - 1, depth = 0; j > i + 1; j--)
        {
            if (t[j].Text is ")" or "}") depth++;
            else if (t[j].Text is "(" or "{") depth--;
            else if (depth == 0 && t[j].Text == ";")
            {
                if (j == close - 1) t.RemoveAt(j);
                else t.Splice(j, j + 1, [TokenList.Operator(")"), TokenList.Name("using", first: true), TokenList.Operator("(")]);
            }
        }
    }

    private static void Assert(List<Token> t, int i)
    {
        int k = i, depth = 0;
        int? colon = null;
        for (; t[k].Text != ";" || depth != 0; k++)
        {
            if (t[k].Text is "(" or "{" or "[") depth++;
            else if (t[k].Text is ")" or "}" or "]") depth--;
            else if (t[k].Text == ":" && depth == 0 && colon is null && !t.Between(i, k).Any(y => y.Text == "?")) colon = k;
        }

        List<Token> condition = t.Between(i + 1, colon ?? k);
        List<Token> message = colon is { } at ? t.Between(at + 1, k) : [];
        if (message.Count == 0)
        {
            string source = string.Concat(condition).Replace("\\", "\\\\").Replace("\"", "\\\"");
            message = [new(Kind.String, "\"" + source + "\"")];
        }

        List<Token> failed = [TokenList.Operator("!"), .. IsSimple(condition) ? condition : [TokenList.Operator("("), .. condition, TokenList.Operator(")")]];
        t.Splice(i, k + 1,
        [
            TokenList.Name("if", t[i].First, t[i].Blank), TokenList.Operator("("), TokenList.Name("Asserts"), TokenList.Operator("."),
            TokenList.Name("Enabled"), TokenList.Operator("&&"), .. failed, TokenList.Operator(")"), TokenList.Name("throw"), TokenList.Name("new"), TokenList.Name("InvalidOperationException"),
            TokenList.Operator("("), .. message, TokenList.Operator(")"), TokenList.Operator(";"),
        ]);
    }

    /// <summary>A name, a call or an element, which needs no brackets behind a "!".</summary>
    private static bool IsSimple(List<Token> expression)
    {
        int depth = 0;
        foreach (Token x in expression)
        {
            int inner = depth + TokenList.Nesting(x.Text);
            if (depth == 0 && inner == 0 && x.Mark != "gen" && (x.Kind != Kind.Name && x.Text != "." || x.Text is "new" or "instanceof")) return false;
            depth = inner;
        }

        return expression[0].Kind == Kind.Name;
    }

    /// <summary>
    /// Turns the modifiers of members and classes round, and the parts of a class header. Where the body belongs to: a class with
    /// a base (Class), one without (Plain), an anonymous class (Sealed, SealedPlain when its base is an interface).
    /// </summary>
    private static List<Token> ReorderModifiers(List<Token> t, bool inside, Body kind)
    {
        bool start = true;
        List<Body> stack = [inside ? kind : Body.Code];
        List<(int Depth, string Name)> classes = [];
        int i = 0;
        while (i < t.Count)
        {
            Token x = t[i];
            if (start && stack[^1] != Body.Code && x.Kind is Kind.Name or Kind.Raw)
            {
                var (length, pending, word) = Declaration(t, i, stack, classes, ref kind);
                i += length;
                start = false;
                i = SkipToBody(t, i);
                if (i < t.Count && t[i].Text == "{" && word == "enum") stack.Add(Body.Enum); // its constants come first
                else if (i < t.Count && t[i].Text == "{")
                {
                    stack.Add(pending);
                    start = pending != Body.Code;
                }
                else start = true;

                i++;
                continue;
            }

            if (x.Text == "{") stack.Add(Body.Code);
            else if (x.Text == ";" && stack[^1] == Body.Enum) (stack[^1], start) = (Body.Plain, true);
            else if (x.Text == "}")
            {
                if (stack.Count > 1) stack.RemoveAt(stack.Count - 1);
                while (classes.Count > 0 && classes[^1].Depth >= stack.Count) classes.RemoveAt(classes.Count - 1);
                start = stack[^1] is not (Body.Code or Body.Enum);
            }

            i++;
        }

        return [.. t.Where(y => !(y.Kind == Kind.Name && y.Text == "final"))];
    }

    private static int SkipToBody(List<Token> t, int i)
    {
        while (i < t.Count && t[i].Text is not ("{" or ";"))
        {
            if (t[i].Text == "(") i = t.Close(i);
            else if (t[i].Text == "=")
            {
                for (int depth = 0; t[i].Text != ";" || depth != 0; i++) depth += TokenList.Nesting(t[i].Text);
                break;
            }

            i++;
        }

        return i;
    }

    /// <summary>Rewrites the declaration that starts at a place; gives back its new length, what its body is, and its keyword.</summary>
    private static (int Length, Body Body, string Word) Declaration(
        List<Token> t, int i, List<Body> stack, List<(int Depth, string Name)> classes, ref Body kind)
    {
        int k = i;
        List<string> modifiers = [];
        for (; k < t.Count && (t[k].Kind == Kind.Raw || IsModifier(t[k].Text) || t[k] is { Text: "override", Mark: "mod" } || t[k].IsComment()); k++)
        {
            if (t[k].Kind == Kind.Name) modifiers.Add(t[k].Text);
        }

        int e = k;
        while (e < t.Count && t[e].Text is not ("{" or ";" or "=" or "(")) e++;
        List<Token> head = t.Between(k, e);
        string stop = e < t.Count ? t[e].Text : "";
        List<Token> kept = [.. t.Between(i, k).Where(y => y.Kind == Kind.Raw || y.IsComment())];
        string word = head.Count > 0 ? head[0].Text : "";
        List<string> access = [.. modifiers.Where(m => m is "public" or "protected" or "private")];
        List<string> turned;
        if (word is "class" or "interface" or "enum" or "record")
        {
            (turned, kind) = TypeHeader(t, e, stop, word, head, modifiers, access);
            if (head.Count > 1) classes.Add((stack.Count, head[1].Text));
        }
        else if (word == "delegate") (turned, kind) = (access.Count > 0 ? access : ["internal"], Body.Code);
        else
        {
            turned = MemberModifiers(stop, head, modifiers, access, stack[^1], classes.Count);
            kind = Body.Code;
            if (modifiers is ["static"] && head.Count == 0 && stop == "{" && classes.Count > 0)
            {
                (turned, head) = (["static"], [TokenList.Name(classes[^1].Name), TokenList.Operator("("), TokenList.Operator(")")]);
            }
        }

        List<Token> made = [.. turned.Where(_ => !(turned is ["internal"] && word == "")).Select(m => TokenList.Name(m))];
        if (made.Count == 0 && head.Count > 0) head[0].First = true;
        if (made.Count > 0) (made[0].First, made[0].Blank) = (true, kept.Count == 0 && t[i].Blank);
        t.Splice(i, e, [.. kept, .. made, .. head]);
        return (kept.Count + made.Count + head.Count, kind, word);
    }

    private static (List<string> Modifiers, Body Body) TypeHeader(
        List<Token> t, int e, string stop, string word, List<Token> head, List<string> modifiers, List<string> access)
    {
        List<string> turned = access.Count > 0 ? access : ["internal"];
        if (turned is ["protected"]) turned.Add("internal"); // Java's package, which has the tests, sees it
        if (modifiers.Contains("abstract")) turned.Add("abstract");
        if (modifiers.Contains("final") && word == "class") turned.Add("sealed");
        if (word == "enum") // C#'s implement nothing
        {
            int cut = head.FindIndex(y => y.Text == "implements");
            if (cut >= 0) head.RemoveRange(cut, head.Count - cut);
        }

        bool based = false;
        for (int n = 0; n < head.Count; n++)
        {
            Token y = head[n];
            if (y.Text == "extends" && word == "class") based = true;
            if (y.Text is "extends" or "implements") (y.Kind, y.Text) = (Kind.Operator, head.Take(n).Any(z => z.Text == ":") ? "," : ":");
        }

        if (word == "record" && stop == "(" && t.Close(e) + 1 is var after && after < t.Count && t[after].Text == "implements")
        {
            (t[after].Kind, t[after].Text) = (Kind.Operator, ":");
        }

        bool isSealed = turned.Contains("sealed");
        Body body = word == "interface" ? Body.Interface : isSealed ? based ? Body.Sealed : Body.SealedPlain : based ? Body.Class : Body.Plain;
        return (turned, body);
    }

    private static List<string> MemberModifiers(string stop, List<Token> head, List<string> modifiers, List<string> access, Body owner, int nesting)
    {
        bool method = stop == "(";
        string name = head.Count > 0 ? head[^1].Text : "";
        bool constructor = method && head.Count == 1;
        List<string> turned = owner == Body.Interface ? [] : access.Count > 0 ? [.. access] : ["internal"];
        // nobody can derive from it, but Java's package sees the member
        if (owner is Body.Sealed or Body.SealedPlain && turned is ["protected"] && !modifiers.Contains("override")) turned = ["internal"];
        if (modifiers.Contains("static")) turned.Add("static");
        if (modifiers.Contains("abstract")) turned.Add("abstract");
        if (modifiers.Contains("override") && (owner is Body.Class or Body.Sealed || name is "ToString" or "Equals" or "GetHashCode"))
        {
            if (modifiers.Contains("final")) turned.Add("sealed");
            turned.Add("override");
        }
        else if (method && !constructor && owner is not (Body.Sealed or Body.SealedPlain or Body.Interface)
            && !modifiers.Any(m => m is "static" or "private" or "final" or "abstract"))
        {
            turned.Add("virtual");
        }

        if (!method && modifiers.Contains("final")) turned.Add("readonly");
        if (modifiers.Contains("volatile")) turned.Add("volatile");
        if (constructor && turned.Contains("private") && nesting > 1) turned[turned.IndexOf("private")] = "internal"; // Java's outer class may call it
        if (constructor) head[0].Text = name;
        return turned;
    }

    /// <summary>Takes anonymous classes out: new X(args) { ... } becomes new AnonymousX(captured), the class follows as text.</summary>
    private List<Lifted> Lift(List<Token> t, Types types, HashSet<string> given, string owner)
    {
        List<Lifted> lifted = [];
        for (int i = 0; i < t.Count; i++)
        {
            if (t[i] is not { Kind: Kind.Name, Text: "new" } || t[i + 1].Kind != Kind.Name || !char.IsUpper(t[i + 1].Text[0])) continue;
            int k = i + 2;
            while (t[k].Text == ".") k += 2;
            if (t[k].Text == "<") k = t.Close(k, "<", ">") + 1;
            if (t[k].Text != "(" || t.Close(k) + 1 >= t.Count || t[t.Close(k) + 1].Text != "{") continue;
            int a = t.Close(k), z = t.Close(a + 1, "{", "}");
            List<Token> parent = t.Between(i + 1, k), arguments = t.Between(k + 1, a), body = t.Between(a + 2, z);
            Types own = Declarations.Of(body);
            var (local, fields, outerClass) = Declarations.Around(t, i, owner);
            string up = new[] { "pclass", "aclass", "bclass", "cclass" }.First(n => !given.Contains(n)); // the instance around this one
            bool whole = ReplaceThis(arguments, up, qualifiedOnly: false) | ReplaceThis(body, up, qualifiedOnly: true);
            List<Token> names = [.. Names(body), .. Names(arguments)];
            List<string> used =
            [
                .. names.Select(y => y.Text.Split('.')[0]).Distinct()
                    .Where(n => !own.ContainsKey(n) && n != up && (local.ContainsKey(n) || given.Contains(n) && !fields.ContainsKey(n))),
            ];
            List<Token> reached = [.. names.Where(y => fields.ContainsKey(y.Text) && !own.ContainsKey(y.Text) && !used.Contains(y.Text))];
            foreach (string n in used)
            {
                if (local.TryGetValue(n, out Declared declared)) types = types.SetItem(n, declared);
            }

            foreach (Token y in reached) y.Text = up + "." + y.Text;
            string stem = "Anonymous" + parent.TakeWhile(y => y.Text != "<").Last().Text.Split('.')[^1];
            string name = Enumerable.Range(1, 999).Select(j => stem + j).Prepend(stem).First(n => !taken.Contains(n));
            taken.Add(name);
            bool needsOuter = reached.Count > 0 || whole;
            Types known = types;
            lifted.Add(new(name, parent, arguments, body,
                [.. needsOuter ? [(outerClass, up)] : Array.Empty<(string, string)>(), .. used.Select(n => (known[n].Full, n))]));
            List<Token> call = [TokenList.Name("new", t[i].First), TokenList.Name(name), TokenList.Operator("(")];
            foreach (string n in needsOuter ? used.Prepend("this") : used)
            {
                if (call.Count > 3) call.Add(TokenList.Operator(","));
                call.Add(TokenList.Name(n));
            }

            t.Splice(i, z + 1, [.. call, TokenList.Operator(")")]);
        }

        return lifted;
    }

    /// <summary>Puts the name of the outer instance where the anonymous class means it: in its body only Outer.this does.</summary>
    private static bool ReplaceThis(List<Token> part, string up, bool qualifiedOnly)
    {
        bool found = false;
        for (int m = 0; m < part.Count; m++)
        {
            if (part[m].Text != "this" || qualifiedOnly && !(m > 1 && part[m - 1].Text == "." && char.IsUpper(part[m - 2].Text[0]))) continue;
            if (qualifiedOnly)
            {
                part.RemoveRange(m - 2, 2);
                m -= 2;
            }

            part[m].Text = up;
            found = true;
        }

        return found;
    }

    /// <summary>The names that stand for themselves: not after a dot, and no call.</summary>
    private static IEnumerable<Token> Names(List<Token> part) =>
        part.Where((y, m) => y.Kind == Kind.Name && !(m > 0 && part[m - 1].Text is "." or "::") && !(m + 1 < part.Count && part[m + 1].Text == "("));

    private List<string> Member(Lifted lifted, Types types, int level)
    {
        var (name, parent, arguments, body, captured) = lifted;
        string parameters = string.Join(", ", captured.Select(c => $"{Render(c.Type)} {(Keywords.Contains(c.Name) ? "@" : "")}{c.Name}"));
        string passed = string.Join(' ', Layout.Show(Loops(Substitute(arguments, types)), 0)).Trim();
        string super = string.Concat(Layout.Show(Substitute(parent, types), 0));
        string call = passed != "" ? $"({passed})" : "";
        foreach (var (type, n) in captured)
        {
            if (n is "pclass" or "aclass" or "bclass") types = types.SetItem(n, new(type, false, type));
        }

        int depth = 0;
        string last = "";
        foreach (Token x in parent)
        {
            depth += TokenList.Nesting(x.Text, "<", ">");
            if (depth == 0 && x.Kind == Kind.Name) last = x.Text;
        }

        Body kind = Interfaces.Contains(last) ? Body.SealedPlain : Body.Sealed;
        List<string> inner = TranslateTokens(body, types, true, level + 1, kind, [.. captured.Select(c => c.Name)], name);
        string pad = new(' ', 4 * level);
        return ["", $"{pad}private sealed class {name}({parameters}) : {super}{call}", pad + "{", .. inner, pad + "}"];
    }

    private string Render(string javaType)
    {
        List<Token> tokens = Java.Scan(javaType);
        Generics(tokens);
        return string.Concat(Layout.Show(Substitute(tokens, Types.Empty), 0));
    }

    private List<string> TranslateTokens(List<Token> t, Types types, bool inside, int level, Body kind, HashSet<string> given, string owner)
    {
        Types declared = Declarations.Of(t);
        foreach (var (name, type) in declared) types = types.SetItem(name, type);
        if (given.Count == 0 && !inside) given = [.. types.Keys.Where(n => !declared.ContainsKey(n))];
        List<Lifted> lifted = Lift(t, types, given, owner);
        List<Token> translated = ReorderModifiers(Loops(Substitute(t, types)), inside, kind);
        List<string> lines = Layout.Show(translated, level);
        foreach (Lifted anonymous in Enumerable.Reverse(lifted))
        {
            var (at, depth) = inside ? Place(lines, "new " + anonymous.Name + "(", level) : (lines.Count, level);
            lines.Splice(at, at, Member(anonymous, types, depth));
        }

        return lines;
    }

    [GeneratedRegex(@"^[^=(]*\b(class|interface|enum|record|struct) \w+")]
    private static partial Regex TypeLine { get; }

    /// <summary>The line after the member that holds a text, and how deep that member is.</summary>
    private static (int At, int Level) Place(List<string> lines, string text, int level)
    {
        static int Deep(string line) => (line.Length - line.TrimStart().Length) / 4;
        int use = lines.FindIndex(line => line.Contains(text));
        if (use < 0) return (lines.Count, level);
        int depth = Deep(lines[use]);
        for (int i = use - 1; i >= 0; i--)
        {
            if (lines[i].Trim() != "{" || Deep(lines[i]) >= depth) continue;
            depth = Deep(lines[i]);
            if (TypeLine.IsMatch(lines[i > 0 ? i - 1 : lines.Count - 1].Trim()))
            {
                level = depth + 1;
                break;
            }
        }

        int end = use;
        while (end < lines.Count && !(lines[end].Trim() != "" && Deep(lines[end]) == level && lines[end].TrimEnd()[^1] is '}' or ';')) end++;
        return (Math.Min(end + 1, lines.Count), level);
    }

    /// <summary>
    /// java: some members of a class, or statements when inside is false. names: extra declarations, name to Java type.
    /// target: the text of the C# file it goes to, for the names that are taken there.
    /// </summary>
    public string Translate(string java, bool inside = true, int level = 1, IReadOnlyDictionary<string, string>? names = null, string target = "")
    {
        taken.Clear();
        taken.UnionWith(Regex.Matches(target, @"class (Anonymous\w+)").Select(match => match.Groups[1].Value));
        if (Regex.IsMatch(java, @"(?m)^import java\.util\.Map\.Entry;")) taken.Add("Map.Entry");
        java = Regex.Replace(java, @"\A/\*\n \* Licensed to.*?\*/\n", "", RegexOptions.Singleline);
        List<Token> t = Java.Scan(Regex.Replace(java, @"^(package|import) [^;]*;.*\n|\bnon-sealed\s+", "", RegexOptions.Multiline));
        Generics(t);
        ExplicitArgumentsAfterName(t);
        Boxes(t);
        Unchecked(t);
        Packages(t);
        Wildcards(t);
        Closers(t);
        Literals(t);
        Diamonds(t);
        Bounds(t);
        Arrays(t);
        Resources(t);
        Catches(t);
        Rethrows(t);
        Unread(t);
        Locks(t);
        Switches(t);
        Iterators(t);
        Formats(t);
        Numbers(t);
        Functional(t);
        Types types = (names ?? new Dictionary<string, string>())
            .ToImmutableDictionary(n => n.Key, n => new Declared(Regex.Split(n.Value, @"\W")[0], n.Value.EndsWith("[]"), n.Value));
        Types visible = types;
        foreach (var (name, declared) in Declarations.Of(t)) visible = visible.SetItem(name, declared);
        Delegates(t, visible);
        return Finish(string.Join('\n', TranslateTokens(t, types, inside, level, Body.Class, [], "Outer")) + "\n");
    }

    /// <summary>x.&lt;T&gt;f() is x.f&lt;T&gt;().</summary>
    private static void ExplicitArgumentsAfterName(List<Token> t)
    {
        for (int i = t.Count - 1; i > 0; i--)
        {
            if (t[i] is not { Text: "<", Mark: "gen" } || t[i - 1].Text != ".") continue;
            int k = t.Close(i, "<", ">") + 1;
            t.Splice(i, k + 1, [t[k], .. t.Between(i, k)]);
        }
    }

    /// <summary>What can only be set right once the text is there.</summary>
    private static string Finish(string text)
    {
        text = Regex.Replace(text, @"\bThreadWrapper (\w+) = Thread\.CurrentThread\(\)", "Thread ${1} = Thread.CurrentThread")
            .Replace("Thread.CurrentThread()", "Thread.CurrentThread");
        text = Regex.Replace(text, @"\bclass (\w+)((?:<[^>\n]*>)?(?:\([^)\n]*\))?) : DocIDMerger\.Sub\b", "class ${1}${2} : DocIDMerger<${1}>.Sub");
        return text.Replace(".Stream().MapToInt(int.IntValue).ToArray()", ".ToArray()")
            .Replace("Runnable::run", "WrapperUtils.Create((Runnable r) => r())");
    }
}
