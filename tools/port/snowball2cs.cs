#!/usr/bin/env dotnet
#:include shared/Tool.cs
#:include shared/Java.cs

// Translates the stemmers that Snowball's generator wrote for Java, as Lucene holds them, into C#.
// It knows only what the generator writes, and stops at anything else.
//
// usage: dotnet tools/port/snowball2cs.cs <java repository> <commit> <output folder>      all stemmers of that commit; removes the others
//        dotnet tools/port/snowball2cs.cs <java file or folder> <output folder>

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

const string JavaFolder = "lucene/analysis/common/src/java/org/tartarus/snowball/ext";

switch (args)
{
    case [var repository, var commit, var output]:
        TranslateCommit(repository, commit, output);
        break;
    case [var source, var output]:
        TranslatePath(source, output);
        break;
    default:
        throw Usage();
}

void TranslateCommit(string repository, string commit, string output)
{
    string[] sources = Stemmers(Lines(Git("-C", repository, "ls-tree", "--name-only", commit, $"{JavaFolder}/")));
    if (sources is []) throw Stop($"No *Stemmer.java files found at {commit} in {JavaFolder}");
    HashSet<string> written = [.. sources.Select(source => Write(source, Git("-C", repository, "show", $"{commit}:{source}"), output))];
    foreach (string existing in Directory.GetFiles(output))
        if (existing.EndsWith("Stemmer.cs") && !written.Contains(Path.GetFileName(existing))) File.Delete(existing);
    Console.WriteLine($"Translated {written.Count} stemmers from {commit} to {output}");
}

void TranslatePath(string source, string output)
{
    if (File.Exists(source))
    {
        Console.WriteLine($"Translated {Write(source, ReadJava(source), output)} to {output}");
    }
    else if (Directory.Exists(source))
    {
        string[] names = Stemmers(Directory.GetFiles(source).Select(path => Path.GetFileName(path)));
        if (names is []) throw Stop($"No *Stemmer.java files found in {source}");
        foreach (string name in names) Write(name, ReadJava(Path.Combine(source, name)), output);
        Console.WriteLine($"Translated {names.Length} stemmers from {source} to {output}");
    }
    else
    {
        throw Stop($"Path not found: {source}");
    }
}

static string[] Stemmers(IEnumerable<string> files) =>
    [.. files.Where(file => file.EndsWith("Stemmer.java")).Order()];

// Neither a byte order mark nor bytes that are not UTF-8 may pass unnoticed.
static string ReadJava(string path) => new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(File.ReadAllBytes(path));

/// <summary>Writes the C# of one Java file into the output folder, and gives back its name there.</summary>
static string Write(string source, string java, string output)
{
    string csharp;
    try
    {
        csharp = new Translator(java.ReplaceLineEndings("\n")).Translate();
    }
    catch (FormatException refusal)
    {
        throw Stop($"{source}: {refusal.Message}");
    }

    string name = $"{Path.GetFileNameWithoutExtension(source)}.cs";
    Directory.CreateDirectory(output);
    File.WriteAllText(Path.Combine(output, name), csharp);
    return name;
}

/// <summary>A label of Java that statements are inside of, and the label of C# that stands after it.</summary>
sealed record Label(string Name, string Target)
{
    public bool Used { get; set; }
}

/// <summary>Writes one stemmer class in C#, line by line, while it walks through the Java.</summary>
sealed class Translator(string java)
{
    readonly List<string> written = [];
    readonly Stack<Label> labels = new();
    int indent, labelCount;
    string className = "";

    public string Translate()
    {
        List<Token> tokens = Scan();
        if (tokens.Count < 2 || !tokens.Reads(0, "package")) throw new FormatException("missing package declaration");
        int at = tokens.Semicolon(0);
        string package = tokens.Between(1, at).Joined();
        if (package != "org.tartarus.snowball.ext") throw tokens[0].Refuse($"unexpected package {package}");
        for (at++; tokens.Reads(at, "import"); at++) at = tokens.Semicolon(at);
        while (tokens.Reads(at, "@")) at = AfterAnnotation(tokens, at);

        // public class <name> extends org.tartarus.snowball.SnowballStemmer {
        if (at + 4 >= tokens.Count || !tokens.Reads(at, "public", "class")) throw tokens[at].Refuse("expected public class declaration");
        className = Identifier(tokens[at + 2], "class name");
        if (!tokens.Reads(at + 3, "extends")) throw tokens[at + 3].Refuse($"expected extends clause for {className}");
        int open = at + 4;
        while (open < tokens.Count && !tokens.Reads(open, "{")) open++;
        string parent = tokens.Between(at + 4, open).Joined();
        if (parent != "org.tartarus.snowball.SnowballStemmer") throw tokens[at + 4].Refuse($"unexpected base class {parent}");
        int close = tokens.Close(open, "{", "}");
        if (close != tokens.Count - 1) throw tokens[close + 1].Refuse("unexpected tokens after class body");
        List<Token> body = tokens.Between(open + 1, close);
        CheckSupported(body);

        if (GeneratedFrom() is { } origin) Line(origin);
        Line("// Translated to C# by tools/port/snowball2cs.cs.");
        Line();
        Line("namespace Snowball;");
        Line();
        Line($"public class {className} : SnowballStemmer");
        Braces(() => Members(body));
        return string.Concat(written.Select(line => $"{line}\n"));
    }

    /// <summary>The pieces of the Java without its comments. What the generator never writes is refused here.</summary>
    List<Token> Scan()
    {
        List<Token> tokens = Java.Scan(java);
        foreach (Token token in tokens)
        {
            if (token.Kind == Kind.TextBlock) throw token.Refuse("text blocks are not supported");
            if (token.Kind == Kind.Number && !Numbers.Whole.IsMatch(token.Text)) throw token.Refuse($"unsupported number {token.Text}");
        }

        return [.. tokens.Where(token => token.Kind is not (Kind.DocComment or Kind.BlockComment or Kind.LineComment))];
    }

    /// <summary>The comment before the package that names the Snowball source of the stemmer.</summary>
    string? GeneratedFrom() => Lines(java)
        .Select(line => line.Trim())
        .TakeWhile(line => !line.StartsWith("package "))
        .FirstOrDefault(line => line.StartsWith("// Generated from "));

    static string Identifier(Token token, string what)
    {
        if (token.Kind != Kind.Name) throw token.Refuse($"expected identifier for {what}, got {token.Text}");
        if (Keywords.OfCSharpOnly.Contains(token.Text)) throw token.Refuse($"identifier {token.Text} collides with C# keyword");
        return token.Text;
    }

    static void CheckSupported(List<Token> body)
    {
        for (int i = 0; i < body.Count; i++)
        {
            Token token = body[i];
            if (token is { Kind: Kind.Operator, Text: ">>>" or ">>>=" or "->" or "::" or "..." }) throw token.Refuse($"unsupported operator {token.Text}");
            if (token.Kind != Kind.Name) continue;
            // The one place where Object may stand: boolean equals(Object o).
            if (token.Text == "Object" && i >= 2 && body.Reads(i - 2, "equals", "(")) continue;
            if (Keywords.Unsupported.Contains(token.Text)) throw token.Refuse($"unsupported keyword {token.Text}");
            Identifier(token, "name");
        }
    }

    static int AfterAnnotation(List<Token> tokens, int at)
    {
        if (at + 1 >= tokens.Count || tokens[at + 1].Kind != Kind.Name) throw tokens[at].Refuse("invalid annotation");
        return tokens.Reads(at + 2, "(") ? tokens.Close(at + 2) + 1 : at + 2;
    }

    void Line(string text = "") => written.Add(text == "" ? "" : new string(' ', 4 * indent) + text);

    void Braces(Action inside, string end = "}")
    {
        Line("{");
        indent++;
        inside();
        indent--;
        Line(end);
    }

    void Members(List<Token> body)
    {
        int first = written.Count;
        for (int at = 0; at < body.Count;)
        {
            bool isOverride = false;
            for (; body.Reads(at, "@"); at = AfterAnnotation(body, at))
            {
                string annotation = at + 1 < body.Count ? body[at + 1].Text : "";
                if (annotation == "Override") isOverride = true;
                else if (annotation != "SuppressWarnings") throw body[at].Refuse($"unsupported annotation @{annotation}");
            }

            int start = at;
            while (at < body.Count && body[at].Text is "public" or "protected" or "private" or "static" or "final") at++;
            List<string> modifiers = [.. body.Between(start, at).Select(token => token.Text)];
            if (modifiers is []) throw body[at].Refuse($"unexpected member starting with {body[at].Text}");
            if (body.Reads(at, "class")) throw body[at].Refuse("nested classes are not supported");

            // The type may be qualified, like java.lang.invoke.MethodHandles.Lookup, and may be an array.
            if (at >= body.Count || body[at].Kind != Kind.Name) throw body[at].Refuse("expected type name");
            int typeStart = at++;
            while (body.Reads(at, ".") && at + 1 < body.Count && body[at + 1].Kind == Kind.Name) at += 2;
            string type = body.Between(typeStart, at).Joined();
            if (body.Reads(at, "[", "]"))
            {
                type += "[]";
                at += 2;
            }

            if (at >= body.Count) throw body[start].Refuse("truncated member declaration");
            if (body.Reads(at, "<")) throw body[at].Refuse("generics are not supported");
            Token name = body[at++];
            Identifier(name, "member name");

            if (body.Reads(at, "("))
            {
                int parametersEnd = body.Close(at);
                List<Token> parameters = body.Between(at + 1, parametersEnd);
                if (!body.Reads(parametersEnd + 1, "{")) throw name.Refuse($"expected method body for {name}");
                int end = body.Close(parametersEnd + 1, "{", "}");
                if (written.Count > first) Line();
                Method(modifiers, isOverride, type, name, parameters, body.Between(parametersEnd + 2, end));
                at = end + 1;
            }
            else
            {
                int semicolon = body.Semicolon(at);
                if (at < semicolon && !body.Reads(at, "=")) throw body[at].Refuse($"expected = or ; in field {name}");
                List<Token> value = body.Between(at + 1, semicolon);
                at = semicolon + 1;
                // What only Java needs.
                if (type == "java.lang.invoke.MethodHandles.Lookup" || name.Text == "serialVersionUID") continue;
                if (written.Count > first && type is "Among[]" or "char[]" && modifiers.Contains("static")) Line();
                Field(modifiers, type, name, value);
            }
        }
    }

    void Field(List<string> modifiers, string type, Token name, List<Token> value)
    {
        if (type is not ("Among[]" or "char[]" or "int" or "boolean")) throw name.Refuse($"unsupported field type {type} for {name}");
        string csharpType = type == "boolean" ? "bool" : type;
        string declaration = $"{string.Join(' ', modifiers.Select(modifier => modifier == "final" ? "readonly" : modifier))} {csharpType} {name}";
        if (type == "Among[]") AmongArray(declaration, name, value);
        else if (type == "char[]" && modifiers.Contains("static")) CharArray(declaration, name, value);
        else if (value is []) Line($"{declaration};");
        else Line($"{declaration} = {Expression.Translate(value)};");
    }

    void CharArray(string declaration, Token name, List<Token> value)
    {
        if (value is not [{ Text: "{" }, .., { Text: "}" }]) throw name.Refuse($"expected array initializer for {name}");
        List<string> items = [];
        foreach (Token token in value.Take(1..^1).Where(token => token.Text != ","))
        {
            if (token.Kind != Kind.Number) throw token.Refuse($"expected numeric literal in char[] {name}, got {token.Text}");
            if (Numbers.Value(token) is < 0 or > char.MaxValue) throw token.Refuse($"char[] value out of range: {token.Text}");
            items.Add($"(char){token.Text}");
        }

        string all = string.Join(", ", items);
        if (all.Length <= 92)
        {
            Line($"{declaration} = {{ {all} }};");
            return;
        }

        Line($"{declaration} =");
        string[] rows = [.. items.Chunk(12).Select(row => string.Join(", ", row))];
        Braces(() =>
        {
            foreach (string row in rows[..^1]) Line($"{row},");
            Line(rows[^1]);
        }, "};");
    }

    void AmongArray(string declaration, Token name, List<Token> value)
    {
        if (value is not [{ Text: "{" }, .., { Text: "}" }]) throw name.Refuse($"expected Among[] initializer for {name}");
        List<List<Token>> elements = [.. value.Between(1, value.Count - 1).SplitAtCommas()];
        Line($"{declaration} =");
        Braces(() =>
        {
            for (int i = 0; i < elements.Count; i++)
            {
                if (elements[i] is []) continue;
                string comma = i + 1 < elements.Count && elements[i + 1] is not [] ? "," : "";
                Line($"{Among(elements[i], name)}{comma}");
            }
        }, "};");
    }

    /// <summary>One entry of an Among array. A method that Java names by a string becomes a lambda.</summary>
    string Among(List<Token> element, Token array)
    {
        if (element is not [_, _, _, _, .., { Text: ")" }] || !element.Reads(0, "new", "Among", "("))
            throw element[0].Refuse($"unexpected Among element in {array}");
        List<List<Token>> arguments = element.Between(3, element.Count - 1).SplitAtCommas();
        if (arguments.Count is not (3 or 5)) throw element[0].Refuse($"unsupported Among arity {arguments.Count} in {array}");
        string plain = string.Join(", ", arguments.Take(3).Select(Expression.Translate));
        if (arguments.Count == 3) return $"new Among({plain})";
        if (arguments[3] is not [{ Kind: Kind.String, Text: var method }]) throw element[0].Refuse($"expected string method name in Among in {array}");
        if (arguments[4] is not [{ Text: "methodObject" }]) throw element[0].Refuse($"expected methodObject in Among in {array}");
        return $"new Among({plain}, static s => (({className})s).{method[1..^1]}())";
    }

    void Method(List<string> modifiers, bool isOverride, string type, Token name, List<Token> parameters, List<Token> body)
    {
        switch (name.Text, type, isOverride, parameters)
        {
            case ("stem", "boolean", true, []):
                Body("public override bool Stem()", body);
                break;
            case ("equals", "boolean", true, [{ Text: "Object" }, { Text: var other }]):
                Expect(body, name, "return", other, "instanceof", className, ";");
                Line($"public override bool Equals(object? {other})");
                Braces(() => Line($"return {other} is {className};"));
                break;
            case ("hashCode", "int", true, []):
                Expect(body, name, "return", className, ".", "class", ".", "getName", "(", ")", ".", "hashCode", "(", ")", ";");
                Line("public override int GetHashCode()");
                Braces(() => Line($"return typeof({className}).FullName!.GetHashCode();"));
                break;
            default:
                if (isOverride) throw name.Refuse($"unexpected @Override method {name}");
                if (parameters is not []) throw name.Refuse($"unexpected parameters on method {name}");
                if (type is not ("boolean" or "int")) throw name.Refuse($"unsupported return type {type} on {name}");
                Body($"{string.Join(' ', modifiers)} {(type == "boolean" ? "bool" : type)} {name}()", body);
                break;
        }
    }

    static void Expect(List<Token> body, Token method, params ReadOnlySpan<string> texts)
    {
        if (body.Count != texts.Length || !body.Reads(0, texts)) throw method.Refuse($"unexpected {method}() body: {body.Joined(" ")}");
    }

    void Body(string signature, List<Token> body)
    {
        labelCount = 0;
        Line(signature);
        Braces(() => Statements(body));
    }

    // Each of the methods for a statement takes the place where it starts and gives back the place after it.
    void Statements(List<Token> tokens)
    {
        for (int at = 0; at < tokens.Count;)
        {
            at = tokens[at] switch
            {
                { Kind: Kind.Name } when tokens.Reads(at + 1, ":") => Labelled(tokens, at),
                { Text: "{" } => Block(tokens, at, Statements),
                { Text: "if" } => If(tokens, at),
                { Text: "while" or "for" } => Loop(tokens, at),
                { Text: "switch" } => Conditional(tokens, at, "switch", Cases),
                { Text: "break" } => Break(tokens, at),
                { Text: "continue" } => Continue(tokens, at),
                { Text: "return" } => Return(tokens, at),
                _ => Simple(tokens, at),
            };
        }
    }

    int Block(List<Token> tokens, int open, Action<List<Token>> inside)
    {
        int close = tokens.Close(open, "{", "}");
        Braces(() => inside(tokens.Between(open + 1, close)));
        return close + 1;
    }

    /// <summary>A keyword, a condition in brackets and a block.</summary>
    int Conditional(List<Token> tokens, int at, string keyword, Action<List<Token>> inside)
    {
        int close = tokens.Close(at + 1);
        string condition = Expression.Translate(tokens.Between(at + 2, close));
        if (!tokens.Reads(close + 1, "{")) throw tokens[at].Refuse($"expected {{ after {keyword} (...)");
        Line($"{keyword} ({condition})");
        return Block(tokens, close + 1, inside);
    }

    int Loop(List<Token> tokens, int at) => Conditional(tokens, at, tokens[at].Text, Statements);

    int If(List<Token> tokens, int at)
    {
        at = Conditional(tokens, at, "if", Statements);
        while (tokens.Reads(at, "else"))
        {
            at++;
            if (tokens.Reads(at, "if"))
            {
                at = Conditional(tokens, at, "else if", Statements);
            }
            else if (tokens.Reads(at, "{"))
            {
                Line("else");
                at = Block(tokens, at, Statements);
            }
            else
            {
                throw tokens[at].Refuse("expected { or if after else");
            }
        }

        return at;
    }

    /// <summary>C# has no "break label": the label moves behind its statement, where a goto can reach it.</summary>
    int Labelled(List<Token> tokens, int at)
    {
        Token name = tokens[at];
        if (name.Text == "default") throw name.Refuse("unexpected default: outside switch");
        Label label = new(name.Text, $"{name}_{labelCount++}");
        at += 2;
        if (at >= tokens.Count) throw name.Refuse($"dangling label {name}");
        labels.Push(label);
        at = tokens[at].Text switch
        {
            "{" => Block(tokens, at, Statements),
            "while" or "for" => Loop(tokens, at),
            var other => throw tokens[at].Refuse($"unsupported target {other} for label {name}"),
        };
        labels.Pop();
        if (label.Used) Line($"{label.Target}: ;");
        return at;
    }

    int Break(List<Token> tokens, int at)
    {
        if (tokens.Reads(at + 1, ";"))
        {
            Line("break;");
            return at + 2;
        }

        if (!tokens.Reads(at + 2, ";") || tokens[at + 1].Kind != Kind.Name) throw tokens[at].Refuse("unsupported break syntax");
        string name = tokens[at + 1].Text;
        Label label = labels.FirstOrDefault(label => label.Name == name) ?? throw tokens[at].Refuse($"unresolved label {name}");
        label.Used = true;
        Line($"goto {label.Target};");
        return at + 3;
    }

    int Continue(List<Token> tokens, int at)
    {
        if (!tokens.Reads(at + 1, ";")) throw tokens[at].Refuse("labeled continue is not supported");
        Line("continue;");
        return at + 2;
    }

    int Return(List<Token> tokens, int at)
    {
        int semicolon = tokens.Semicolon(at);
        Line(semicolon == at + 1 ? "return;" : $"return {Expression.Translate(tokens.Between(at + 1, semicolon))};");
        return semicolon + 1;
    }

    /// <summary>A declaration, an assignment or a call.</summary>
    int Simple(List<Token> tokens, int at)
    {
        int semicolon = tokens.Semicolon(at);
        List<Token> statement = tokens.Between(at, semicolon);
        Line(statement is [_, _, _, _, .., { Text: ")" }] && statement.Reads(0, "System", ".", "arraycopy", "(")
            ? $"Array.Copy({string.Join(", ", Expression.Arguments(statement[0], "System.arraycopy", statement.Between(4, statement.Count - 1), 5))});"
            : $"{Expression.Translate(statement)};");
        return semicolon + 1;
    }

    void Cases(List<Token> tokens)
    {
        for (int at = 0; at < tokens.Count;)
        {
            if (tokens[at].Text is not ("case" or "default")) throw tokens[at].Refuse("expected case/default inside switch");
            while (at < tokens.Count && tokens[at].Text is "case" or "default")
            {
                if (tokens[at].Text == "case")
                {
                    int colon = at + 1;
                    while (colon < tokens.Count && !tokens.Reads(colon, ":")) colon++;
                    Line($"case {Expression.Translate(tokens.Between(at + 1, colon))}:");
                    at = colon + 1;
                }
                else
                {
                    if (!tokens.Reads(at + 1, ":")) throw tokens[at].Refuse("malformed default:");
                    Line("default:");
                    at += 2;
                }
            }

            // The statements run up to the next case or default that is not inside braces.
            int start = at;
            for (int depth = 0; at < tokens.Count; at++)
            {
                if (tokens[at].Text == "{") depth++;
                else if (tokens[at].Text == "}") depth--;
                if (depth == 0 && tokens[at].Text is "case" or "default") break;
            }

            List<Token> statements = tokens.Between(start, at);
            if (statements is []) continue;
            indent++;
            Statements(statements);
            indent--;
            // C# does not let one case run into the next.
            string last = written[^1].Trim();
            bool leaves = last is "break;" or "return;"
                || last.StartsWith("return ") || last.StartsWith("goto ");
            if (!leaves) throw statements[^1].Refuse($"unsupported switch fallthrough ending with {last}");
        }
    }
}

/// <summary>Turns a Java expression into C#: a few calls and names change, and the spaces are set anew.</summary>
static class Expression
{
    public static string Translate(List<Token> tokens)
    {
        List<string> parts = [];
        for (int at = 0; at < tokens.Count; at++)
        {
            Token token = tokens[at];
            if (tokens.Reads(at, "Arrays", ".", "copyOfRange", "("))
            {
                int close = tokens.Close(at + 3);
                string[] range = Arguments(token, "Arrays.copyOfRange", tokens.Between(at + 4, close), 3);
                parts.Add($"{range[0]}[{range[1]}..{range[2]}]");
                at = close;
            }
            else if (tokens.Reads(at, "new", "CharArraySequence", "("))
            {
                int close = tokens.Close(at + 2);
                string[] sequence = Arguments(token, "CharArraySequence", tokens.Between(at + 3, close), 2);
                parts.Add($"new ReadOnlySpan<char>({sequence[0]}, 0, {sequence[1]})");
                at = close;
            }
            else if (tokens.Reads(at, ".", "length"))
            {
                parts.Add(".Length");
                at++;
            }
            else if (token.Text is "(" or "[")
            {
                string end = token.Text == "(" ? ")" : "]";
                int close = tokens.Close(at, token.Text, end);
                parts.Add($"{token}{Translate(tokens.Between(at + 1, close))}{end}");
                at = close;
            }
            else
            {
                parts.Add(token.Text == "boolean" ? "bool" : token.Text);
            }
        }

        return Join(parts);
    }

    /// <summary>The translated arguments of a call of which only one form is known.</summary>
    public static string[] Arguments(Token call, string name, List<Token> inside, int count)
    {
        List<List<Token>> arguments = inside.SplitAtCommas();
        if (arguments.Count != count) throw call.Refuse($"{name} expected {count} args");
        return [.. arguments.Select(Translate)];
    }

    static string Join(List<string> parts)
    {
        StringBuilder joined = new();
        for (int i = 0; i < parts.Count; i++)
        {
            if (i > 0 && NeedsSpace(i > 1 ? parts[i - 2] : "", parts[i - 1], parts[i])) joined.Append(' ');
            joined.Append(parts[i]);
        }

        return joined.ToString();
    }

    static bool NeedsSpace(string before, string previous, string next)
    {
        if (previous is "(" or "[" or "." or "!" or "++" or "--" || next is ")" or "]" or "." or "," or ";" or "++" or "--") return false;
        // A minus sign stays with its number.
        if (previous == "-" && (before is "" or "," or "+=" or "-=" or "(" or "[" || OpensOperand(before))) return false;
        return next[0] switch
        {
            '(' => OpensOperand(previous) || previous is "if" or "while" or "for" or "switch" or "+=" or "-=" or "+" or "-" or "*" or "/" or "%",
            '[' => OpensOperand(previous),
            '.' => false,
            _ => true,
        };
    }

    static bool OpensOperand(string text) => text is "=" or "return" or "&&" or "||" or "==" or "!=" or "<" or ">" or "<=" or ">=";
}

static class Keywords
{
    /// <summary>Words that C# keeps for itself and Java, as far as the generator writes it, does not.</summary>
    public static readonly HashSet<string> OfCSharpOnly =
    [
        "as", "base", "bool", "byte", "catch", "checked", "const", "decimal", "delegate", "do", "double", "enum", "event", "explicit", "extern",
        "finally", "fixed", "float", "foreach", "goto", "implicit", "in", "interface", "internal", "is", "lock", "namespace", "object", "operator",
        "out", "override", "params", "readonly", "ref", "sbyte", "sealed", "short", "sizeof", "stackalloc", "string", "struct", "throw", "try",
        "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual", "volatile",
    ];

    /// <summary>Words of Java that stand for something this translator cannot do.</summary>
    public static readonly HashSet<string> Unsupported =
    [
        "catch", "do", "finally", "synchronized", "throw", "throws", "try", "enum", "interface", "super", "native", "volatile", "transient",
        "assert", "byte", "short", "float", "double", "Object",
    ];
}

static partial class Numbers
{
    /// <summary>The whole numbers the generator writes. Java knows more kinds, which are refused.</summary>
    [GeneratedRegex(@"^(?:0[xX][0-9a-fA-F_]+|\d+)[lL]?$")]
    public static partial Regex Whole { get; }

    /// <summary>The value of a number without a suffix, in decimal or hexadecimal; a leading zero would mean octal.</summary>
    public static long Value(Token number)
    {
        string text = number.Text;
        bool hexadecimal = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase);
        bool octal = !hexadecimal && text.StartsWith('0') && text.Any(digit => digit != '0');
        string digits = hexadecimal ? text[2..].Replace("_", "") : text;
        NumberStyles style = hexadecimal ? NumberStyles.AllowHexSpecifier : NumberStyles.None;
        return !octal && long.TryParse(digits, style, CultureInfo.InvariantCulture, out long value)
            ? value
            : throw number.Refuse($"unsupported number {text}");
    }
}

/// <summary>Looking at a run of Java tokens.</summary>
static class Tokens
{
    public static FormatException Refuse(this Token token, string why) => new($"line {token.Line}: {why}");

    /// <summary>Whether these texts stand at a place, one token each.</summary>
    public static bool Reads(this List<Token> tokens, int at, params ReadOnlySpan<string> texts)
    {
        if (at + texts.Length > tokens.Count) return false;
        for (int i = 0; i < texts.Length; i++)
            if (tokens[at + i].Text != texts[i]) return false;
        return true;
    }

    /// <summary>The tokens from one place up to another, as far as there are any.</summary>
    public static List<Token> Between(this List<Token> tokens, int start, int end) => [.. tokens.Take(start..end)];

    public static string Joined(this List<Token> tokens, string separator = "") => string.Join(separator, tokens);

    public static int Semicolon(this List<Token> tokens, int start)
    {
        for (int i = start; i < tokens.Count; i++)
            if (tokens.Reads(i, ";")) return i;
        throw tokens[start].Refuse("missing semicolon");
    }

    /// <summary>The parts between the commas that are not inside brackets; none for no tokens.</summary>
    public static List<List<Token>> SplitAtCommas(this List<Token> tokens)
    {
        List<List<Token>> parts = [[]];
        int round = 0, square = 0, curly = 0;
        foreach (Token token in tokens)
        {
            switch (token.Text)
            {
                case "(": round++; break;
                case ")": round--; break;
                case "[": square++; break;
                case "]": square--; break;
                case "{": curly++; break;
                case "}": curly--; break;
                case "," when (round, square, curly) is (0, 0, 0):
                    parts.Add([]);
                    continue;
            }

            parts[^1].Add(token);
        }

        return tokens is [] ? [] : parts;
    }
}
