using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.RegularExpressions;

enum CallKind { Unknown, Property, Method, Setter }

readonly record struct PropInfo(string Name, string Type, bool HasSetter, bool IsStatic, bool IsPublic);

readonly record struct MethodInfo(string Name, int MinArgs, int MaxArgs, string ReturnType, bool IsStatic, bool IsPublic);

readonly record struct MemberFieldInfo(string Name, string Type, bool IsStatic, bool IsPublic, bool IsConstant);

readonly record struct CallMatch(CallKind Kind, string Name, string? ReturnType = null);

sealed class LibraryType
{
    public string Name { get; init; } = "";
    public string OwnerPath { get; init; } = "";
    public string Namespace { get; init; } = "";
    public string Kind { get; init; } = "";
    public bool IsGeneric { get; set; }
    public bool IsPublic { get; set; }
    public HashSet<string> Bases { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, PropInfo> Properties { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, List<MethodInfo>> Methods { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, MemberFieldInfo> Fields { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, string> ConstantsByKey { get; } = new(StringComparer.Ordinal);
    public HashSet<string> EnumValues { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, string> EnumValuesByKey { get; } = new(StringComparer.Ordinal);

    public string JavaName => Kind == "interface" && Name.Length > 1 && Name[0] == 'I' && char.IsUpper(Name[1]) ? Name[1..] : Name;
}

sealed class FileHints
{
    public string Namespace { get; init; } = "";
    public HashSet<string> Usings { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, LibraryType> Types { get; } = new(StringComparer.Ordinal);
    public HashSet<string> UsedProperties { get; } = new(StringComparer.Ordinal);
    public HashSet<string> UsedMethods { get; } = new(StringComparer.Ordinal);
    public HashSet<string> UsedTypes { get; } = new(StringComparer.Ordinal);
    public HashSet<string> PropNames { get; } = new(StringComparer.Ordinal);
    public HashSet<string> MethodNames { get; } = new(StringComparer.Ordinal);
    public HashSet<string> FieldNames { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, HashSet<string>> EnumValuesUsed { get; } = new(StringComparer.Ordinal);
}

/// <summary>
/// Declarations read from the C# library files so the translator and comment converter emit .NET names
/// matching what the repository actually declares.
/// </summary>
sealed partial class Names
{
    // Types moved out of their enclosing class (or renamed) when properties took their names in aac3b342f.
    private static readonly Dictionary<(string Outer, string Inner), string> MovedNested = new()
    {
        [("SortField", "Type")] = "SortFieldType",
        [("StoredValue", "Type")] = "StoredValueType",
        [("TotalHits", "Relation")] = "TotalHitsRelation",
        [("RegExp", "Kind")] = "RegExpKind",
        [("CheckIndex", "Level")] = "CheckIndexLevel",
        [("IOContext", "Context")] = "UsageContext",
        [("BooleanClause", "Occur")] = "Occur",
        [("IndexWriterConfig", "OpenMode")] = "OpenMode",
        [("Analyzer", "ReuseStrategy")] = "ReuseStrategy",
        [("MultiTermQuery", "RewriteMethod")] = "RewriteMethod",
        [("MergePolicy", "SizeUnit")] = "SizeUnit",
        [("QuantizedByteVectorValues", "ScalarEncoding")] = "ScalarEncoding",
        [("Column", "Density")] = "Density",
        [("LongColumn", "NumericKind")] = "NumericKind",
        [("CompiledAutomaton", "AUTOMATON_TYPE")] = "CompiledAutomaton.AutomatonType",
        [("FST", "INPUT_TYPE")] = "FST.InputType",
        [("TieredMergePolicy", "MERGE_TYPE")] = "TieredMergePolicy.MergeType",
        [("VectorScorer", "Bulk")] = "IVectorScorer.IBulkClass",
    };

    private static readonly Dictionary<string, string> RenamedFields = new(StringComparer.Ordinal)
    {
        ["intraMergeTaskExecutor"] = "IntraMergeTaskScheduler",
    };

    public static string? RenamedField(string javaField) => RenamedFields.GetValueOrDefault(javaField);

    private static readonly HashSet<string> StatementKeywords =
        ["if", "for", "foreach", "while", "switch", "catch", "using", "lock", "return", "new", "throw", "else", "do", "try", "case", "nameof", "typeof", "sizeof", "where", "yield", "await"];

    private static readonly HashSet<string> Modifiers =
        ["public", "internal", "protected", "private", "static", "abstract", "sealed", "virtual", "override", "readonly", "const", "volatile", "partial", "new", "async", "unsafe", "extern", "ref", "required"];

    private static readonly HashSet<string> CollectionTypes =
        ["IList", "List", "ICollection", "Collection", "ISet", "HashSet", "SortedSet", "Dictionary", "IDictionary", "SortedDictionary", "ConcurrentDictionary", "Queue", "ArrayDeque", "LinkedList", "IReadOnlyList", "IReadOnlyCollection", "IReadOnlyDictionary"];

    private readonly Dictionary<string, List<LibraryType>> typesByCsName = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<LibraryType>> typesByJavaName = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> interfaceByJavaName = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> nonInterfaceByName = new(StringComparer.Ordinal);
    private readonly Dictionary<string, LibraryType> enumsByName = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<(string EnumName, string ValueName)>> enumOwnersByKey = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<(string Namespace, string OwnerPrefix, string Companion)>> wildcardCompanions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> globalPropCount = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> globalPropSetterCount = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> globalMethodCount = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> globalConstByKey = new(StringComparer.Ordinal);
    private readonly HashSet<string> ambiguousConsts = new(StringComparer.Ordinal);
    private readonly HashSet<string> globalPublicFields = new(StringComparer.Ordinal);
    private readonly HashSet<string> globalPublicFieldKeys = new(StringComparer.Ordinal);
    private readonly HashSet<string> globalNonPublicFields = new(StringComparer.Ordinal);

    public HashSet<string> Interfaces { get; } = new(StringComparer.Ordinal);
    public HashSet<string> InterfaceJavaNames { get; } = new(StringComparer.Ordinal);
    public HashSet<string> ImplStripped { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, string> WildcardTypes { get; } = new(StringComparer.Ordinal);
    public long LoadMilliseconds { get; private set; }
    public int FilesScanned { get; private set; }

    public static Names Load(string? root = null)
    {
        Stopwatch sw = Stopwatch.StartNew();
        string repoRoot = FindRoot(root);
        Regex[] excluded = [.. ReadExcluded(repoRoot)];
        List<string> files = [];
        foreach (string dir in Directory.EnumerateDirectories(repoRoot))
        {
            string name = Path.GetFileName(dir);
            if (!name.StartsWith("Lucene", StringComparison.Ordinal) && name != "Snowball") continue;
            if (name == "Lucene.Next") continue;
            foreach (string file in Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                string rel = Path.GetRelativePath(repoRoot, file).Replace('\\', '/');
                if (rel.Contains("/bin/", StringComparison.Ordinal) || rel.Contains("/obj/", StringComparison.Ordinal)) continue;
                if (excluded.Any(r => r.IsMatch(rel))) continue;
                files.Add(rel);
            }
        }

        ConcurrentBag<ParsedFile> parsed = [];
        Parallel.ForEach(files, rel => parsed.Add(ParseFile(Path.Combine(repoRoot, rel.Replace('/', Path.DirectorySeparatorChar)), rel)));

        Names names = new() { FilesScanned = files.Count };
        names.BuildIndices([.. parsed.OrderBy(p => p.Path, StringComparer.Ordinal)]);
        names.LoadMilliseconds = sw.ElapsedMilliseconds;
        return names;
    }

    private static string FindRoot(string? explicitRoot)
    {
        foreach (string? candidate in new[] { explicitRoot, Directory.GetCurrentDirectory(), Path.GetDirectoryName(AppContext.GetData("EntryPointFilePath") as string) })
        {
            for (string? dir = candidate; !string.IsNullOrEmpty(dir); dir = Path.GetDirectoryName(dir))
            {
                if (File.Exists(Path.Combine(dir, "Lucene.sln"))) return dir;
            }
        }

        return Directory.GetCurrentDirectory();
    }

    private static IEnumerable<Regex> ReadExcluded(string repoRoot)
    {
        foreach (string dir in Directory.EnumerateDirectories(repoRoot))
        {
            string project = Path.GetFileName(dir);
            if (!project.StartsWith("Lucene", StringComparison.Ordinal) && project != "Snowball") continue;
            foreach (string csproj in Directory.EnumerateFiles(dir, "*.csproj"))
            {
                foreach (Match rule in CompileRemoveRx.Matches(File.ReadAllText(csproj)))
                {
                    foreach (string part in rule.Groups[1].Value.Split(';'))
                    {
                        string pat = $"{project}/{part.Trim().Replace('\\', '/')}";
                        if (pat.EndsWith('/')) continue;
                        yield return new Regex('^' + Regex.Escape(pat).Replace(@"\*\*/", "(.*/)?").Replace(@"\*\*", ".*").Replace(@"\*", "[^/]*") + '$');
                    }
                }
            }
        }
    }

    private sealed record ExtensionProp(string Target, PropInfo Prop, ParsedFile File);
    private sealed record ExtensionMethod(string Target, MethodInfo Method, ParsedFile File);
    private sealed class ParsedFile(string path)
    {
        public string Path { get; } = path;
        public string Namespace { get; set; } = "";
        public HashSet<string> Usings { get; } = new(StringComparer.Ordinal);
        public List<LibraryType> Types { get; } = [];
        public List<string> Delegates { get; } = [];
        public List<ExtensionProp> ExtensionProps { get; } = [];
        public List<ExtensionMethod> ExtensionMethods { get; } = [];
        public HashSet<string> ImplStripped { get; } = new(StringComparer.Ordinal);
    }

    private void BuildIndices(List<ParsedFile> parsed)
    {
        Dictionary<string, LibraryType> mergedByFull = new(StringComparer.Ordinal);
        List<ExtensionProp> extProps = [];
        List<ExtensionMethod> extMethods = [];

        foreach (ParsedFile pf in parsed)
        {
            foreach (string stripped in pf.ImplStripped) ImplStripped.Add(stripped);
            foreach (string del in pf.Delegates)
            {
                if (!nonInterfaceByName.TryGetValue(del, out HashSet<string>? nsSet)) nonInterfaceByName[del] = nsSet = new(StringComparer.Ordinal);
                nsSet.Add(pf.Namespace);
            }

            extProps.AddRange(pf.ExtensionProps);
            extMethods.AddRange(pf.ExtensionMethods);
            foreach (LibraryType t in pf.Types)
            {
                string key = t.Namespace.Length > 0 ? $"{t.Namespace}.{t.OwnerPath}`{(t.IsGeneric ? "G" : "N")}" : $"{t.OwnerPath}`{(t.IsGeneric ? "G" : "N")}";
                if (!mergedByFull.TryGetValue(key, out LibraryType? target))
                {
                    mergedByFull[key] = target = t;
                }
                else
                {
                    target.IsPublic |= t.IsPublic;
                    target.Bases.UnionWith(t.Bases);
                    foreach (var (pn, pi) in t.Properties) target.Properties.TryAdd(pn, pi);
                    foreach (var (mn, list) in t.Methods)
                    {
                        if (!target.Methods.TryGetValue(mn, out List<MethodInfo>? dst)) target.Methods[mn] = dst = [];
                        dst.AddRange(list);
                    }

                    foreach (var (fn, fi) in t.Fields) target.Fields.TryAdd(fn, fi);
                    foreach (var (ck, cv) in t.ConstantsByKey) target.ConstantsByKey.TryAdd(ck, cv);
                    target.EnumValues.UnionWith(t.EnumValues);
                    foreach (var (ek, ev) in t.EnumValuesByKey) target.EnumValuesByKey.TryAdd(ek, ev);
                }
            }
        }

        // Index merged types.
        foreach (LibraryType t in mergedByFull.Values)
        {
            Add(typesByCsName, t.Name, t);
            Add(typesByJavaName, t.Name, t);
            if (t.Kind == "interface")
            {
                Interfaces.Add(t.Name);
                if (t.OwnerPath.Contains('.')) Interfaces.Add(t.OwnerPath);
                if (t.Name.Length > 1 && t.Name[0] == 'I' && char.IsUpper(t.Name[1]))
                {
                    string jName = t.Name[1..];
                    InterfaceJavaNames.Add(jName);
                    Add(typesByJavaName, jName, t);
                    if (!interfaceByJavaName.TryGetValue(jName, out HashSet<string>? nsSet)) interfaceByJavaName[jName] = nsSet = new(StringComparer.Ordinal);
                    nsSet.Add(t.Namespace);
                }
            }
            else
            {
                if (!nonInterfaceByName.TryGetValue(t.Name, out HashSet<string>? nsSet)) nonInterfaceByName[t.Name] = nsSet = new(StringComparer.Ordinal);
                nsSet.Add(t.Namespace);
            }

            if (t.Kind == "enum")
            {
                enumsByName.TryAdd(t.Name, t);
                if (t.OwnerPath.Contains('.')) enumsByName.TryAdd(t.OwnerPath, t);
                foreach (var (k, v) in t.EnumValuesByKey)
                {
                    if (!enumOwnersByKey.TryGetValue(k, out var owners)) enumOwnersByKey[k] = owners = [];
                    if (!owners.Contains((t.Name, v))) owners.Add((t.Name, v));
                }
            }
        }

        // Attach C# 14 extension(...) properties and classic extension methods to their target types.
        foreach (ExtensionProp ep in extProps)
        {
            if (typesByCsName.TryGetValue(ep.Target, out var targets))
            {
                foreach (LibraryType target in targets)
                {
                    if (target.Namespace.Length == 0 || target.Namespace == ep.File.Namespace || ep.File.Usings.Contains(target.Namespace))
                        target.Properties.TryAdd(ep.Prop.Name, ep.Prop);
                }
            }
        }

        foreach (ExtensionMethod em in extMethods)
        {
            if (typesByCsName.TryGetValue(em.Target, out var targets))
            {
                foreach (LibraryType target in targets)
                {
                    if (target.Namespace.Length == 0 || target.Namespace == em.File.Namespace || em.File.Usings.Contains(target.Namespace))
                    {
                        if (!target.Methods.TryGetValue(em.Method.Name, out var list)) target.Methods[em.Method.Name] = list = [];
                        list.Add(em.Method);
                    }
                }
            }
        }

        // Filter ImplStripped to those that actually have an interface I{X}.
        ImplStripped.RemoveWhere(x => !InterfaceJavaNames.Contains(x));

        // Build wildcard map (X<?> -> IX or non-generic X), scoped by (Namespace, OwnerPrefix) then Namespace.
        static string OwnerPrefix(string ownerPath)
        {
            int dot = ownerPath.LastIndexOf('.');
            return dot >= 0 ? ownerPath[..dot] : "";
        }

        Dictionary<(string Ns, string Owner), (HashSet<string> Classes, HashSet<string> Ifaces)> nonGenByOwner = new();
        Dictionary<string, (HashSet<string> Classes, HashSet<string> Ifaces)> nonGenByNs = new(StringComparer.Ordinal);
        foreach (LibraryType t in mergedByFull.Values)
        {
            if (t.IsGeneric) continue;
            var ok = (t.Namespace, OwnerPrefix(t.OwnerPath));
            if (!nonGenByOwner.TryGetValue(ok, out var oBucket)) nonGenByOwner[ok] = oBucket = (new(StringComparer.Ordinal), new(StringComparer.Ordinal));
            if (!nonGenByNs.TryGetValue(t.Namespace, out var nBucket)) nonGenByNs[t.Namespace] = nBucket = (new(StringComparer.Ordinal), new(StringComparer.Ordinal));
            if (t.Kind == "interface")
            {
                oBucket.Ifaces.Add(t.Name);
                nBucket.Ifaces.Add(t.Name);
            }
            else
            {
                oBucket.Classes.Add(t.Name);
                nBucket.Classes.Add(t.Name);
            }
        }

        foreach (LibraryType t in mergedByFull.Values)
        {
            if (!t.IsGeneric) continue;
            string op = OwnerPrefix(t.OwnerPath);
            string? companion = null;
            if (nonGenByOwner.TryGetValue((t.Namespace, op), out var ob))
            {
                if (ob.Ifaces.Contains("I" + t.Name)) companion = "I" + t.Name;
                else if (ob.Classes.Contains(t.Name)) companion = t.Name;
            }

            if (companion is null && nonGenByNs.TryGetValue(t.Namespace, out var nb))
            {
                if (nb.Ifaces.Contains("I" + t.Name)) companion = "I" + t.Name;
                else if (nb.Classes.Contains(t.Name)) companion = t.Name;
            }

            if (companion is null) continue;
            if (!wildcardCompanions.TryGetValue(t.Name, out var list)) wildcardCompanions[t.Name] = list = [];
            if (!list.Any(e => e.Namespace == t.Namespace && e.OwnerPrefix == op && e.Companion == companion))
                list.Add((t.Namespace, op, companion));
            if (!WildcardTypes.TryGetValue(t.Name, out string? existing) || (companion.StartsWith('I') && !existing.StartsWith('I')))
                WildcardTypes[t.Name] = companion;
        }

        foreach (LibraryType t in mergedByFull.Values)
        {
            foreach (PropInfo p in t.Properties.Values)
            {
                globalPropCount[p.Name] = globalPropCount.GetValueOrDefault(p.Name) + 1;
                if (p.HasSetter) globalPropSetterCount[p.Name] = globalPropSetterCount.GetValueOrDefault(p.Name) + 1;
            }

            foreach (var (mn, list) in t.Methods)
            {
                if (list.Count > 0) globalMethodCount[mn] = globalMethodCount.GetValueOrDefault(mn) + 1;
            }

            foreach (MemberFieldInfo f in t.Fields.Values)
            {
                if (f.IsPublic)
                {
                    globalPublicFields.Add(f.Name);
                    globalPublicFieldKeys.Add(NormalizeConst(f.Name));
                }
                else globalNonPublicFields.Add(f.Name);
            }

            foreach (var (ck, cv) in t.ConstantsByKey)
            {
                if (globalConstByKey.TryGetValue(ck, out string? existing) && existing != cv) ambiguousConsts.Add(ck);
                else globalConstByKey[ck] = cv;
            }
        }
    }

    private static void Add<T>(Dictionary<string, List<T>> dict, string key, T value)
    {
        if (!dict.TryGetValue(key, out List<T>? list)) dict[key] = list = [];
        list.Add(value);
    }

    public static string? MovedNestedType(string outer, string inner) =>
        MovedNested.GetValueOrDefault((outer, inner));

    public static bool IsMovedOuterInner(string outer, string inner) =>
        MovedNested.ContainsKey((outer, inner));

    public static string NormalizeConst(string name) =>
        name.Replace("_", "", StringComparison.Ordinal).ToUpperInvariant();

    public static string PascalConstant(string java)
    {
        if (java.Length == 0) return java;
        string[] parts = java.Split('_', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return java;
        List<string> outParts = [];
        foreach (string part in parts)
        {
            string lower = part.ToLowerInvariant();
            outParts.Add(char.IsLetter(lower[0]) ? char.ToUpperInvariant(lower[0]) + lower[1..] : lower);
        }

        string result = outParts[0];
        for (int i = 1; i < outParts.Count; i++)
        {
            bool betweenDigits = char.IsAsciiDigit(result[^1]) && char.IsAsciiDigit(outParts[i][0]);
            result += (betweenDigits ? "_" : "") + outParts[i];
        }

        return result;
    }

    public static string Capitalize(string name) =>
        name.Length > 0 && char.IsLower(name[0]) ? char.ToUpperInvariant(name[0]) + name[1..] : name;

    public FileHints InspectFile(string oursText)
    {
        ParsedFile pf = ParseText(oursText, "");
        FileHints hints = new() { Namespace = pf.Namespace };
        foreach (LibraryType t in pf.Types)
        {
            hints.Types.TryAdd(t.Name, t);
            hints.Types.TryAdd(t.OwnerPath, t);
            foreach (string p in t.Properties.Keys) hints.PropNames.Add(p);
            foreach (string m in t.Methods.Keys) hints.MethodNames.Add(m);
            foreach (string f in t.Fields.Keys) hints.FieldNames.Add(f);
        }

        foreach (string line in oursText.Replace("\r\n", "\n").Split('\n'))
        {
            string trimmed = line.TrimStart();
            if (trimmed.StartsWith("using ", StringComparison.Ordinal) && !trimmed.StartsWith("using (", StringComparison.Ordinal))
            {
                Match um = UsingRx.Match(trimmed);
                if (um.Success) hints.Usings.Add(um.Groups[1].Value);
                continue;
            }

            if (trimmed.StartsWith("//", StringComparison.Ordinal)) continue;
            string code = StripLineStringsAndComments(trimmed);
            foreach (Match pm in DotMemberRx.Matches(code))
            {
                string member = pm.Groups[1].Value;
                if (pm.Groups[2].Value == "(") hints.UsedMethods.Add(member);
                else hints.UsedProperties.Add(member);
            }

            foreach (Match tm in UpperIdentRx.Matches(code))
            {
                string id = tm.Value;
                if (id.Length >= 2) hints.UsedTypes.Add(id);
            }

            foreach (Match em in QualifiedEnumRx.Matches(code))
            {
                if (!hints.EnumValuesUsed.TryGetValue(em.Groups[2].Value, out var owners))
                    hints.EnumValuesUsed[em.Groups[2].Value] = owners = new(StringComparer.Ordinal);
                owners.Add(em.Groups[1].Value);
            }
        }

        return hints;
    }

    public string? ResolveWildcard(string javaName, FileHints? hints = null)
    {
        if (!wildcardCompanions.TryGetValue(javaName, out var list) || list.Count == 0) return null;
        if (list.Count == 1) return list[0].Companion;
        if (hints is not null)
        {
            foreach (var (_, _, comp) in list)
            {
                if (hints.Types.ContainsKey(comp) || hints.UsedTypes.Contains(comp)) return comp;
            }

            foreach (var (ns, _, comp) in list)
            {
                if (ns == hints.Namespace) return comp;
            }

            foreach (var (ns, _, comp) in list)
            {
                if (hints.Usings.Contains(ns)) return comp;
            }
        }

        return WildcardTypes.GetValueOrDefault(javaName, list[0].Companion);
    }

    public bool IsInterface(string javaOrCsName, FileHints? hints = null, IReadOnlySet<string>? fileClasses = null, IReadOnlySet<string>? fileInterfaces = null)
    {
        if (fileInterfaces is not null && fileInterfaces.Contains(javaOrCsName)) return true;
        if (fileClasses is not null && fileClasses.Contains(javaOrCsName)) return false;
        if (Interfaces.Contains(javaOrCsName)) return true;
        if (!InterfaceJavaNames.Contains(javaOrCsName)) return false;
        if (ImplStripped.Contains(javaOrCsName)) return true;
        if (!nonInterfaceByName.ContainsKey(javaOrCsName)) return true;
        if (hints is not null)
        {
            bool usesI = hints.UsedTypes.Contains("I" + javaOrCsName) || hints.Types.ContainsKey("I" + javaOrCsName);
            bool usesC = hints.Types.ContainsKey(javaOrCsName);
            if (usesI && !usesC) return true;
            if (usesC && !usesI) return false;
            if (interfaceByJavaName.TryGetValue(javaOrCsName, out var iSpaces) && nonInterfaceByName.TryGetValue(javaOrCsName, out var cSpaces))
            {
                bool iIn = iSpaces.Contains(hints.Namespace) || iSpaces.Overlaps(hints.Usings);
                bool cIn = cSpaces.Contains(hints.Namespace) || cSpaces.Overlaps(hints.Usings);
                if (iIn && !cIn) return true;
                if (cIn && !iIn) return false;
            }
        }

        return false;
    }

    public bool IsEnum(string typeName) =>
        typeName.Length > 0 && enumsByName.ContainsKey(SimpleType(typeName));

    public string MapTypeName(
        string javaName,
        bool hasTypeArgs = false,
        string? enclosingType = null,
        FileHints? hints = null,
        IReadOnlyDictionary<string, string>? importedMoved = null,
        IReadOnlySet<string>? fileClasses = null,
        IReadOnlySet<string>? fileInterfaces = null)
    {
        if (enclosingType is not null && MovedNested.TryGetValue((enclosingType, javaName), out string? movedNested))
            return movedNested;
        if (importedMoved is not null && importedMoved.TryGetValue(javaName, out string? movedImp))
            return movedImp;
        if (javaName.EndsWith("Impl", StringComparison.Ordinal) && javaName.Length > 4)
        {
            string stem = javaName[..^4];
            if (ImplStripped.Contains(stem)) return stem;
        }

        if (javaName.Length > 1 && javaName[0] == 'I' && char.IsUpper(javaName[1]) && Interfaces.Contains(javaName))
            return javaName;
        if (hasTypeArgs)
        {
            if (typesByCsName.TryGetValue(javaName, out var genList) && genList.Any(t => t.IsGeneric && t.Kind != "interface"))
                return javaName;
            if (InterfaceJavaNames.Contains(javaName) && IsInterface(javaName, hints, fileClasses, fileInterfaces))
                return "I" + javaName;
        }
        else if (IsInterface(javaName, hints, fileClasses, fileInterfaces))
        {
            return javaName.StartsWith('I') && Interfaces.Contains(javaName) ? javaName : "I" + javaName;
        }

        return javaName;
    }

    public string? GetMemberType(string? receiverType, string csMemberName, FileHints? hints = null)
    {
        if (string.IsNullOrEmpty(receiverType))
        {
            if (hints is not null)
            {
                foreach (LibraryType t in hints.Types.Values)
                {
                    if (t.Properties.TryGetValue(csMemberName, out PropInfo p)) return p.Type;
                    if (t.Fields.TryGetValue(csMemberName, out MemberFieldInfo f)) return f.Type;
                    if (t.Methods.TryGetValue(csMemberName, out var ms) && ms.Count > 0) return ms[0].ReturnType;
                }
            }

            return null;
        }

        foreach (LibraryType t in WalkTypes(receiverType, hints))
        {
            if (t.Properties.TryGetValue(csMemberName, out PropInfo p)) return p.Type;
            if (t.Fields.TryGetValue(csMemberName, out MemberFieldInfo f)) return f.Type;
            if (t.Methods.TryGetValue(csMemberName, out var ms) && ms.Count > 0) return ms[0].ReturnType;
        }

        return null;
    }

    public CallMatch ResolveCall(string? receiverType, string javaMethod, int argCount, FileHints? hints = null)
    {
        string cap = Capitalize(javaMethod);
        if (javaMethod is "close" or "hashCode" or "getClass" or "toArray") return new(CallKind.Unknown, cap);
        bool isGetterShape = argCount == 0 && (IsGetPrefix(javaMethod) || IsIsPrefix(javaMethod));
        string propStem = argCount == 0 ? PropertyStem(javaMethod) : "";
        bool isSetterShape = argCount == 1 && javaMethod.Length > 3 && javaMethod.StartsWith("set", StringComparison.Ordinal) && char.IsUpper(javaMethod[3]);
        string setStem = isSetterShape ? javaMethod[3..] : "";

        if (!string.IsNullOrEmpty(receiverType))
        {
            if (javaMethod == "size" && argCount == 0 && CollectionTypes.Contains(SimpleType(receiverType)))
                return new(CallKind.Property, "Count", "int");

            if (javaMethod == "iterator" && argCount == 0)
            {
                foreach (LibraryType t in WalkTypes(receiverType, hints))
                {
                    if (t.Methods.ContainsKey("GetIterator")) return new(CallKind.Method, "GetIterator", FirstReturn(t, "GetIterator"));
                    if (t.Methods.ContainsKey("GetEnumerator")) return new(CallKind.Method, "GetEnumerator", FirstReturn(t, "GetEnumerator"));
                }
            }

            foreach (LibraryType t in WalkTypes(receiverType, hints))
            {
                if (argCount == 0)
                {
                    if (HasMethod(t, cap, 0, out string? ret)) return new(CallKind.Method, cap, ret);
                    if (HasMethod(t, "Get" + cap, 0, out string? getRet)) return new(CallKind.Method, "Get" + cap, getRet);
                    if (javaMethod == "size" && t.Properties.TryGetValue("Count", out PropInfo cp)) return new(CallKind.Property, "Count", cp.Type);
                    if (javaMethod == "length" && t.Properties.TryGetValue("Length", out PropInfo lp)) return new(CallKind.Property, "Length", lp.Type);
                    if (propStem.Length > 0 && t.Properties.TryGetValue(propStem, out PropInfo sp)) return new(CallKind.Property, sp.Name, sp.Type);
                    if (t.Properties.TryGetValue(cap, out PropInfo cp2)) return new(CallKind.Property, cp2.Name, cp2.Type);
                    if (javaMethod.StartsWith("is", StringComparison.Ordinal) && t.Properties.TryGetValue("Is" + propStem, out PropInfo isp))
                        return new(CallKind.Property, isp.Name, isp.Type);
                    if (javaMethod == "iterator" && t.Methods.ContainsKey("GetIterator"))
                        return new(CallKind.Method, "GetIterator", FirstReturn(t, "GetIterator"));
                }
                else if (isSetterShape)
                {
                    if (HasMethod(t, cap, 1, out string? sRet)) return new(CallKind.Method, cap, sRet);
                    if (t.Properties.TryGetValue(setStem, out PropInfo setProp) && setProp.HasSetter)
                        return new(CallKind.Setter, setProp.Name, setProp.Type);
                    if (t.Properties.TryGetValue("Is" + setStem, out PropInfo isSetProp) && isSetProp.HasSetter)
                        return new(CallKind.Setter, isSetProp.Name, isSetProp.Type);
                    if (javaMethod == "setCheckPendingFlushUpdate" && t.Properties.TryGetValue("IsCheckPendingFlushOnUpdate", out PropInfo flushProp) && flushProp.HasSetter)
                        return new(CallKind.Setter, flushProp.Name, flushProp.Type);
                }
                else
                {
                    if (HasMethod(t, cap, argCount, out string? mRet)) return new(CallKind.Method, cap, mRet);
                    if (HasMethod(t, "Get" + cap, argCount, out string? gmRet)) return new(CallKind.Method, "Get" + cap, gmRet);
                }
            }
        }

        if (hints is not null)
        {
            if (argCount == 0)
            {
                if (javaMethod == "size" && hints.UsedProperties.Contains("Count") && !hints.UsedMethods.Contains("Size"))
                    return new(CallKind.Property, "Count", "int");
                if (propStem.Length > 0 && hints.UsedProperties.Contains(propStem) && !hints.UsedMethods.Contains(cap))
                    return new(CallKind.Property, propStem, null);
                if (hints.UsedProperties.Contains(cap) && !hints.UsedMethods.Contains(cap))
                    return new(CallKind.Property, cap, null);
                if (hints.UsedMethods.Contains(cap) && !hints.UsedProperties.Contains(propStem) && !hints.UsedProperties.Contains(cap))
                    return new(CallKind.Method, cap, null);
                if (hints.UsedMethods.Contains("Get" + cap) && !hints.UsedMethods.Contains(cap))
                    return new(CallKind.Method, "Get" + cap, null);
                if (hints.PropNames.Contains(propStem) && !hints.MethodNames.Contains(cap))
                    return new(CallKind.Property, propStem, null);
                if (hints.PropNames.Contains(cap) && !hints.MethodNames.Contains(cap))
                    return new(CallKind.Property, cap, null);
                if (hints.MethodNames.Contains(cap) && !hints.PropNames.Contains(propStem) && !hints.PropNames.Contains(cap))
                    return new(CallKind.Method, cap, null);
                if (javaMethod == "iterator" && hints.UsedMethods.Contains("GetIterator") && !hints.UsedMethods.Contains("GetEnumerator"))
                    return new(CallKind.Method, "GetIterator", null);
            }
            else if (isSetterShape)
            {
                if (hints.UsedMethods.Contains(cap) && !hints.PropNames.Contains(setStem))
                    return new(CallKind.Method, cap, null);
                if (hints.PropNames.Contains(setStem) && !hints.MethodNames.Contains(cap))
                {
                    foreach (LibraryType t in hints.Types.Values)
                    {
                        if (t.Properties.TryGetValue(setStem, out PropInfo hp) && hp.HasSetter) return new(CallKind.Setter, setStem, hp.Type);
                    }
                }
            }
            else if (hints.UsedMethods.Contains("Get" + cap) && !hints.UsedMethods.Contains(cap))
            {
                return new(CallKind.Method, "Get" + cap, null);
            }
        }

        if (argCount == 0)
        {
            if (javaMethod == "size")
            {
                if (globalMethodCount.GetValueOrDefault("Size") == 0) return new(CallKind.Property, "Count", "int");
                return new(CallKind.Unknown, "Size");
            }

            if (javaMethod == "length" && globalPropCount.GetValueOrDefault("Length") > 0 && globalMethodCount.GetValueOrDefault("Length") == 0)
                return new(CallKind.Property, "Length", "int");

            int capMethods = globalMethodCount.GetValueOrDefault(cap);
            int getCapMethods = globalMethodCount.GetValueOrDefault("Get" + cap);
            int stemProps = propStem.Length > 0 ? globalPropCount.GetValueOrDefault(propStem) : 0;
            int capProps = globalPropCount.GetValueOrDefault(cap);

            if (stemProps > 0 && capMethods == 0) return new(CallKind.Property, propStem);
            if (capProps > 0 && capMethods == 0) return new(CallKind.Property, cap);
            if (getCapMethods > 0 && capMethods == 0 && capProps == 0) return new(CallKind.Method, "Get" + cap);
            if (capMethods > 0 && stemProps == 0 && capProps == 0) return new(CallKind.Method, cap);
            if (isGetterShape && capMethods == 0 && stemProps == 0) return new(CallKind.Unknown, propStem);
        }
        else if (isSetterShape)
        {
            if (javaMethod == "setCheckPendingFlushUpdate" && globalPropSetterCount.GetValueOrDefault("IsCheckPendingFlushOnUpdate") > 0)
                return new(CallKind.Setter, "IsCheckPendingFlushOnUpdate");
            int m = globalMethodCount.GetValueOrDefault(cap);
            int ps = globalPropSetterCount.GetValueOrDefault(setStem);
            if (ps > 0 && m == 0) return new(CallKind.Setter, setStem);
            if (m > 0 && ps == 0) return new(CallKind.Method, cap);
        }
        else
        {
            if (globalMethodCount.GetValueOrDefault("Get" + cap) > 0 && globalMethodCount.GetValueOrDefault(cap) == 0)
                return new(CallKind.Method, "Get" + cap);
        }

        return new(CallKind.Unknown, cap);
    }

    public CallMatch ResolveDeclaration(string? ownerType, string javaMethod, int argCount, bool isVoid, FileHints? hints = null, IReadOnlyList<string>? extraBases = null)
    {
        string cap = Capitalize(javaMethod);
        string propStem = argCount == 0 && !isVoid ? PropertyStem(javaMethod) : "";
        if (ownerType is not null)
        {
            if (javaMethod == "iterator" && argCount == 0)
            {
                foreach (LibraryType t in WalkTypes(ownerType, hints, extraBases))
                {
                    if (t.Methods.ContainsKey("GetIterator")) return new(CallKind.Method, "GetIterator");
                    if (t.Methods.ContainsKey("GetEnumerator")) return new(CallKind.Method, "GetEnumerator");
                }
            }

            foreach (LibraryType t in WalkTypes(ownerType, hints, extraBases))
            {
                if (HasMethod(t, cap, argCount, out _)) return new(CallKind.Method, cap);
                if (HasMethod(t, "Get" + cap, argCount, out _)) return new(CallKind.Method, "Get" + cap);
                if (argCount == 0 && !isVoid)
                {
                    if (javaMethod == "size" && t.Properties.ContainsKey("Count")) return new(CallKind.Property, "Count");
                    if (javaMethod == "length" && t.Properties.ContainsKey("Length")) return new(CallKind.Property, "Length");
                    if (propStem.Length > 0 && t.Properties.TryGetValue(propStem, out PropInfo sp)) return new(CallKind.Property, sp.Name, sp.Type);
                    if (t.Properties.TryGetValue(cap, out PropInfo cp)) return new(CallKind.Property, cp.Name, cp.Type);
                }
            }
        }

        if (argCount != 0 || isVoid) return new(CallKind.Method, cap);
        if (javaMethod == "size") return new(CallKind.Property, "Count");
        if (IsGetPrefix(javaMethod) || IsIsPrefix(javaMethod))
        {
            if (globalMethodCount.GetValueOrDefault(cap) > 0 && globalPropCount.GetValueOrDefault(propStem) == 0)
                return new(CallKind.Method, cap);
            return new(CallKind.Property, propStem);
        }

        return new(CallKind.Method, cap);
    }

    public string ResolveField(string? receiverType, string javaField, bool isQualified, bool hasLocal, FileHints? hints = null)
    {
        if (hasLocal && !isQualified) return javaField;
        if (RenamedFields.TryGetValue(javaField, out string? renamedField)) return renamedField;
        string key = NormalizeConst(javaField);
        bool allCaps = IsAllUpper(javaField);
        string cap = Capitalize(javaField);

        if (!string.IsNullOrEmpty(receiverType))
        {
            foreach (LibraryType t in WalkTypes(receiverType, hints))
            {
                if (t.Kind == "enum" && t.EnumValuesByKey.TryGetValue(key, out string? ev)) return ev;
                if (t.ConstantsByKey.TryGetValue(key, out string? cv)) return cv;
                if (t.Fields.TryGetValue(cap, out MemberFieldInfo pf) && pf.IsPublic) return pf.Name;
                if (t.Fields.TryGetValue(javaField, out MemberFieldInfo f)) return f.Name;
                if (t.Properties.TryGetValue(cap, out PropInfo pp)) return pp.Name;
            }
        }

        if (allCaps)
        {
            if (hints is not null && !isQualified)
            {
                if (hints.EnumValuesUsed.TryGetValue(PascalConstant(javaField), out var owners) && owners.Count == 1)
                    return $"{owners.First()}.{PascalConstant(javaField)}";
                foreach (LibraryType t in hints.Types.Values)
                {
                    if (t.ConstantsByKey.TryGetValue(key, out string? cv)) return cv;
                }
            }

            if (globalConstByKey.TryGetValue(key, out string? gConst) && !ambiguousConsts.Contains(key))
            {
                if (!isQualified && enumOwnersByKey.TryGetValue(key, out var eOwners) && eOwners.Count == 1 && !globalPublicFieldKeys.Contains(key))
                    return $"{eOwners[0].EnumName}.{eOwners[0].ValueName}";
                return gConst;
            }

            return PascalConstant(javaField);
        }

        if (!isQualified && hints is not null)
        {
            foreach (LibraryType t in hints.Types.Values)
            {
                if (t.Fields.TryGetValue(cap, out MemberFieldInfo pf) && pf.IsPublic) return pf.Name;
                if (t.Fields.TryGetValue(javaField, out MemberFieldInfo f)) return f.Name;
            }
        }

        if (isQualified && globalPublicFields.Contains(cap) && !globalNonPublicFields.Contains(javaField))
            return cap;

        return javaField;
    }

    public string? ResolveEnumCase(string javaConst, string? switchType, IReadOnlyCollection<string> siblingConsts, FileHints? hints = null)
    {
        if (javaConst.Contains('.')) return null;
        string key = NormalizeConst(javaConst);

        if (!string.IsNullOrEmpty(switchType) && enumsByName.TryGetValue(SimpleType(switchType), out LibraryType? swEnum)
            && swEnum.EnumValuesByKey.TryGetValue(key, out string? swVal))
        {
            return $"{swEnum.Name}.{swVal}";
        }

        string pascal = PascalConstant(javaConst);
        if (hints is not null && hints.EnumValuesUsed.TryGetValue(pascal, out var usedOwners) && usedOwners.Count == 1)
            return $"{usedOwners.First()}.{pascal}";

        if (enumOwnersByKey.TryGetValue(key, out var owners))
        {
            if (owners.Count == 1) return $"{owners[0].EnumName}.{owners[0].ValueName}";
            if (siblingConsts.Count > 1)
            {
                HashSet<string> sibKeys = [.. siblingConsts.Select(NormalizeConst)];
                var fit = owners.Where(o => enumsByName.TryGetValue(o.EnumName, out LibraryType? et)
                    && sibKeys.All(sk => et.EnumValuesByKey.ContainsKey(sk))).ToList();
                if (fit.Count == 1) return $"{fit[0].EnumName}.{fit[0].ValueName}";
            }
        }

        return null;
    }

    public string? ResolveMemberInComment(string? csType, string javaMember, int argCount, FileHints? hints = null)
    {
        if (IsAllUpper(javaMember)) return ResolveField(csType, javaMember, isQualified: true, hasLocal: false, hints);
        if (argCount == 0 && javaMember.Length > 3 && javaMember.StartsWith("set", StringComparison.Ordinal) && char.IsUpper(javaMember[3]))
        {
            CallMatch setter = ResolveCall(csType, javaMember, 1, hints);
            if (setter.Kind == CallKind.Setter) return setter.Name;
        }

        if (csType is not null && argCount == 0)
        {
            string cap = Capitalize(javaMember);
            string propStem = PropertyStem(javaMember);
            foreach (LibraryType t in WalkTypes(csType, hints))
            {
                if (HasMethod(t, cap, 0, out _)) return cap;
                if (HasMethod(t, "Get" + cap, 0, out _)) return "Get" + cap;
                if (propStem.Length > 0 && t.Properties.ContainsKey(propStem)) return propStem;
                if (t.Properties.ContainsKey(cap)) return cap;
                if (t.Methods.ContainsKey(cap)) return cap;
                if (t.Methods.ContainsKey("Get" + cap)) return "Get" + cap;
            }
        }

        CallMatch m = ResolveCall(csType, javaMember, argCount, hints);
        if (m.Kind is CallKind.Property or CallKind.Method) return m.Name;
        if (csType is not null)
        {
            string f = ResolveField(csType, javaMember, isQualified: true, hasLocal: false, hints);
            if (f != javaMember) return f;
        }

        return null;
    }

    private IEnumerable<LibraryType> WalkTypes(string typeName, FileHints? hints, IReadOnlyList<string>? extraBases = null)
    {
        string simple = SimpleType(typeName);
        HashSet<string> seen = new(StringComparer.Ordinal);
        Queue<string> queue = new();
        queue.Enqueue(simple);
        if (extraBases is not null)
        {
            foreach (string eb in extraBases) queue.Enqueue(SimpleType(eb));
        }
        while (queue.Count > 0)
        {
            string cur = queue.Dequeue();
            if (!seen.Add(cur)) continue;
            List<LibraryType> found = [];
            if (hints is not null && hints.Types.TryGetValue(cur, out LibraryType? ht)) found.Add(ht);
            if (typesByCsName.TryGetValue(cur, out var csList)) found.AddRange(csList);
            if (found.Count == 0 && typesByJavaName.TryGetValue(cur, out var jList)) found.AddRange(jList);
            foreach (LibraryType t in found)
            {
                yield return t;
                foreach (string b in t.Bases)
                {
                    if (!seen.Contains(b)) queue.Enqueue(b);
                }
            }
        }
    }

    private static bool HasMethod(LibraryType t, string name, int argCount, out string? returnType)
    {
        returnType = null;
        if (!t.Methods.TryGetValue(name, out var list)) return false;
        foreach (MethodInfo m in list)
        {
            if (argCount >= m.MinArgs && argCount <= m.MaxArgs)
            {
                returnType = m.ReturnType;
                return true;
            }
        }

        return false;
    }

    private static string? FirstReturn(LibraryType t, string name) =>
        t.Methods.TryGetValue(name, out var list) && list.Count > 0 ? list[0].ReturnType : null;

    private static string SimpleType(string raw)
    {
        string s = raw.Trim().TrimEnd('?');
        int lt = s.IndexOf('<');
        if (lt >= 0) s = s[..lt];
        int dot = s.LastIndexOf('.');
        if (dot >= 0) s = s[(dot + 1)..];
        return s;
    }

    private static bool IsGetPrefix(string m) =>
        m.Length > 3 && m.StartsWith("get", StringComparison.Ordinal) && char.IsUpper(m[3]);

    private static bool IsIsPrefix(string m) =>
        m.Length > 2 && m.StartsWith("is", StringComparison.Ordinal) && char.IsUpper(m[2]);

    public static string PropertyStem(string javaMethod) =>
        IsGetPrefix(javaMethod) ? javaMethod[3..]
        : IsIsPrefix(javaMethod) ? Capitalize(javaMethod)
        : Capitalize(javaMethod);

    private static bool IsAllUpper(string s) =>
        s.Length >= 2 && s.Any(char.IsAsciiLetterUpper) && !s.Any(char.IsAsciiLetterLower);

    private static ParsedFile ParseFile(string fullPath, string relPath) =>
        ParseText(File.ReadAllText(fullPath), relPath);

    private static ParsedFile ParseText(string text, string relPath)
    {
        ParsedFile pf = new(relPath);
        string[] lines = text.Replace("\r\n", "\n").Split('\n');
        int depth = 0;
        List<(int Depth, LibraryType? Type, bool IsExt, string? ExtTarget)> stack = [];
        LibraryType? pendingType = null;
        string? pendingExtTarget = null;
        PropInfo? pendingProp = null;
        LibraryType? pendingPropOwner = null;
        int pendingPropDepth = -1;
        bool pendingPropNeedsOpen = false;
        bool inBlockComment = false;
        string stem = relPath.Length > 0 ? Path.GetFileNameWithoutExtension(relPath) : "";
        bool isImplFile = stem.EndsWith("Impl", StringComparison.Ordinal) && stem.Length > 4;
        string implStem = isImplFile ? stem[..^4] : "";

        foreach (string rawLine in lines)
        {
            string line = StripCommentsAndStrings(rawLine, ref inBlockComment);
            string trimmed = line.Trim();
            if (trimmed.Length == 0) continue;

            if (pf.Namespace.Length == 0 && trimmed.StartsWith("namespace ", StringComparison.Ordinal))
            {
                Match nm = NamespaceRx.Match(trimmed);
                if (nm.Success) pf.Namespace = nm.Groups[1].Value;
            }

            if (pendingProp is { } pp && pendingPropOwner is not null)
            {
                if (pendingPropNeedsOpen)
                {
                    if (!trimmed.StartsWith('{'))
                    {
                        pendingProp = null;
                        pendingPropOwner = null;
                        pendingPropDepth = -1;
                        pendingPropNeedsOpen = false;
                    }
                    else
                    {
                        pendingPropNeedsOpen = false;
                        if (SetAccessorRx.IsMatch(trimmed))
                        {
                            pendingProp = pp with { HasSetter = true };
                            pendingPropOwner.Properties[pp.Name] = pendingProp.Value;
                        }
                    }
                }
                else if (depth == pendingPropDepth && SetAccessorRx.IsMatch(trimmed))
                {
                    pendingProp = pp with { HasSetter = true };
                    pendingPropOwner.Properties[pp.Name] = pendingProp.Value;
                }
            }

            LibraryType? currentType = stack.Count > 0 ? stack[^1].Type : null;
            bool inExt = stack.Count > 0 && stack[^1].IsExt;
            int ownerDepth = stack.Count > 0 ? stack[^1].Depth : 0;

            if (trimmed.StartsWith("using ", StringComparison.Ordinal) && !trimmed.StartsWith("using (", StringComparison.Ordinal))
            {
                Match um = UsingRx.Match(trimmed);
                if (um.Success) pf.Usings.Add(um.Groups[1].Value);
            }
            else if (!trimmed.StartsWith('[') && !trimmed.StartsWith('#'))
            {
                if (currentType is { Kind: "enum" } enumType && depth == ownerDepth)
                {
                    Match em = EnumValueRx.Match(trimmed);
                    if (em.Success && em.Groups[1].Value is not ("public" or "internal" or "protected" or "private"))
                    {
                        string ev = em.Groups[1].Value;
                        enumType.EnumValues.Add(ev);
                        enumType.EnumValuesByKey[NormalizeConst(ev)] = ev;
                        enumType.ConstantsByKey[NormalizeConst(ev)] = ev;
                    }
                }
                else if (trimmed.StartsWith("extension(", StringComparison.Ordinal))
                {
                    Match exm = ExtensionBlockRx.Match(trimmed);
                    if (exm.Success && !exm.Groups[1].Value.StartsWith("System.", StringComparison.Ordinal))
                        pendingExtTarget = SimpleType(exm.Groups[1].Value);
                }
                else if (depth == ownerDepth)
                {
                    if (TryParseType(trimmed, pf.Namespace, stack, out LibraryType? declared, out List<PropInfo> recProps, out bool hasOpenBrace))
                    {
                        pf.Types.Add(declared!);
                        if (isImplFile && declared!.Name == implStem && declared.Kind == "class") pf.ImplStripped.Add(implStem);
                        foreach (PropInfo rp in recProps)
                        {
                            declared!.Properties.TryAdd(rp.Name, rp);
                            declared.Fields.TryAdd(rp.Name, new(rp.Name, rp.Type, false, true, false));
                        }

                        if (!hasOpenBrace && !trimmed.TrimEnd().EndsWith(';')) pendingType = declared;
                        else if (hasOpenBrace && !trimmed.TrimEnd().EndsWith('}')) stack.Add((depth + 1, declared, false, null));
                    }
                    else if (DelegateDeclRx.Match(trimmed) is { Success: true } dm)
                    {
                        pf.Delegates.Add(dm.Groups[2].Value);
                    }
                    else if (currentType is not null || inExt)
                    {
                        string? extTarget = inExt ? stack[^1].ExtTarget : null;
                        ParseMember(trimmed, currentType, extTarget, pf, ref pendingProp, ref pendingPropOwner, depth, ref pendingPropDepth, ref pendingPropNeedsOpen);
                    }
                }
            }

            for (int i = 0; i < trimmed.Length; i++)
            {
                char ch = trimmed[i];
                if (ch == '{')
                {
                    depth++;
                    if (pendingType is not null)
                    {
                        stack.Add((depth, pendingType, false, null));
                        pendingType = null;
                    }
                    else if (pendingExtTarget is not null)
                    {
                        stack.Add((depth, null, true, pendingExtTarget));
                        pendingExtTarget = null;
                    }
                }
                else if (ch == '}')
                {
                    if (pendingProp is not null && !pendingPropNeedsOpen && depth == pendingPropDepth)
                    {
                        pendingProp = null;
                        pendingPropOwner = null;
                        pendingPropDepth = -1;
                    }

                    if (stack.Count > 0 && stack[^1].Depth == depth) stack.RemoveAt(stack.Count - 1);
                    if (depth > 0) depth--;
                }
            }
        }

        return pf;
    }

    private static bool TryParseType(
        string trimmed,
        string ns,
        List<(int Depth, LibraryType? Type, bool IsExt, string? ExtTarget)> stack,
        out LibraryType? type,
        out List<PropInfo> recordProps,
        out bool hasOpenBrace)
    {
        type = null;
        recordProps = [];
        hasOpenBrace = false;
        Match m = TypeDeclRx.Match(trimmed);
        if (!m.Success) return false;
        string mods = m.Groups[1].Value;
        string kind = m.Groups[2].Value;
        string name = m.Groups[3].Value;
        bool isGeneric = m.Groups[4].Success;
        string ownerPrefix = string.Join('.', stack.Where(s => s.Type is not null).Select(s => s.Type!.Name));
        string ownerPath = ownerPrefix.Length > 0 ? $"{ownerPrefix}.{name}" : name;
        type = new LibraryType
        {
            Name = name,
            OwnerPath = ownerPath,
            Namespace = ns,
            Kind = kind,
            IsGeneric = isGeneric,
            IsPublic = mods.Contains("public", StringComparison.Ordinal) || mods.Contains("protected", StringComparison.Ordinal),
        };

        int afterHeader = m.Index + m.Length;
        string rest = trimmed[afterHeader..];
        if (kind == "record" && rest.TrimStart().StartsWith('('))
        {
            int open = rest.IndexOf('(');
            int close = FindCloseParen(rest, open);
            if (close > open)
            {
                string paramList = rest[(open + 1)..close];
                foreach (string part in SplitTopCommas(paramList))
                {
                    if (ParseParam(part) is { } param)
                        recordProps.Add(new(param.Name, param.Type, false, false, true));
                }

                rest = rest[(close + 1)..];
            }
        }

        int colon = rest.IndexOf(':');
        if (colon >= 0)
        {
            int end = rest.IndexOfAny(['{', ';'], colon);
            string baseList = end >= 0 ? rest[(colon + 1)..end] : rest[(colon + 1)..];
            int whereIdx = baseList.IndexOf(" where ", StringComparison.Ordinal);
            if (whereIdx >= 0) baseList = baseList[..whereIdx];
            foreach (string b in SplitTopCommas(baseList))
            {
                string bt = SimpleType(b);
                if (bt.Length > 0 && char.IsLetter(bt[0])) type.Bases.Add(bt);
            }
        }

        hasOpenBrace = trimmed.Contains('{');
        return true;
    }

    private static void ParseMember(
        string trimmed,
        LibraryType? owner,
        string? extTarget,
        ParsedFile pf,
        ref PropInfo? pendingProp,
        ref LibraryType? pendingPropOwner,
        int depth,
        ref int pendingPropDepth,
        ref bool pendingPropNeedsOpen)
    {
        if (trimmed.StartsWith("event ", StringComparison.Ordinal)) return;

        Match mm = MethodDeclRx.Match(trimmed);
        if (mm.Success)
        {
            string mods = mm.Groups[1].Value;
            string retRaw = mm.Groups[2].Value.Trim();
            string retType = retRaw.TrimEnd('?');
            string name = mm.Groups[3].Value;
            if (!StatementKeywords.Contains(name) && !StatementKeywords.Contains(retRaw) && (owner is null || name != owner.Name))
            {
                int open = trimmed.IndexOf('(', mm.Index + mm.Length - 1);
                int close = open >= 0 ? FindCloseParen(trimmed, open) : -1;
                if (close >= 0)
                {
                    string pRaw = trimmed[(open + 1)..close].Trim();
                    bool isStatic = mods.Contains("static", StringComparison.Ordinal);
                    bool isPublic = mods.Contains("public", StringComparison.Ordinal) || mods.Contains("protected", StringComparison.Ordinal);
                    string? thisTarget = null;
                    int minArgs = 0, maxArgs = 0;
                    if (pRaw.Length > 0)
                    {
                        List<string> parts = SplitTopCommas(pRaw);
                        if (isStatic && parts[0].StartsWith("this ", StringComparison.Ordinal))
                        {
                            string rawThis = parts[0][5..].Trim();
                            if (!rawThis.StartsWith("System.", StringComparison.Ordinal))
                                thisTarget = ParseParam(rawThis)?.Type;
                            parts.RemoveAt(0);
                        }

                        foreach (string p in parts)
                        {
                            if (p.StartsWith("params ", StringComparison.Ordinal))
                            {
                                maxArgs = int.MaxValue;
                                continue;
                            }

                            if (maxArgs != int.MaxValue) maxArgs++;
                            if (!p.Contains('=')) minArgs++;
                        }
                    }

                    MethodInfo mi = new(name, minArgs, maxArgs, retType, isStatic, isPublic);
                    if (owner is not null)
                    {
                        if (!owner.Methods.TryGetValue(name, out var list)) owner.Methods[name] = list = [];
                        list.Add(mi);
                    }

                    if (thisTarget is not null) pf.ExtensionMethods.Add(new(SimpleType(thisTarget), mi, pf));
                    return;
                }
            }
        }

        Match pm = PropDeclRx.Match(trimmed);
        if (pm.Success)
        {
            string mods = pm.Groups[1].Value;
            string pType = pm.Groups[2].Value.Trim().TrimEnd('?');
            string name = pm.Groups[3].Value;
            string tail = trimmed[(pm.Index + pm.Length - pm.Groups[4].Length)..].TrimStart();
            if (!StatementKeywords.Contains(name) && !StatementKeywords.Contains(pm.Groups[2].Value.Trim()) && !Modifiers.Contains(name) && name != "this" && name != "set" && name != "get")
            {
                bool isStatic = mods.Contains("static", StringComparison.Ordinal);
                bool isPublic = mods.Contains("public", StringComparison.Ordinal) || mods.Contains("protected", StringComparison.Ordinal);
                bool hasSetter = tail.StartsWith('{') && SetAccessorRx.IsMatch(tail);
                PropInfo pi = new(name, pType, hasSetter, isStatic, isPublic);
                if (extTarget is not null)
                {
                    pf.ExtensionProps.Add(new(extTarget, pi, pf));
                }
                else if (owner is not null)
                {
                    owner.Properties.TryAdd(name, pi);
                    if (tail.Length == 0 || (tail == "{" && !trimmed.Contains('}')))
                    {
                        pendingProp = pi;
                        pendingPropOwner = owner;
                        pendingPropDepth = depth + 1;
                        pendingPropNeedsOpen = tail.Length == 0;
                    }
                }

                return;
            }
        }

        if (owner is null) return;
        Match fm = FieldDeclRx.Match(trimmed);
        if (fm.Success)
        {
            string mods = fm.Groups[1].Value;
            string fType = fm.Groups[2].Value.Trim().TrimEnd('?');
            string name = fm.Groups[3].Value;
            if (StatementKeywords.Contains(name) || Modifiers.Contains(name)) return;
            bool isStatic = mods.Contains("static", StringComparison.Ordinal) || mods.Contains("const", StringComparison.Ordinal);
            bool isConst = mods.Contains("const", StringComparison.Ordinal) || (isStatic && mods.Contains("readonly", StringComparison.Ordinal));
            bool isPublic = mods.Contains("public", StringComparison.Ordinal) || mods.Contains("protected", StringComparison.Ordinal);
            owner.Fields.TryAdd(name, new(name, fType, isStatic, isPublic, isConst));
            if (isConst) owner.ConstantsByKey.TryAdd(NormalizeConst(name), name);
        }
    }

    private static (string Type, string Name)? ParseParam(string raw)
    {
        string s = raw.Trim();
        int eq = s.IndexOf('=');
        if (eq >= 0) s = s[..eq].Trim();
        if (s.StartsWith("params ", StringComparison.Ordinal)) s = s[7..].Trim();
        if (s.StartsWith("ref ", StringComparison.Ordinal) || s.StartsWith("out ", StringComparison.Ordinal) || s.StartsWith("in ", StringComparison.Ordinal))
            s = s[(s.IndexOf(' ') + 1)..].Trim();
        int sp = -1, angle = 0;
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '<') angle++;
            else if (s[i] == '>' && angle > 0) angle--;
            else if (s[i] == ' ' && angle == 0) sp = i;
        }

        if (sp <= 0) return null;
        return (s[..sp].Trim().TrimEnd('?'), s[(sp + 1)..].TrimStart('@'));
    }

    private static int FindCloseParen(string s, int open)
    {
        for (int i = open, depth = 0; i < s.Length; i++)
        {
            if (s[i] == '(') depth++;
            else if (s[i] == ')' && --depth == 0) return i;
        }

        return -1;
    }

    private static List<string> SplitTopCommas(string s)
    {
        List<string> parts = [];
        int start = 0, angle = 0, paren = 0;
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '<') angle++;
            else if (s[i] == '>' && angle > 0) angle--;
            else if (s[i] == '(') paren++;
            else if (s[i] == ')' && paren > 0) paren--;
            else if (s[i] == ',' && angle == 0 && paren == 0)
            {
                string part = s[start..i].Trim();
                if (part.Length > 0) parts.Add(part);
                start = i + 1;
            }
        }

        string last = s[start..].Trim();
        if (last.Length > 0) parts.Add(last);
        return parts;
    }

    private static string StripCommentsAndStrings(string line, ref bool inBlock)
    {
        if (!inBlock && !line.Contains('/') && !line.Contains('"') && !line.Contains('\'')) return line;
        Span<char> buf = line.Length <= 512 ? stackalloc char[line.Length] : new char[line.Length];
        int o = 0;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (inBlock)
            {
                if (c == '*' && i + 1 < line.Length && line[i + 1] == '/') { inBlock = false; i++; }
                continue;
            }

            if (c == '/' && i + 1 < line.Length && line[i + 1] == '/') break;
            if (c == '/' && i + 1 < line.Length && line[i + 1] == '*') { inBlock = true; i++; continue; }
            if (c == '"')
            {
                bool verb = i > 0 && line[i - 1] == '@';
                buf[o++] = '"';
                buf[o++] = '"';
                i++;
                while (i < line.Length)
                {
                    if (!verb && line[i] == '\\') { i += 2; continue; }
                    if (line[i] == '"') { if (verb && i + 1 < line.Length && line[i + 1] == '"') { i += 2; continue; } break; }
                    i++;
                }

                continue;
            }

            if (c == '\'')
            {
                i++;
                while (i < line.Length)
                {
                    if (line[i] == '\\') { i += 2; continue; }
                    if (line[i] == '\'') break;
                    i++;
                }

                buf[o++] = ' ';
                continue;
            }

            buf[o++] = c;
        }

        return new string(buf[..o]);
    }

    private static string StripLineStringsAndComments(string line)
    {
        bool dummy = false;
        return StripCommentsAndStrings(line, ref dummy);
    }

    [GeneratedRegex("""<Compile Remove="([^"]+)""")] private static partial Regex CompileRemoveRx { get; }
    [GeneratedRegex(@"^namespace\s+([\w.]+)")] private static partial Regex NamespaceRx { get; }
    [GeneratedRegex(@"^using\s+(?:static\s+)?([\w.]+)\s*;")] private static partial Regex UsingRx { get; }
    [GeneratedRegex(@"^extension\s*\(\s*([\w.<>?]+)\s+")] private static partial Regex ExtensionBlockRx { get; }
    [GeneratedRegex(@"^((?:(?:public|internal|protected|private|static|abstract|sealed|partial|readonly|ref|new)\s+)*)(class|interface|enum|struct|record)\s+@?(\w+)(<[^>]+>)?")] private static partial Regex TypeDeclRx { get; }
    [GeneratedRegex(@"^@?([A-Za-z_]\w*)\s*(?:=|,|$)")] private static partial Regex EnumValueRx { get; }
    [GeneratedRegex(@"^((?:(?:public|internal|protected|private|static|abstract|sealed|virtual|override|new|async|unsafe|extern|partial)\s+)*)([\w.<>, \[\]?]+?)\s+@?(\w+)(?:<[^>]+>)?\s*\(")] private static partial Regex MethodDeclRx { get; }
    [GeneratedRegex(@"^((?:(?:public|internal|protected|private|static|abstract|sealed|virtual|override|new|required|readonly|unsafe)\s+)*)([\w.<>, \[\]?]+?)\s+@?(\w+)\s*(=>|\{|$)")] private static partial Regex PropDeclRx { get; }
    [GeneratedRegex(@"^((?:(?:public|internal|protected|private|static|readonly|const|volatile|new|required)\s+)*)([\w.<>, \[\]?]+?)\s+@?(\w+)\s*(?:=|;|,)")] private static partial Regex FieldDeclRx { get; }
    [GeneratedRegex(@"^((?:(?:public|internal|protected|private|new)\s+)*)delegate\s+[\w.<>, \[\]?]+\s+@?(\w+)")] private static partial Regex DelegateDeclRx { get; }
    [GeneratedRegex(@"(?:^|[\s;{])(?:(?:public|internal|protected|private)\s+)*set(?:\s*(?:;|=>|\{)|$)")] private static partial Regex SetAccessorRx { get; }
    [GeneratedRegex(@"\.([A-Z]\w*)(\(?)")] private static partial Regex DotMemberRx { get; }
    [GeneratedRegex(@"\b[A-Z]\w+\b")] private static partial Regex UpperIdentRx { get; }
    [GeneratedRegex(@"\b([A-Z]\w*)\.([A-Z]\w*)\b")] private static partial Regex QualifiedEnumRx { get; }
}
