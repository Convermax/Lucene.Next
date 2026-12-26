using System.Net;
using System.Text;
using System.Text.RegularExpressions;

/// <summary>Turns Javadoc comments into valid .NET XML documentation comments.</summary>
static partial class Comments
{
    private const string ExperimentalText = "This API is experimental and might change in incompatible ways in the next release.";
    private const string InternalText = "This API is for internal purposes only and might change in incompatible ways in the next release.";

    private static readonly Dictionary<string, string> TypeMap = new()
    {
        ["boolean"] = "bool", ["Boolean"] = "bool", ["String"] = "string", ["Object"] = "object", ["byte"] = "byte", ["Byte"] = "byte",
        ["short"] = "short", ["Short"] = "short", ["int"] = "int", ["Integer"] = "int", ["long"] = "long", ["Long"] = "long",
        ["float"] = "float", ["Float"] = "float", ["double"] = "double", ["Double"] = "double", ["char"] = "char", ["Character"] = "char",
        ["Void"] = "JavaVoid", ["CharSequence"] = "string", ["Appendable"] = "TextWriter", ["StringBuilder"] = "StringBuilder", ["StringBuffer"] = "StringBuilder",
        ["List"] = "IList", ["ArrayList"] = "List", ["LinkedList"] = "LinkedList",
        ["Map"] = "Dictionary", ["HashMap"] = "Dictionary", ["LinkedHashMap"] = "Dictionary", ["SortedMap"] = "SortedDictionary", ["NavigableMap"] = "SortedDictionary",
        ["ConcurrentHashMap"] = "ConcurrentDictionary", ["ConcurrentMap"] = "ConcurrentDictionary",
        ["Set"] = "ISet", ["HashSet"] = "HashSet", ["LinkedHashSet"] = "HashSet", ["SortedSet"] = "SortedSet",
        ["Collection"] = "ICollection", ["Iterable"] = "IEnumerable", ["Iterator"] = "IEnumerator", ["Comparator"] = "IComparer", ["Comparable"] = "IComparable",
        ["Supplier"] = "Func", ["Function"] = "Func", ["BiFunction"] = "Func", ["Consumer"] = "Action", ["BiConsumer"] = "Action", ["Predicate"] = "Predicate",
        ["Runnable"] = "Action", ["Callable"] = "Func", ["IntFunction"] = "Func", ["UnaryOperator"] = "Func", ["BiPredicate"] = "Func",
        ["IntPredicate"] = "Func", ["LongPredicate"] = "Func", ["LongConsumer"] = "Action", ["LongSupplier"] = "Func",
        ["ToLongFunction"] = "Func", ["DoubleToLongFunction"] = "Func", ["LongToDoubleFunction"] = "Func", ["ClassLoader"] = "Assembly", ["Duration"] = "TimeSpan", ["Enumeration"] = "IEnumerator",
        ["Executor"] = "TaskScheduler", ["ExecutorService"] = "TaskScheduler",
        ["Future"] = "Task", ["CompletableFuture"] = "Task",
        ["RejectedExecutionException"] = "TaskSchedulerException",
        ["SameThreadExecutorService"] = "SameThreadTaskScheduler",
        ["AtomicInteger"] = "AtomicInt32", ["AtomicLong"] = "AtomicInt64", ["FloatBuffer"] = "SingleBuffer",
        ["ByteBuffer"] = "ByteBuffer", ["IntBuffer"] = "IntBuffer", ["LongBuffer"] = "LongBuffer", ["ShortBuffer"] = "ShortBuffer",
        ["Closeable"] = "IDisposable", ["AutoCloseable"] = "IDisposable", ["InputStream"] = "Stream", ["OutputStream"] = "Stream",
        ["Reader"] = "TextReader", ["Writer"] = "TextWriter", ["Path"] = "FileSystemInfo", ["File"] = "FileSystemInfo",
        ["Thread"] = "ThreadWrapper", ["ByteArrayOutputStream"] = "MemoryStream",
        ["IOException"] = "IOException", ["EOFException"] = "EndOfStreamException", ["FileNotFoundException"] = "FileNotFoundException",
        ["NoSuchFileException"] = "FileNotFoundException", ["UncheckedIOException"] = "IOException",
        ["IllegalArgumentException"] = "ArgumentException", ["IllegalStateException"] = "InvalidOperationException",
        ["UnsupportedOperationException"] = "NotSupportedException", ["NullPointerException"] = "NullReferenceException",
        ["IndexOutOfBoundsException"] = "IndexOutOfRangeException", ["ArrayIndexOutOfBoundsException"] = "IndexOutOfRangeException",
        ["StringIndexOutOfBoundsException"] = "IndexOutOfRangeException", ["ClassCastException"] = "InvalidCastException",
        ["ArithmeticException"] = "OverflowException", ["NumberFormatException"] = "FormatException",
        ["AssertionError"] = "InvalidOperationException", ["RuntimeException"] = "Exception", ["Throwable"] = "Exception", ["Error"] = "Exception",
        ["InterruptedException"] = "System.Threading.ThreadInterruptedException", ["ArrayStoreException"] = "ArrayTypeMismatchException",
        ["AlreadyClosedException"] = "ObjectDisposedException", ["AlreadySetException"] = "InvalidOperationException",
        ["InstantiationException"] = "Exception", ["UndeclaredThrowableException"] = "Exception",
        ["InvocationTargetException"] = "System.Reflection.TargetInvocationException", ["ParseException"] = "FormatException",
        ["ExecutionException"] = "ExecutionException", ["TimeoutException"] = "TimeoutException",
        ["NoSuchElementException"] = "NoSuchElementException", ["ConcurrentModificationException"] = "ConcurrentModificationException",
    };

    private static readonly Dictionary<string, string> ExceptionOverrides = new()
    {
        ["org.apache.lucene.store.AlreadyClosedException"] = "ObjectDisposedException",
        ["org.apache.lucene.queryparser.classic.ParseException"] = "Lucene.QueryParsers.Classic.ParseException",
        ["org.apache.lucene.queryparser.surround.parser.ParseException"] = "Lucene.QueryParsers.Surround.Parser.ParseException",
        ["org.apache.lucene.queryparser.flexible.core.QueryNodeException"] = "Lucene.QueryParsers.Flexible.Core.QueryNodeException",
    };

    private static readonly Dictionary<string, string> MethodMap = new()
    {
        ["close"] = "Dispose", ["hashCode"] = "GetHashCode", ["iterator"] = "GetEnumerator", ["toArray"] = "ToArray", ["getClass"] = "GetType",
        ["getIntraMergeExecutor"] = "GetIntraMergeTaskScheduler", ["intraMergeTaskExecutor"] = "IntraMergeTaskScheduler",
        ["asShortBuffer"] = "AsShortBuffer", ["asIntBuffer"] = "AsIntBuffer", ["asLongBuffer"] = "AsLongBuffer", ["asFloatBuffer"] = "AsFloatBuffer",
    };

    private static readonly HashSet<string> KnownEntities = new(StringComparer.Ordinal) { "amp", "lt", "gt", "quot", "apos" };

    /// <summary>Converts a Javadoc (<c>/** ... */</c> or <c>///</c>) comment into <c>///</c> XML doc lines.</summary>
    public static List<string> FromJavadoc(string comment, Func<string, string?>? resolveCref = null, string? currentMember = null, Names? names = null, string? currentType = null)
    {
        string normalized = comment.Replace("\r\n", "\n");
        List<string> lines = normalized.TrimStart().StartsWith("///", StringComparison.Ordinal)
            ? [.. normalized.Split('\n').Select(line => TripleSlashMargin.Replace(line, "").TrimEnd())]
            : [.. TrimJavadocFence(normalized).Split('\n').Select(line => StarMargin.Replace(line, "").TrimEnd())];
        while (lines.Count > 0 && lines[0].Length == 0) lines.RemoveAt(0);
        while (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
        if (lines.Count == 0) return [];

        int tagIdx = lines.FindIndex(l => BlockTagStart.IsMatch(l.TrimStart()));
        if (tagIdx < 0) tagIdx = lines.Count;
        List<Section> sections = [];
        if (tagIdx > 0)
        {
            string summary = TrimBlankLines(string.Join('\n', lines.Take(tagIdx)));
            if (summary.Length > 0) sections.Add(new("summary", "", summary));
        }
        foreach (string block in SplitBlockTags(lines.Skip(tagIdx))) AddTagSection(sections, block);
        return EmitSections(sections, resolveCref, currentMember, names, currentType);
    }

    /// <summary>Translates a Java type or member reference (e.g. <c>Foo#bar(String, int)</c>) into C# syntax.</summary>
    public static string TranslateCref(string javaRef, Names? names = null, string? currentType = null)
    {
        string s = javaRef.Trim();
        bool leadingHash = s.StartsWith('#');
        if (leadingHash) s = s[1..];
        int paren = s.IndexOf('(');
        string head = paren >= 0 ? s[..paren] : s, tail = paren >= 0 ? s[paren..] : "";
        int hash = head.IndexOf('#');
        string typePart = hash >= 0 ? head[..hash] : leadingHash ? "" : head;
        string memberPart = hash >= 0 ? head[(hash + 1)..] : leadingHash ? head : "";
        string csType = typePart.Length > 0 ? TranslateJavaType(typePart, names) : "";
        if (memberPart.Length == 0 && csType.Length == 0 && tail.Length == 0) return javaRef.Trim();
        string csMember = "";
        string csArgs = tail.Length > 0 ? TranslateArgs(tail, names) : "";
        if (memberPart.Length > 0)
        {
            bool allCaps = memberPart.Length > 1 && memberPart.All(c => char.IsUpper(c) || char.IsDigit(c) || c == '_');
            bool isCtor = csType.Length > 0 && memberPart == typePart.Split('.').Last();
            if (isCtor)
            {
                csMember = csType.Split('.').Last();
            }
            else if (names is not null)
            {
                string? owner = csType.Length > 0 ? csType : currentType;
                if (tail.Length > 0)
                {
                    int argCount = CountArgs(tail);
                    CallMatch resolved = names.ResolveCall(owner, memberPart, argCount);
                    if (resolved.Kind == CallKind.Property || resolved.Kind == CallKind.Setter)
                    {
                        csMember = resolved.Name;
                        csArgs = "";
                    }
                    else if (resolved.Kind == CallKind.Method)
                    {
                        csMember = resolved.Name;
                    }
                    else
                    {
                        csMember = MethodMap.TryGetValue(memberPart, out string? mapped) ? mapped : Names.Capitalize(memberPart);
                    }
                }
                else
                {
                    csMember = names.ResolveMemberInComment(owner, memberPart, 0)
                        ?? (allCaps ? Names.PascalConstant(memberPart)
                            : MethodMap.TryGetValue(memberPart, out string? mapped) ? mapped
                            : char.IsLower(memberPart[0]) ? Names.Capitalize(memberPart) : memberPart);
                }
            }
            else
            {
                csMember = allCaps ? Names.PascalConstant(memberPart)
                    : MethodMap.TryGetValue(memberPart, out string? mapped) ? mapped
                    : tail.Length > 0 || char.IsLower(memberPart[0]) ? char.ToUpperInvariant(memberPart[0]) + memberPart[1..] : memberPart;
            }
        }
        return csType.Length > 0 && csMember.Length > 0 ? $"{csType}.{csMember}{csArgs}" : csType.Length > 0 ? csType + csArgs : csMember + csArgs;
    }

    private static int CountArgs(string parenArgs)
    {
        int close = FindMatching(parenArgs, 0, '(', ')');
        if (parenArgs.Length < 2 || parenArgs[0] != '(' || close < 0) return 0;
        string inner = parenArgs[1..close].Trim();
        return inner.Length == 0 ? 0 : SplitTopLevelCommas(inner).Count(p => p.Length > 0);
    }

    private sealed record Section(string Kind, string Attr, string Body);
    private static string TrimJavadocFence(string s)
    {
        string b = s.Trim();
        if (b.StartsWith("/**", StringComparison.Ordinal)) b = b[3..];
        if (b.EndsWith("*/", StringComparison.Ordinal)) b = b[..^2];
        return b;
    }

    private static string CleanCode(string s) => Whitespace.Replace(s.Trim(), " ");

    private static List<string> SplitBlockTags(IEnumerable<string> lines)
    {
        List<string> blocks = [];
        StringBuilder? cur = null;
        foreach (string line in lines)
        {
            if (BlockTagStart.IsMatch(line.TrimStart())) { if (cur is not null) blocks.Add(cur.ToString().TrimEnd()); cur = new(line.TrimStart()); }
            else cur?.Append('\n').Append(line);
        }
        if (cur is not null) blocks.Add(cur.ToString().TrimEnd());
        return blocks;
    }

    private static void AddTagSection(List<Section> sections, string raw)
    {
        var (name, rest) = SplitFirstWord(raw.Trim());
        switch (name)
        {
            case "@param":
                var (pName, desc) = SplitFirstWord(rest);
                sections.Add(pName.StartsWith('<') && pName.EndsWith('>') ? new("typeparam", pName[1..^1], desc) : new("param", pName, desc));
                break;
            case "@return": sections.Add(new("returns", "", rest)); break;
            case "@throws" or "@exception":
                var (exName, exDesc) = SplitFirstWord(rest);
                sections.Add(new("exception", exName, exDesc));
                break;
            case "@see": sections.Add(new("see", "", rest)); break;
            case "@deprecated": sections.Add(new("remarks", "", rest.Length > 0 ? $"Deprecated: {rest}" : "Deprecated.")); break;
            case "@since": sections.Add(new("remarks", "", rest.Length > 0 ? $"Since: {rest}" : "Since.")); break;
            case "@lucene.experimental": sections.Add(new("remarks", "", ExperimentalText)); break;
            case "@lucene.internal": sections.Add(new("remarks", "", InternalText)); break;
            default: sections.Add(new("remarks", "", raw.Trim())); break;
        }
    }

    private static List<string> EmitSections(List<Section> sections, Func<string, string?>? resolveCref, string? currentMember, Names? names, string? currentType)
    {
        List<string> output = [], seeAlso = [], remarks = [];
        void AddRemark(string text) { string t = text.Trim(); if (t.Length > 0 && !remarks.Contains(t, StringComparer.Ordinal)) remarks.Add(t); }

        foreach (Section sec in sections)
        {
            switch (sec.Kind)
            {
                case "summary":
                    if (ConvertRichText(sec.Body, resolveCref, currentMember, true, null, names, currentType) is { } sum && sum.Trim().Length > 0) EmitWrapped(output, "summary", "", sum);
                    break;
                case "param" or "typeparam":
                    EmitInlineOrMultiline(output, sec.Kind, $" name=\"{EscapeXmlAttr(sec.Attr)}\"", ConvertRichText(sec.Body, resolveCref, currentMember, true, null, names, currentType));
                    break;
                case "returns":
                    if (ConvertRichText(sec.Body, resolveCref, currentMember, true, null, names, currentType) is { } ret && ret.Trim().Length > 0) EmitInlineOrMultiline(output, "returns", "", ret);
                    break;
                case "exception":
                    string exBody = ConvertRichText(sec.Body, resolveCref, currentMember, true, null, names, currentType), exCref = MapExceptionCref(sec.Attr, resolveCref, names);
                    if (exCref.Length > 0) EmitInlineOrMultiline(output, "exception", $" cref=\"{EscapeXmlAttr(exCref)}\"", exBody);
                    else AddRemark($"Throws <c>{EscapeXmlText(CleanCode(sec.Attr))}</c>" + (exBody.Length > 0 ? ": " + exBody : ""));
                    break;
                case "remarks": AddRemark(ConvertRichText(sec.Body, resolveCref, currentMember, true, null, names, currentType)); break;
                case "see": CollectSeeAlso(sec.Body, resolveCref, currentMember, seeAlso, AddRemark, names, currentType); break;
            }
        }
        if (remarks.Count == 1) EmitInlineOrMultiline(output, "remarks", "", remarks[0]);
        else if (remarks.Count > 1) EmitWrapped(output, "remarks", "", string.Join("\n", remarks.Select(r => r.Contains("<para>", StringComparison.Ordinal) ? r : $"<para>{r}</para>")));
        output.AddRange(seeAlso);
        return output;
    }

    private static void CollectSeeAlso(string raw, Func<string, string?>? resolveCref, string? currentMember, List<string> seeAlso, Action<string> addRemark, Names? names, string? currentType)
    {
        string s = raw.Trim();
        if (s.Length == 0) return;
        if (s.StartsWith("<a ", StringComparison.OrdinalIgnoreCase) && AnchorHref.Match(s) is { Success: true } am)
        {
            string href = am.Groups[1].Value is { Length: > 0 } g1 ? g1 : am.Groups[2].Value is { Length: > 0 } g2 ? g2 : am.Groups[3].Value;
            string label = ConvertRichText(am.Groups[4].Value, resolveCref, currentMember, false, null, names, currentType).Trim();
            if (href.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || href.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                EmitInlineOrMultiline(seeAlso, "seealso", $" href=\"{EscapeXmlAttr(href)}\"", label.Length > 0 ? label : EscapeXmlText(href));
            else addRemark($"See {(label.Length > 0 ? label : EscapeXmlText(href))}");
            return;
        }
        if (s.StartsWith('"')) { addRemark($"See {EscapeXmlText(s)}"); return; }
        var (target, labelRaw) = SplitLinkTargetAndLabel(s);
        string labelXml = labelRaw.Length > 0 ? ConvertRichText(labelRaw, resolveCref, currentMember, false, null, names, currentType).Trim() : "";
        if (ResolveLinkTarget(target, resolveCref, out string display, names, currentType) is { } resolved)
        {
            if (labelXml.Length > 0) EmitInlineOrMultiline(seeAlso, "seealso", $" cref=\"{EscapeXmlAttr(resolved)}\"", labelXml);
            else seeAlso.Add($"/// <seealso cref=\"{EscapeXmlAttr(resolved)}\"/>");
        }
        else addRemark(labelXml.Length > 0 ? $"See <c>{EscapeXmlText(CleanCode(display))}</c> ({labelXml})" : $"See <c>{EscapeXmlText(CleanCode(display))}</c>");
    }

    private static string MapExceptionCref(string raw, Func<string, string?>? resolveCref, Names? names)
    {
        string s = raw.Trim();
        if (s.Length == 0) return "";
        if (ExceptionOverrides.TryGetValue(s, out string? mapped)) return resolveCref is null ? mapped : resolveCref(mapped) ?? "Exception";
        string simple = s[(s.LastIndexOf('.') + 1)..];
        if (TypeMap.TryGetValue(simple, out string? known) && (s.StartsWith("java.", StringComparison.Ordinal) || !s.Contains('.')))
            return resolveCref is null ? known : resolveCref(known) ?? "Exception";
        if (s.StartsWith("System.", StringComparison.Ordinal)) return resolveCref is null ? s : resolveCref(s) ?? s;
        string cs = TranslateJavaType(s, names);
        return resolveCref is null ? cs : resolveCref(cs) ?? "";
    }

    private static string? ResolveLinkTarget(string javaTarget, Func<string, string?>? resolveCref, out string display, Names? names, string? currentType)
    {
        bool explicitMember = javaTarget.TrimStart().StartsWith('#');
        string cs = TranslateCref(javaTarget, names, currentType);
        display = cs;
        if (resolveCref is null) return cs;
        if (resolveCref(explicitMember ? "#" + cs : cs) is { } resolved) return resolved;
        int paren = cs.IndexOf('(');
        return paren > 0 && (explicitMember || cs[..paren].Contains('.')) ? resolveCref((explicitMember ? "#" : "") + cs[..paren]) : null;
    }

    private static void EmitWrapped(List<string> output, string tag, string attrs, string content)
    {
        output.Add($"/// <{tag}{attrs}>");
        foreach (string line in content.Split('\n')) output.Add(line.Length > 0 ? "/// " + line : "///");
        output.Add($"/// </{tag}>");
    }

    private static void EmitInlineOrMultiline(List<string> output, string tag, string attrs, string content)
    {
        if (!content.Contains('\n')) { output.Add($"/// <{tag}{attrs}>{content}</{tag}>"); return; }
        string[] lines = content.Split('\n');
        output.Add($"/// <{tag}{attrs}>{lines[0]}");
        for (int i = 1; i < lines.Length - 1; i++) output.Add(lines[i].Length > 0 ? "/// " + lines[i] : "///");
        output.Add($"/// {lines[^1]}</{tag}>");
    }

    private static string ConvertRichText(string input, Func<string, string?>? resolveCref, string? currentMember, bool allowParagraphs, List<string>? sharedSlots = null, Names? names = null, string? currentType = null)
    {
        if (input.Length == 0) return "";
        bool isRoot = sharedSlots is null;
        List<string> slots = sharedSlots ?? [];
        string Save(string xml) { slots.Add(xml); return $"\uE000{slots.Count - 1}\uE001"; }

        string s = input.Replace("\r\n", "\n")
            .Replace("@lucene.experimental", ExperimentalText, StringComparison.Ordinal)
            .Replace("@lucene.internal", InternalText, StringComparison.Ordinal);
        s = PreBlock.Replace(s, m =>
        {
            string inner = StripEnclosingCode(m.Groups[1].Value);
            inner = ReplaceInlineBraceTags(inner, resolveCref, currentMember, true, Save, names, currentType);
            return Save($"<code>\n{TrimBlankLines(RestoreSlots(EscapeXmlText(inner), slots))}\n</code>");
        });
        s = AnchorEmpty.Replace(s, "");
        s = AnchorHref.Replace(s, m =>
        {
            string href = (m.Groups[1].Value is { Length: > 0 } g1 ? g1 : m.Groups[2].Value is { Length: > 0 } g2 ? g2 : m.Groups[3].Value).Trim();
            string label = ConvertRichText(m.Groups[4].Value, resolveCref, currentMember, false, slots, names, currentType).Trim();
            if (href.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || href.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return Save($"<see href=\"{EscapeXmlAttr(href)}\">{(label.Length > 0 ? label : EscapeXmlText(href))}</see>");
            if (HtmlClassLink.Match(href) is { Success: true } cm)
            {
                string? resolved = ResolveLinkTarget(cm.Groups[1].Value + (cm.Groups[2].Success ? "#" + cm.Groups[2].Value : ""), resolveCref, out string display, names, currentType);
                if (resolved is not null) return Save(label.Length > 0 ? $"<see cref=\"{EscapeXmlAttr(resolved)}\">{label}</see>" : $"<see cref=\"{EscapeXmlAttr(resolved)}\"/>");
                return Save(label.Length > 0 ? label : $"<c>{EscapeXmlText(CleanCode(display))}</c>");
            }
            return Save(label.Length > 0 ? label : EscapeXmlText(href));
        });
        s = ReplaceInlineBraceTags(s, resolveCref, currentMember, false, Save, names, currentType);
        s = CodeHtml.Replace(s, m => Save($"<c>{CleanCode(EscapeXmlPreservingSlots(m.Groups[1].Value))}</c>"));
        s = TableHtml.Replace(s, m => Save(ConvertTable(m.Groups[1].Value, resolveCref, currentMember, slots, names, currentType)));
        while (ListHtml.IsMatch(s)) s = ListHtml.Replace(s, m => Save(ConvertList(m.Groups[1].Value, m.Groups[2].Value, resolveCref, currentMember, slots, names, currentType)));
        s = HeadingHtml.Replace(s, m => Save($"<para><b>{ConvertRichText(m.Groups[1].Value, resolveCref, currentMember, false, slots, names, currentType).Trim()}</b></para>"));
        s = BrHtml.Replace(s, _ => Save("<br/>"));
        s = SupHtml.Replace(s, m => m.Groups[1].Value.Trim() is var v && v is "th" or "st" or "nd" or "rd" ? v : "^" + ConvertRichText(v, resolveCref, currentMember, false, slots, names, currentType));
        s = SubHtml.Replace(s, m => "_" + ConvertRichText(m.Groups[1].Value, resolveCref, currentMember, false, slots, names, currentType));
        s = TtHtml.Replace(s, m => Save($"<c>{CleanCode(EscapeXmlPreservingSlots(m.Groups[1].Value))}</c>"));
        s = FormatTag.Replace(s, m => Save($"<{(m.Groups[1].Value == "/" ? "/" : "")}{(m.Groups[2].Value.ToLowerInvariant() is "strong" or "u" or "b" ? "b" : "i")}>"));
        s = ParaMarker.Replace(s, "\uE002PARA\uE003");
        s = EscapeXmlPreservingSlots(s);

        if (!isRoot) return s.Replace("\uE002PARA\uE003", " ", StringComparison.Ordinal).Trim();
        s = RestoreSlots(s, slots);
        s = allowParagraphs ? NormalizeParagraphs(s) : s.Replace("\uE002PARA\uE003", " ", StringComparison.Ordinal);
        return BalanceInlineTags(s.Trim());
    }

    private static string StripEnclosingCode(string inner)
    {
        string t = inner.Trim();
        if (CodeHtmlExact.Match(t) is { Success: true } cm) return cm.Groups[1].Value;
        if (t.StartsWith("{@code", StringComparison.Ordinal) && t.Length > 6 && char.IsWhiteSpace(t[6]) && FindMatching(t, 0, '{', '}') == t.Length - 1)
            return t[7..^1].TrimStart('\n');
        return inner;
    }

    private static string ReplaceInlineBraceTags(string s, Func<string, string?>? resolveCref, string? currentMember, bool insidePre, Func<string, string> save, Names? names, string? currentType)
    {
        if (!s.Contains("{@", StringComparison.Ordinal)) return s;
        StringBuilder sb = new(s.Length);
        for (int i = 0; i < s.Length;)
        {
            int at = s.IndexOf("{@", i, StringComparison.Ordinal);
            if (at < 0) { sb.Append(s, i, s.Length - i); break; }
            sb.Append(s, i, at - i);
            int nameEnd = at + 2;
            while (nameEnd < s.Length && (char.IsLetterOrDigit(s[nameEnd]) || s[nameEnd] is '.' or '_' or '-')) nameEnd++;
            string tag = s[(at + 2)..nameEnd];
            int close = FindMatching(s, at, '{', '}');
            if (close < 0) { string rest = s[nameEnd..].TrimStart(); sb.Append(insidePre ? rest : save($"<c>{EscapeXmlText(CleanCode(rest))}</c>")); break; }
            string rawBody = s[nameEnd..close], body = rawBody.StartsWith(' ') ? rawBody[1..] : rawBody;
            switch (tag)
            {
                case "code" or "literal": sb.Append(insidePre ? body : save($"<c>{EscapeXmlText(CleanCode(body))}</c>")); break;
                case "link" or "linkplain":
                    var (target, labelRaw) = SplitLinkTargetAndLabel(Whitespace.Replace(body.Trim(), " "));
                    string? resolved = ResolveLinkTarget(target, resolveCref, out string display, names, currentType);
                    sb.Append(insidePre ? (labelRaw.Length > 0 ? labelRaw : display)
                        : resolved is not null ? save(labelRaw.Length > 0 ? $"<see cref=\"{EscapeXmlAttr(resolved)}\">{EscapeXmlText(labelRaw)}</see>" : $"<see cref=\"{EscapeXmlAttr(resolved)}\"/>")
                        : save(labelRaw.Length > 0 ? EscapeXmlText(labelRaw) : $"<c>{EscapeXmlText(CleanCode(display))}</c>"));
                    break;
                case "value":
                    string vt = body.Trim();
                    if (vt.Length == 0 && !string.IsNullOrEmpty(currentMember)) vt = "#" + currentMember;
                    if (vt.Length == 0) break;
                    string? vr = ResolveLinkTarget(vt, resolveCref, out string vd, names, currentType);
                    sb.Append(insidePre ? vd : save(vr is not null ? $"<see cref=\"{EscapeXmlAttr(vr)}\"/>" : $"<c>{EscapeXmlText(CleanCode(vd))}</c>"));
                    break;
                case "inheritDoc": sb.Append(insidePre ? "" : save("<inheritdoc/>")); break;
                case "docRoot": break;
                default: sb.Append(insidePre ? body : save($"<c>{EscapeXmlText(CleanCode(body))}</c>")); break;
            }
            i = close + 1;
        }
        return sb.ToString();
    }

    private static string ConvertList(string listKind, string inner, Func<string, string?>? resolveCref, string? currentMember, List<string> slots, Names? names, string? currentType)
    {
        StringBuilder sb = new($"<list type=\"{(listKind.Equals("ol", StringComparison.OrdinalIgnoreCase) ? "number" : "bullet")}\">\n");
        string[] items = LiSplit.Split(inner);
        for (int i = 1; i < items.Length; i++)
            if (ConvertRichText(LiClose.Replace(items[i], "").Trim(), resolveCref, currentMember, false, slots, names, currentType).Trim() is { Length: > 0 } item)
                sb.Append($"<item><description>{item}</description></item>\n");
        return sb.Append("</list>").ToString();
    }

    private static string ConvertTable(string inner, Func<string, string?>? resolveCref, string? currentMember, List<string> slots, Names? names, string? currentType)
    {
        StringBuilder sb = new();
        if (CaptionHtml.Match(inner) is { Success: true } cap && ConvertRichText(cap.Groups[1].Value, resolveCref, currentMember, false, slots, names, currentType).Trim() is { Length: > 0 } ct)
            sb.Append($"<para><b>{ct}</b></para>\n");
        sb.Append("<list type=\"table\">\n");
        foreach (Match row in TrHtml.Matches(inner))
        {
            var cells = CellHtml.Matches(row.Groups[1].Value).Select(c =>
                (IsHeader: c.Groups[1].Value.Equals("th", StringComparison.OrdinalIgnoreCase), Text: ConvertRichText(c.Groups[2].Value, resolveCref, currentMember, false, slots, names, currentType).Trim())).ToList();
            if (cells.Count == 0) continue;
            string rowTag = cells.All(c => c.IsHeader) ? "listheader" : "item";
            sb.Append($"<{rowTag}>\n");
            for (int c = 0; c < cells.Count; c++) sb.Append($"<{(c == 0 ? "term" : "description")}>{cells[c].Text}</{(c == 0 ? "term" : "description")}>\n");
            sb.Append($"</{rowTag}>\n");
        }
        return sb.Append("</list>").ToString();
    }

    private static string TranslateJavaType(string type, Names? names = null)
    {
        string s = type.Trim();
        if (s.EndsWith("...", StringComparison.Ordinal)) return TranslateJavaType(s[..^3], names) + "[]";
        if (s.EndsWith("[]", StringComparison.Ordinal)) return TranslateJavaType(s[..^2], names) + "[]";
        int lt = s.IndexOf('<');
        if (lt >= 0 && s.EndsWith('>')) return $"{TranslateJavaType(s[..lt], names)}{{{string.Join(", ", SplitTopLevelCommas(s[(lt + 1)..^1]).Select(a => TranslateJavaType(a, names)))}}}";
        if (TypeMap.TryGetValue(s, out string? mapped)) return mapped;
        if (s.StartsWith("org.apache.lucene.", StringComparison.Ordinal))
        {
            string[] parts = [.. s["org.apache.lucene.".Length..].Split('.').Where(p => p.Length > 0).Select(p => char.IsLower(p[0]) ? Modules.Package(p) : p)];
            if (parts.Length >= 2 && Names.MovedNestedType(parts[^2], parts[^1]) is { } moved)
                return string.Join('.', parts[..^2].Append(moved).Prepend("Lucene"));
            if (names is not null && parts.Length >= 1)
                parts[^1] = names.MapTypeName(parts[^1], enclosingType: parts.Length >= 2 ? parts[^2] : null);
            return string.Join('.', parts.Prepend("Lucene"));
        }
        if (s.StartsWith("java.", StringComparison.Ordinal) || s.StartsWith("javax.", StringComparison.Ordinal))
            return TypeMap.GetValueOrDefault(s[(s.LastIndexOf('.') + 1)..], s);
        if (s.Contains('.') && s.Split('.').All(p => p.Length > 0 && char.IsUpper(p[0])))
        {
            string[] parts = s.Split('.');
            if (parts.Length == 2 && Names.MovedNestedType(parts[0], parts[1]) is { } moved) return moved;
            if (names is not null)
            {
                parts[^1] = names.MapTypeName(parts[^1], enclosingType: parts[^2]);
                if (parts.Length >= 2) parts[^2] = names.MapTypeName(parts[^2]);
            }
            return string.Join('.', parts.Select(p => TypeMap.GetValueOrDefault(p, p)));
        }
        return names is not null ? names.MapTypeName(s) : s;
    }

    private static string TranslateArgs(string parenArgs, Names? names = null)
    {
        int close = FindMatching(parenArgs, 0, '(', ')');
        if (parenArgs.Length < 2 || parenArgs[0] != '(' || close < 0) return parenArgs;
        string inner = parenArgs[1..close].Trim();
        return inner.Length == 0 ? "()" : "(" + string.Join(", ", SplitTopLevelCommas(inner).Where(p => p.Length > 0).Select(p => TranslateJavaType(FirstParamType(p), names))) + ")";
    }

    private static string FirstParamType(string p)
    {
        for (int i = 0, angle = 0; i < p.Length; i++)
        {
            if (p[i] == '<') angle++;
            else if (p[i] == '>' && angle > 0) angle--;
            else if (char.IsWhiteSpace(p[i]) && angle == 0)
            {
                string left = p[..i].Trim(), right = p[(i + 1)..].Trim();
                if (left is "final" or "const") return FirstParamType(right);
                return right.StartsWith("[]", StringComparison.Ordinal) || right.StartsWith("...", StringComparison.Ordinal) ? left + right.Split(' ', 2)[0] : left;
            }
        }
        return p;
    }

    private static List<string> SplitTopLevelCommas(string text)
    {
        List<string> parts = [];
        for (int i = 0, start = 0, angle = 0, paren = 0; i <= text.Length; i++)
        {
            if (i == text.Length || (text[i] == ',' && angle == 0 && paren == 0)) { parts.Add(text[start..i].Trim()); start = i + 1; }
            else if (text[i] == '<') angle++; else if (text[i] == '>' && angle > 0) angle--;
            else if (text[i] == '(') paren++; else if (text[i] == ')' && paren > 0) paren--;
        }
        return parts;
    }

    private static (string Target, string Label) SplitLinkTargetAndLabel(string s)
    {
        string t = s.Trim();
        for (int i = 0, paren = 0; i < t.Length; i++)
        {
            if (t[i] == '(') paren++; else if (t[i] == ')' && paren > 0) paren--;
            else if (char.IsWhiteSpace(t[i]) && paren == 0) return (t[..i].Trim(), t[(i + 1)..].Trim());
        }
        return (t, "");
    }

    private static string EscapeXmlText(string s)
    {
        if (s.Length == 0) return s;
        StringBuilder sb = new(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == '<') sb.Append("&lt;"); else if (c == '>') sb.Append("&gt;");
            else if (c == '&' && TryReadEntity(s, i, out string ent, out int end))
            {
                bool keep = KnownEntities.Contains(ent) || (ent.Length >= 2 && ent[0] == '#' && (ent[1] is 'x' or 'X' ? ent.Length > 2 && ent[2..].All(Uri.IsHexDigit) : ent[1..].All(char.IsAsciiDigit)));
                if (keep) sb.Append('&').Append(ent).Append(';');
                else foreach (char dc in WebUtility.HtmlDecode($"&{ent};")) sb.Append(dc switch { '<' => "&lt;", '>' => "&gt;", '&' => "&amp;", _ => dc.ToString() });
                i = end;
            }
            else if (c == '&') sb.Append("&amp;"); else sb.Append(c);
        }
        return sb.ToString();
    }

    private static string EscapeXmlAttr(string s) => EscapeXmlText(s).Replace("\"", "&quot;", StringComparison.Ordinal);

    private static bool TryReadEntity(string s, int amp, out string name, out int semi)
    {
        name = ""; semi = -1;
        for (int j = amp + 1, limit = Math.Min(s.Length, amp + 16); j < limit; j++)
        {
            if (s[j] == ';') { if (j == amp + 1) return false; name = s[(amp + 1)..j]; semi = j; return true; }
            if (!(char.IsLetterOrDigit(s[j]) || (j == amp + 1 && s[j] == '#'))) return false;
        }
        return false;
    }

    private static string EscapeXmlPreservingSlots(string s)
    {
        StringBuilder sb = new(s.Length);
        for (int i = 0; i < s.Length;)
        {
            int a = s.IndexOf('\uE000', i), p = s.IndexOf('\uE002', i), next = a < 0 ? p : p < 0 ? a : Math.Min(a, p);
            if (next < 0) { sb.Append(EscapeXmlText(s[i..])); break; }
            if (next > i) sb.Append(EscapeXmlText(s[i..next]));
            int end = s.IndexOf(s[next] == '\uE000' ? '\uE001' : '\uE003', next);
            if (end < 0) { sb.Append(EscapeXmlText(s[next..])); break; }
            sb.Append(s, next, end - next + 1); i = end + 1;
        }
        return sb.ToString();
    }

    private static string RestoreSlots(string s, List<string> slots)
    {
        while (s.Contains('\uE000'))
        {
            string next = SlotToken.Replace(s, m => slots[int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)]);
            if (next == s) break; s = next;
        }
        return s;
    }

    private static string NormalizeParagraphs(string s)
    {
        if (!s.Contains("\uE002PARA\uE003", StringComparison.Ordinal)) return s;
        List<string> chunks = [];
        foreach (string part in s.Split("\uE002PARA\uE003").Select(TrimBlankLines))
        {
            for (int i = 0; i < part.Length;)
            {
                Match m = BlockElement.Match(part, i);
                if (!m.Success) { if (TrimBlankLines(part[i..]) is { Length: > 0 } tail) chunks.Add($"<para>\n{tail}\n</para>"); break; }
                if (TrimBlankLines(part[i..m.Index]) is { Length: > 0 } before) chunks.Add($"<para>\n{before}\n</para>");
                chunks.Add(m.Value.Trim()); i = m.Index + m.Length;
            }
        }
        return string.Join("\n", chunks);
    }

    private static string BalanceInlineTags(string s)
    {
        Stack<string> open = new();
        StringBuilder sb = new(s.Length);
        for (int i = 0; i < s.Length;)
        {
            if (s[i] != '<') { sb.Append(s[i++]); continue; }
            int gt = s.IndexOf('>', i);
            if (gt < 0) { sb.Append("&lt;"); i++; continue; }
            string tagText = s[i..(gt + 1)];
            Match tm = AnyXmlTag.Match(tagText);
            if (!tm.Success) { sb.Append(tagText); i = gt + 1; continue; }
            string name = tm.Groups[2].Value.ToLowerInvariant();
            if (tagText.EndsWith("/>", StringComparison.Ordinal) || name == "br") sb.Append(tagText);
            else if (tm.Groups[1].Value != "/") { open.Push(name); sb.Append(tagText); }
            else if (open.Contains(name)) { while (open.Count > 0) { string top = open.Pop(); sb.Append($"</{top}>"); if (top == name) break; } }
            i = gt + 1;
        }
        while (open.Count > 0) sb.Append($"</{open.Pop()}>");
        return sb.ToString();
    }

    private static int FindMatching(string s, int openIdx, char open, char close)
    {
        for (int i = openIdx, depth = 0; i < s.Length; i++) { if (s[i] == open) depth++; else if (s[i] == close && --depth == 0) return i; }
        return -1;
    }

    private static string TrimBlankLines(string s)
    {
        string[] lines = s.Replace("\r\n", "\n").Split('\n');
        int start = 0, end = lines.Length - 1;
        while (start <= end && lines[start].Trim().Length == 0) start++;
        while (end >= start && lines[end].Trim().Length == 0) end--;
        return start > end ? "" : string.Join('\n', lines[start..(end + 1)]);
    }

    private static (string Head, string Tail) SplitFirstWord(string s)
    {
        string t = s.Trim(); int idx = 0;
        while (idx < t.Length && !char.IsWhiteSpace(t[idx])) idx++;
        return idx == t.Length ? (t, "") : (t[..idx], t[(idx + 1)..].TrimStart());
    }

    [GeneratedRegex(@"^\s*\*? ?")] private static partial Regex StarMargin { get; }
    [GeneratedRegex(@"^\s*/// ?")] private static partial Regex TripleSlashMargin { get; }
    [GeneratedRegex(@"\s+")] private static partial Regex Whitespace { get; }
    [GeneratedRegex(@"^@(?:param|return|throws|exception|see|deprecated|since|author|version|lucene\.)(?:\b|$)")] private static partial Regex BlockTagStart { get; }
    [GeneratedRegex(@"<pre\b[^>]*>([\s\S]*?)</pre>", RegexOptions.IgnoreCase)] private static partial Regex PreBlock { get; }
    [GeneratedRegex(@"^<code\b[^>]*>([\s\S]*?)</code>$", RegexOptions.IgnoreCase)] private static partial Regex CodeHtmlExact { get; }
    [GeneratedRegex(@"<code\b[^>]*>([\s\S]*?)</code>", RegexOptions.IgnoreCase)] private static partial Regex CodeHtml { get; }
    [GeneratedRegex(@"<a\s+(?:id|name)\s*=\s*(?:""[^""]*""|'[^']*'|[^\s>]+)\s*>\s*</a>", RegexOptions.IgnoreCase)] private static partial Regex AnchorEmpty { get; }
    [GeneratedRegex(@"<a\s+[^>]*?href\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+))[^>]*>([\s\S]*?)</a>", RegexOptions.IgnoreCase)] private static partial Regex AnchorHref { get; }
    [GeneratedRegex(@"/([A-Z]\w*)\.html(?:#([\w$]+))?$")] private static partial Regex HtmlClassLink { get; }
    [GeneratedRegex(@"<table\b[^>]*>([\s\S]*?)</table>", RegexOptions.IgnoreCase)] private static partial Regex TableHtml { get; }
    [GeneratedRegex(@"<caption\b[^>]*>([\s\S]*?)</caption>", RegexOptions.IgnoreCase)] private static partial Regex CaptionHtml { get; }
    [GeneratedRegex(@"<tr\b[^>]*>([\s\S]*?)</tr>", RegexOptions.IgnoreCase)] private static partial Regex TrHtml { get; }
    [GeneratedRegex(@"<(th|td)\b[^>]*>([\s\S]*?)</\1>", RegexOptions.IgnoreCase)] private static partial Regex CellHtml { get; }
    [GeneratedRegex(@"<(ul|ol)\b[^>]*>((?:(?!<(?:ul|ol)\b)[\s\S])*?)</\1>", RegexOptions.IgnoreCase)] private static partial Regex ListHtml { get; }
    [GeneratedRegex(@"<li\b[^>]*>", RegexOptions.IgnoreCase)] private static partial Regex LiSplit { get; }
    [GeneratedRegex(@"</li>", RegexOptions.IgnoreCase)] private static partial Regex LiClose { get; }
    [GeneratedRegex(@"<h[1-6]\b[^>]*>([\s\S]*?)</h[1-6]>", RegexOptions.IgnoreCase)] private static partial Regex HeadingHtml { get; }
    [GeneratedRegex(@"<br\s*/?>", RegexOptions.IgnoreCase)] private static partial Regex BrHtml { get; }
    [GeneratedRegex(@"<sup\b[^>]*>([\s\S]*?)</sup>", RegexOptions.IgnoreCase)] private static partial Regex SupHtml { get; }
    [GeneratedRegex(@"<sub\b[^>]*>([\s\S]*?)</sub>", RegexOptions.IgnoreCase)] private static partial Regex SubHtml { get; }
    [GeneratedRegex(@"<tt\b[^>]*>([\s\S]*?)</tt>", RegexOptions.IgnoreCase)] private static partial Regex TtHtml { get; }
    [GeneratedRegex(@"<(/?)(strong|em|u|b|i)\b[^>]*>", RegexOptions.IgnoreCase)] private static partial Regex FormatTag { get; }
    [GeneratedRegex(@"<(/?)([a-zA-Z][a-zA-Z0-9]*)\b[^>]*>")] private static partial Regex AnyXmlTag { get; }
    [GeneratedRegex(@"</?(?:p|para)\b[^>]*>", RegexOptions.IgnoreCase)] private static partial Regex ParaMarker { get; }
    [GeneratedRegex(@"<list\b[^>]*>[\s\S]*?</list>|<code>[\s\S]*?</code>", RegexOptions.IgnoreCase)] private static partial Regex BlockElement { get; }
    [GeneratedRegex(@"\uE000(\d+)\uE001")] private static partial Regex SlotToken { get; }
}
