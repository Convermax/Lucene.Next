#!/usr/bin/env dotnet
#:include shared/Tool.cs
#:include shared/Modules.cs
#:include shared/Java.cs

// Lists Java test methods in ported modules for which the built C# test project discovers no test
// (asked via `-list methods`, not by scanning C# source).
//
// usage: dotnet tools/port/find-lost-tests.cs <built C# checkout> <lucene checkout> [commit]

using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

if (args.Length is < 2 or > 3) throw Usage();
string root = Path.GetFullPath(args[0]);
string lucene = Path.GetFullPath(args[1]);
string? commit = args.Length == 3 ? args[2] : null;

// Files and methods left out on purpose, with reasons.
Dictionary<string, string> excludedClasses = new(StringComparer.Ordinal)
{
    // Lucene.Tests: JVM/reflection/locking tools that do not port to .NET
    ["Lucene.Util.TestVirtualMethod"] = "checks Java reflection VirtualMethod",
    ["Lucene.Store.TestStressLockFactories"] = "starts separate JVM processes",
    ["Lucene.Index.TestIndexWriterOnJRECrash"] = "kills a child JVM process",
    ["Lucene.Util.TestJavaLoggingInfoStream"] = "tests java.util.logging",
    ["Lucene.Codecs.TestCodecLoadingDeadlock"] = "starts a child JVM for classloading deadlock",
    ["Lucene.Index.TestClassloadingDeadlock"] = "starts a child JVM for classloading deadlock",
    // Lucene.Tests.Analysis: requires external Hunspell repos or unported DateRecognizerFilter
    ["Lucene.Analysis.Hunspell.TestHunspellRepositoryTestCases"] = "needs external Hunspell dictionary repositories",
    ["Lucene.Analysis.Miscellaneous.TestDateRecognizerFilter"] = "DateRecognizerFilter is not ported",
    ["Lucene.Analysis.Miscellaneous.TestDateRecognizerFilterFactory"] = "DateRecognizerFilter is not ported",
    // Lucene.Tests.Misc: platform-specific directories not ported
    ["Lucene.Misc.Store.TestDirectIODirectory"] = "DirectIODirectory is not ported",
    ["Lucene.Misc.Store.TestRAFDirectory"] = "RAFDirectory is not ported",
    // Lucene.Tests.QueryParser: depends on unported sandbox module
    ["Lucene.QueryParsers.Xml.TestCorePlusExtensionsParser"] = "needs Java sandbox module",
    // Lucene.Tests.TestFramework: JUnit/Jupiter/Gradle runner meta-tests
    ["Lucene.Tests.Util.TestBeforeAfterOverrides"] = "JUnit runner meta-test",
    ["Lucene.Tests.Util.TestCodecReported"] = "JUnit runner meta-test",
    ["Lucene.Tests.Util.TestExceptionInBeforeClassHooks"] = "JUnit runner meta-test",
    ["Lucene.Tests.Util.TestFailIfDirectoryNotClosed"] = "JUnit runner meta-test",
    ["Lucene.Tests.Util.TestFailIfUnreferencedFiles"] = "JUnit runner meta-test",
    ["Lucene.Tests.Util.TestJUnitRuleOrder"] = "JUnit runner meta-test",
    ["Lucene.Tests.Util.TestLuceneTestCaseJupiter"] = "JUnit Jupiter meta-test",
    ["Lucene.Tests.Util.TestMaxFailuresRule"] = "JUnit runner meta-test",
    ["Lucene.Tests.Util.TestReproduceMessage"] = "JUnit runner meta-test",
    ["Lucene.Tests.Util.TestReproduceMessageWithRepeated"] = "JUnit runner meta-test",
    ["Lucene.Tests.Util.TestRunWithRestrictedPermissions"] = "Java security manager test",
    ["Lucene.Tests.Util.TestSeedFromUncaught"] = "JUnit runner meta-test",
    ["Lucene.Tests.Util.TestSetupTeardownChaining"] = "JUnit runner meta-test",
    ["Lucene.Tests.Util.TestSysoutsLimits"] = "JUnit runner meta-test",
    ["Lucene.Tests.Util.TestTestObjectInputFilterFactory"] = "Java ObjectInputFilter test",
    ["Lucene.Tests.Util.TestWorstCaseTestBehavior"] = "JUnit runner meta-test",
    ["Lucene.Tests.Util.WithNestedTests"] = "JUnit runner helper",
    // Unported packages/classes across ported modules
    ["Lucene.Collation.TestCollationDocValuesField"] = "Java collation is not ported",
    ["Lucene.Collation.TestCollationKeyAnalyzer"] = "Java collation is not ported",
    ["Lucene.Internal.Vectorization.TestNativeVectorUtilSupport"] = "Panama native vectorization is not ported",
    ["Lucene.Util.TestClassLoaderUtils"] = "tests Java ClassLoader hierarchy",
    ["Lucene.Misc.Store.TestDirectIODirectoryCopyFrom"] = "DirectIODirectory is not ported",
    ["Lucene.Tests.Util.LuceneTestCaseJupiter"] = "JUnit Jupiter base class",
    ["Lucene.Tests.Util.TestLuceneTestCaseParentSanity"] = "checks JUnit package imports",
};

Dictionary<string, string> excludedMethods = new(StringComparer.OrdinalIgnoreCase)
{
    ["Lucene.Analysis.CharFilters.TestMappingCharFilter.testReaderReset"] = ".NET TextReader has no Reset()",
    ["Lucene.Codecs.Lucene90.TestLucene90StoredFieldsFormatHighCompression.testInvalidOptions"] = "C# enum Mode cannot be null",
};

// Renames where C# forbids a method sharing its enclosing class name (beyond the standard Do<Method> prefix).
Dictionary<string, string> renamedMethods = new(StringComparer.OrdinalIgnoreCase)
{
    ["Lucene.Search.TestSkipBlockRangeIterator.testSkipBlockRangeIterator"] = "TestSkipBlockRangeIteratorImpl",
    ["Lucene.Facet.Taxonomy.Directories.TestAlwaysRefreshDirectoryTaxonomyReader.testAlwaysRefreshDirectoryTaxonomyReader"] = "TestAlwaysRefresh",
    ["Lucene.Search.Highlight.Custom.TestHighlightCustomQuery.testHighlightCustomQuery"] = "TestCustomQueryHighlight",
    ["Lucene.Search.UHighlight.Visibility.TestUnifiedHighlighterExtensibility.testUnifiedHighlighterExtensibility"] = "TestExtensibility",
    ["Lucene.Search.Join.TestParentChildrenBlockJoinQuery.testParentChildrenBlockJoinQuery"] = "TestParentChildrenBlockJoin",
};

// 1. Discover every test actually runnable by each built test project.
Dictionary<string, HashSet<string>> discovered = new(StringComparer.OrdinalIgnoreCase);
int projectsListed = 0;

foreach ((string module, string mainProject) in Modules.Projects)
{
    string testProject = "Lucene.Tests" + mainProject["Lucene".Length..];
    string csproj = Path.Combine(root, testProject, $"{testProject}.csproj");
    if (!File.Exists(csproj)) throw Stop($"missing test project: {csproj}");
    string tfm = File.ReadAllText(csproj).Find(@"<TargetFramework>(.+?)</TargetFramework>")?[1]
        ?? throw Stop($"no <TargetFramework> in {csproj}");
    string exe = Path.Combine(root, testProject, "bin", "Release", tfm,
        OperatingSystem.IsWindows() ? $"{testProject}.exe" : testProject);
    if (!File.Exists(exe)) throw Stop($"not built (Release): {exe}");
    string output = Read(exe, "-list", "methods");
    projectsListed++;
    foreach (string line in Lines(output))
    {
        string trimmed = line.Trim();
        if (trimmed.Length == 0 || !Regex.IsMatch(trimmed, @"^[A-Za-z_][\w.+`]+\.[A-Za-z_]\w*$")) continue;
        int dot = trimmed.LastIndexOf('.');
        string cls = trimmed[..dot];
        string method = trimmed[(dot + 1)..];
        if (!discovered.TryGetValue(cls, out HashSet<string>? methods))
            discovered[cls] = methods = new(StringComparer.OrdinalIgnoreCase);
        methods.Add(method);
    }
}

// 2. Load Java test files (plus test-framework/src/java for abstract base test classes).
List<(string Module, bool IsSrcTest, string Path)> javaEntries = [];
foreach (string module in Modules.Projects.Keys)
    javaEntries.Add((module, true, $"lucene/{module}/src/test"));
javaEntries.Add(("test-framework", false, "lucene/test-framework/src/java"));

List<(string Module, bool IsSrcTest, string JavaPath, string Source)> javaFiles = LoadJavaFiles(lucene, commit, javaEntries);

// 3. Parse classes and their own declared test methods.
List<JavaClass> allClasses = [];
foreach (var (module, isSrcTest, javaPath, source) in javaFiles)
{
    List<Token> tokens;
    try { tokens = Java.Scan(source); }
    catch (FormatException ex) { throw Stop($"{javaPath}: {ex.Message}"); }
    allClasses.AddRange(ParseClasses(module, isSrcTest, javaPath, tokens));
}

Dictionary<string, List<JavaClass>> bySimple = new(StringComparer.Ordinal);
Dictionary<string, JavaClass> byFull = new(StringComparer.Ordinal);
foreach (JavaClass c in allClasses)
{
    byFull.TryAdd(c.FullName, c);
    if (!bySimple.TryGetValue(c.SimpleName, out List<JavaClass>? list))
        bySimple[c.SimpleName] = list = [];
    list.Add(c);
}

// Build reverse inheritance edges so abstract classes can check all concrete subclasses.
Dictionary<JavaClass, List<JavaClass>> subclasses = [];
foreach (JavaClass c in allClasses)
{
    if (c.ExtendsSimple == null) continue;
    JavaClass? parent = ResolveParent(c, byFull, bySimple);
    if (parent == null) continue;
    if (!subclasses.TryGetValue(parent, out List<JavaClass>? kids))
        subclasses[parent] = kids = [];
    kids.Add(c);
}

List<string> lost = [];
int checkedCount = 0;
int excludedCount = 0;
int noSubclassSkipped = 0;

foreach (JavaClass c in allClasses.OrderBy(x => x.Module, StringComparer.Ordinal).ThenBy(x => x.FullName, StringComparer.Ordinal))
{
    if (c.Methods.Count == 0) continue;
    if (IsExcludedClass(c, excludedClasses))
    {
        excludedCount += c.Methods.Count;
        continue;
    }

    if (c.IsAbstract)
    {
        List<JavaClass> concretes = ConcreteSubclasses(c, subclasses)
            .Where(sub => sub.IsSrcTest && !IsExcludedClass(sub, excludedClasses))
            .ToList();
        if (concretes.Count == 0)
        {
            noSubclassSkipped += c.Methods.Count;
            continue;
        }

        foreach (string method in c.Methods.Order(StringComparer.Ordinal))
        {
            string key = $"{c.FullName}.{method}";
            if (excludedMethods.ContainsKey(key))
            {
                excludedCount++;
                continue;
            }

            checkedCount++;
            bool found = concretes.Any(sub => HasDiscoveredMethod(sub, method, discovered, renamedMethods));
            if (!found)
                lost.Add($"{c.Module}\t{c.FullName}.{method} (abstract; {concretes.Count} concrete subclass(es))");
        }
    }
    else if (c.IsSrcTest)
    {
        foreach (string method in c.Methods.Order(StringComparer.Ordinal))
        {
            string key = $"{c.FullName}.{method}";
            if (excludedMethods.ContainsKey(key))
            {
                excludedCount++;
                continue;
            }

            checkedCount++;
            if (!HasDiscoveredMethod(c, method, discovered, renamedMethods))
                lost.Add($"{c.Module}\t{c.FullName}.{method}");
        }
    }
}

foreach (string line in lost)
    Console.WriteLine(line);

Console.WriteLine($"{lost.Count} lost tests ({checkedCount} checked across {projectsListed} projects, {excludedCount} left out on purpose, {noSubclassSkipped} abstract base methods with no concrete subclass)");
return lost.Count == 0 ? 0 : 1;

static bool IsExcludedClass(JavaClass c, Dictionary<string, string> excludedClasses)
{
    string outer = c.FullName.Contains('+') ? c.FullName[..c.FullName.IndexOf('+')] : c.FullName;
    if (excludedClasses.ContainsKey(c.FullName) || excludedClasses.ContainsKey(outer)) return true;
    // Also check Lucene.Tests.* alternate namespace prefix used by test-framework classes.
    if (outer.StartsWith("Lucene.", StringComparison.Ordinal) && !outer.StartsWith("Lucene.Tests.", StringComparison.Ordinal))
        return excludedClasses.ContainsKey("Lucene.Tests." + outer["Lucene.".Length..]);
    return false;
}

static bool HasDiscoveredMethod(JavaClass c, string method, Dictionary<string, HashSet<string>> discovered, Dictionary<string, string> renamedMethods)
{
    string key = $"{c.FullName}.{method}";
    string? renamed = renamedMethods.GetValueOrDefault(key);
    bool Matches(HashSet<string> methods) =>
        methods.Contains(method) || methods.Contains("Do" + method) || (renamed != null && methods.Contains(renamed));

    foreach (string candidate in CandidateNames(c))
    {
        if (discovered.TryGetValue(candidate, out HashSet<string>? methods))
            return Matches(methods);
    }

    // Parameterized Java classes (@ParametersFactory) are expanded into suffixed C# subclasses.
    if (c.HasParametersFactory)
    {
        foreach (string candidate in CandidateNames(c))
        {
            foreach ((string discClass, HashSet<string> methods) in discovered)
            {
                if (discClass.StartsWith(candidate, StringComparison.OrdinalIgnoreCase) && Matches(methods))
                    return true;
            }
        }
    }

    return false;
}

static IEnumerable<string> CandidateNames(JavaClass c)
{
    yield return c.FullName;
    if (c.FullName.Contains('+'))
        yield return c.FullName.Replace('+', '.');
    if (c.FullName.StartsWith("Lucene.", StringComparison.Ordinal) && !c.FullName.StartsWith("Lucene.Tests.", StringComparison.Ordinal))
    {
        string alt = "Lucene.Tests." + c.FullName["Lucene.".Length..];
        yield return alt;
        if (alt.Contains('+'))
            yield return alt.Replace('+', '.');
    }
}

static JavaClass? ResolveParent(JavaClass c, Dictionary<string, JavaClass> byFull, Dictionary<string, List<JavaClass>> bySimple)
{
    string ext = c.ExtendsSimple!;
    if (ext.Contains('.'))
    {
        string[] parts = ext.Split('.');
        string mapped = "Lucene." + string.Join('.', parts[..^1].Select(p => p.Length > 0 ? Modules.Package(p) : p));
        if (parts.Length >= 4 && parts[0] == "org" && parts[1] == "apache" && parts[2] == "lucene")
            mapped = "Lucene." + string.Join('.', parts[3..^1].Select(Modules.Package));
        if (byFull.TryGetValue($"{mapped}.{parts[^1]}", out JavaClass? fullMatch)) return fullMatch;
        ext = parts[^1];
    }

    string samePkg = $"{c.Namespace}.{ext}";
    if (byFull.TryGetValue(samePkg, out JavaClass? localMatch)) return localMatch;
    if (bySimple.TryGetValue(ext, out List<JavaClass>? matches))
    {
        if (matches.Count == 1) return matches[0];
        // Prefer same module, then test-framework.
        JavaClass? sameMod = matches.FirstOrDefault(m => m.Module == c.Module);
        if (sameMod != null) return sameMod;
        return matches.FirstOrDefault(m => m.Module == "test-framework");
    }

    return null;
}

static List<JavaClass> ConcreteSubclasses(JavaClass root, Dictionary<JavaClass, List<JavaClass>> subclasses)
{
    List<JavaClass> result = [];
    HashSet<JavaClass> seen = [root];
    Queue<JavaClass> queue = new();
    queue.Enqueue(root);
    while (queue.Count > 0)
    {
        JavaClass cur = queue.Dequeue();
        if (!subclasses.TryGetValue(cur, out List<JavaClass>? kids)) continue;
        foreach (JavaClass kid in kids)
        {
            if (!seen.Add(kid)) continue;
            if (!kid.IsAbstract) result.Add(kid);
            queue.Enqueue(kid);
        }
    }

    return result;
}

static List<(string Module, bool IsSrcTest, string JavaPath, string Source)> LoadJavaFiles(
    string lucene, string? commit, List<(string Module, bool IsSrcTest, string Path)> entries)
{
    List<(string Module, bool IsSrcTest, string JavaPath)> paths = [];
    if (commit != null)
    {
        foreach (var (module, isSrcTest, dir) in entries)
        {
            string listed = Git("-C", lucene, "ls-tree", "-r", "--name-only", commit, dir);
            foreach (string p in Lines(listed))
            {
                if (!p.EndsWith(".java", StringComparison.Ordinal)) continue;
                string name = Path.GetFileName(p);
                if (name is "module-info.java" or "package-info.java") continue;
                paths.Add((module, isSrcTest, p));
            }
        }

        // Batch-read all blobs in one git cat-file process for speed.
        ProcessStartInfo psi = new("git", ["-C", lucene, "cat-file", "--batch"])
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using Process proc = Process.Start(psi) ?? throw Stop("failed to start git cat-file");
        Task writeTask = Task.Run(() =>
        {
            using StreamWriter writer = new(proc.StandardInput.BaseStream, new UTF8Encoding(false));
            foreach (var (_, _, p) in paths)
            {
                writer.Write(commit);
                writer.Write(':');
                writer.Write(p);
                writer.Write('\n');
            }
        });
        List<(string Module, bool IsSrcTest, string JavaPath, string Source)> loaded = new(paths.Count);
        Stream stdout = proc.StandardOutput.BaseStream;
        foreach (var (module, isSrcTest, p) in paths)
        {
            string? header = ReadAsciiLine(stdout);
            if (header == null || header.EndsWith(" missing", StringComparison.Ordinal))
                throw Stop($"missing blob {commit}:{p}");
            string[] parts = header.Split(' ');
            int size = int.Parse(parts[2]);
            byte[] buf = new byte[size];
            stdout.ReadExactly(buf);
            int lf = stdout.ReadByte();
            if (lf != '\n' && lf != -1) throw Stop($"unexpected trailer after {commit}:{p}");
            loaded.Add((module, isSrcTest, p, Encoding.UTF8.GetString(buf).Replace("\r\n", "\n")));
        }

        writeTask.GetAwaiter().GetResult();
        proc.WaitForExit();
        if (proc.ExitCode != 0) throw Stop(proc.StandardError.ReadToEnd());
        return loaded;
    }

    List<(string Module, bool IsSrcTest, string JavaPath, string Source)> fromDisk = [];
    foreach (var (module, isSrcTest, dir) in entries)
    {
        string abs = Path.Combine(lucene, dir);
        if (!Directory.Exists(abs)) continue;
        foreach (string file in Directory.GetFiles(abs, "*.java", SearchOption.AllDirectories))
        {
            string name = Path.GetFileName(file);
            if (name is "module-info.java" or "package-info.java") continue;
            string rel = Path.GetRelativePath(lucene, file).Replace('\\', '/');
            fromDisk.Add((module, isSrcTest, rel, File.ReadAllText(file).Replace("\r\n", "\n")));
        }
    }

    return fromDisk;
}

static string? ReadAsciiLine(Stream stream)
{
    List<byte> bytes = [];
    while (true)
    {
        int b = stream.ReadByte();
        if (b == -1) return bytes.Count == 0 ? null : Encoding.ASCII.GetString(bytes.ToArray());
        if (b == '\n') return Encoding.ASCII.GetString(bytes.ToArray());
        bytes.Add((byte)b);
    }
}

static List<JavaClass> ParseClasses(string module, bool isSrcTest, string javaPath, List<Token> rawTokens)
{
    List<Token> tokens = [.. rawTokens.Where(t => t.Kind is not (Kind.DocComment or Kind.BlockComment or Kind.LineComment))];
    string ns = "";
    int idx = 0;
    if (tokens.Count > 0 && tokens[0].Kind == Kind.Name && tokens[0].Text == "package")
    {
        int semi = FindOp(tokens, 1, ";");
        if (semi > 1)
        {
            string pkg = string.Concat(tokens.Skip(1).Take(semi - 1).Select(t => t.Text));
            if (pkg.StartsWith("org.apache.lucene.", StringComparison.Ordinal))
            {
                string[] segs = pkg["org.apache.lucene.".Length..].Split('.');
                ns = "Lucene." + string.Join('.', segs.Select(Modules.Package));
            }
            else if (pkg == "org.apache.lucene")
            {
                ns = "Lucene";
            }

            idx = semi + 1;
        }
    }

    List<JavaClass> classes = [];
    Stack<Frame> frames = new();
    int depth = 0;

    for (int i = idx; i < tokens.Count; i++)
    {
        Token t = tokens[i];
        if (t.Kind == Kind.Operator && t.Text == "{")
        {
            // Anonymous class or ordinary block.
            depth++;
            continue;
        }

        if (t.Kind == Kind.Operator && t.Text == "}")
        {
            depth--;
            while (frames.Count > 0 && depth < frames.Peek().BodyDepth)
                frames.Pop();
            continue;
        }

        // Skip annotations cleanly here when looking at top-level or class-body declarations.
        if (t.Kind == Kind.Name && t.Text is "class" or "interface" or "enum" or "record"
            && (i == 0 || tokens[i - 1].Text != "."))
        {
            bool isClass = t.Text == "class";
            if (i + 1 >= tokens.Count || tokens[i + 1].Kind != Kind.Name) continue;
            string name = tokens[i + 1].Text;
            // Collect modifiers before class keyword (back up to previous ; { } or start, skipping annotations).
            bool isAbstract = HasModifierBefore(tokens, i, "abstract");
            string? extendsName = null;
            int j = i + 2;
            if (j < tokens.Count && tokens[j].Text == "<") j = SkipAngles(tokens, j);
            while (j < tokens.Count && tokens[j].Text is not ("{" or ";"))
            {
                if (tokens[j].Kind == Kind.Name && tokens[j].Text == "extends" && j + 1 < tokens.Count)
                {
                    int k = j + 1;
                    StringBuilder sb = new();
                    while (k < tokens.Count && (tokens[k].Kind == Kind.Name || tokens[k].Text == "."))
                    {
                        sb.Append(tokens[k].Text);
                        k++;
                    }

                    extendsName = sb.ToString();
                    j = k;
                    if (j < tokens.Count && tokens[j].Text == "<") j = SkipAngles(tokens, j);
                    continue;
                }

                j++;
            }

            if (j < tokens.Count && tokens[j].Text == "{")
            {
                Frame? parent = frames.Count > 0 ? frames.Peek() : null;
                bool ignore = !isClass || (parent != null && parent.Ignore);
                string fullName = parent == null ? $"{ns}.{name}" : $"{parent.Java.FullName}+{name}";
                JavaClass jc = new(module, isSrcTest, ns, name, fullName, isAbstract, extendsName, javaPath);
                if (!ignore) classes.Add(jc);
                depth++;
                frames.Push(new Frame(jc, depth, ignore));
                i = j;
                continue;
            }
        }

        // Track @ParametersFactory annotations on methods inside the current class body.
        if (frames.Count > 0 && !frames.Peek().Ignore && depth == frames.Peek().BodyDepth
            && t.Kind == Kind.Name && t.Text == "ParametersFactory" && i > 0 && tokens[i - 1].Text == "@")
        {
            frames.Peek().Java.HasParametersFactory = true;
        }

        // Look for method declarations directly inside the current non-ignored class body.
        if (frames.Count > 0 && !frames.Peek().Ignore && depth == frames.Peek().BodyDepth
            && t.Kind == Kind.Operator && t.Text == "(" && i >= 2
            && tokens[i - 1].Kind == Kind.Name && tokens[i - 2].Kind == Kind.Name && tokens[i - 2].Text == "void")
        {
            int close = tokens.Close(i);
            bool zeroArgs = close == i + 1;
            int after = close + 1;
            // Skip optional `throws ...`.
            if (after < tokens.Count && tokens[after].Kind == Kind.Name && tokens[after].Text == "throws")
            {
                after++;
                while (after < tokens.Count && tokens[after].Text is not ("{" or ";")) after++;
            }

            if (zeroArgs && after < tokens.Count && tokens[after].Text == "{")
            {
                var (isPublic, isStatic, isAbstract, hasTestAnnotation) = ReadMethodMeta(tokens, i - 2);
                string methodName = tokens[i - 1].Text;
                if (!isStatic && !isAbstract && (hasTestAnnotation || (isPublic && methodName.StartsWith("test", StringComparison.Ordinal))))
                    frames.Peek().Java.Methods.Add(methodName);
            }
        }
    }

    return classes;
}

static (bool IsPublic, bool IsStatic, bool IsAbstract, bool HasTestAnnotation) ReadMethodMeta(List<Token> tokens, int voidIdx)
{
    bool isPublic = false, isStatic = false, isAbstract = false, hasTest = false;
    int parenDepth = 0;
    for (int k = voidIdx - 1; k >= 0; k--)
    {
        Token tk = tokens[k];
        if (parenDepth == 0 && tk.Kind == Kind.Operator && tk.Text is ";" or "{" or "}") break;
        if (tk.Kind == Kind.Operator && tk.Text == ")") { parenDepth++; continue; }
        if (tk.Kind == Kind.Operator && tk.Text == "(") { parenDepth = Math.Max(0, parenDepth - 1); continue; }
        if (parenDepth > 0) continue;
        if (tk.Kind == Kind.Name)
        {
            if (tk.Text == "public") isPublic = true;
            else if (tk.Text == "static") isStatic = true;
            else if (tk.Text == "abstract") isAbstract = true;
            else if (tk.Text == "Test" && k > 0 && tokens[k - 1].Text == "@") hasTest = true;
            else if (tk.Text == "Test" && k >= 2 && tokens[k - 1].Text == "." && k >= 3 && tokens[k - 2].Text == "junit") hasTest = true;
        }
    }

    return (isPublic, isStatic, isAbstract, hasTest);
}

static bool HasModifierBefore(List<Token> tokens, int classKwIdx, string modifier)
{
    int parenDepth = 0;
    for (int k = classKwIdx - 1; k >= 0; k--)
    {
        Token tk = tokens[k];
        if (parenDepth == 0 && tk.Kind == Kind.Operator && tk.Text is ";" or "{" or "}") break;
        if (tk.Kind == Kind.Operator && tk.Text == ")") { parenDepth++; continue; }
        if (tk.Kind == Kind.Operator && tk.Text == "(") { parenDepth = Math.Max(0, parenDepth - 1); continue; }
        if (parenDepth == 0 && tk.Kind == Kind.Name && tk.Text == modifier) return true;
    }

    return false;
}

static int FindOp(List<Token> tokens, int from, string op)
{
    for (int i = from; i < tokens.Count; i++)
        if (tokens[i].Kind == Kind.Operator && tokens[i].Text == op)
            return i;
    return -1;
}

static int SkipAngles(List<Token> tokens, int from)
{
    int depth = 0;
    for (int i = from; i < tokens.Count; i++)
    {
        if (tokens[i].Kind == Kind.Operator && tokens[i].Text == "<") depth++;
        else if (tokens[i].Kind == Kind.Operator && tokens[i].Text is ">" or ">>" or ">>>")
        {
            depth -= tokens[i].Text.Length;
            if (depth <= 0) return i + 1;
        }
    }

    return tokens.Count;
}

sealed class JavaClass(string module, bool isSrcTest, string ns, string simpleName, string fullName, bool isAbstract, string? extendsSimple, string javaPath)
{
    public readonly string Module = module;
    public readonly bool IsSrcTest = isSrcTest;
    public readonly string Namespace = ns;
    public readonly string SimpleName = simpleName;
    public readonly string FullName = fullName;
    public readonly bool IsAbstract = isAbstract;
    public readonly string? ExtendsSimple = extendsSimple;
    public readonly string JavaPath = javaPath;
    public readonly List<string> Methods = [];
    public bool HasParametersFactory;
}

sealed record Frame(JavaClass Java, int BodyDepth, bool Ignore);
