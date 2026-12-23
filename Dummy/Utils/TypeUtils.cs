using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public static class TypeUtils
{
    private static readonly ConcurrentDictionary<Assembly, string[]> ManifestNamesCache = new();
    private static readonly object ExtractLock = new();
    private static readonly HashSet<string> ExtractedFolders = new(StringComparer.Ordinal);
    private static readonly string ResourceRootDir = Path.Combine(Path.GetTempPath(), "lucene-resources");
    public static string GetName(this Type type)
    {
        return type.FullName;
    }
    public static string GetName(this FieldInfo field)
    {
        return field.Name;
    }
    public static bool IsSynthetic(this MethodInfo field)
    {
        return Attribute.IsDefined(field, typeof(CompilerGeneratedAttribute));
    }
    public static bool IsAnnotationPresent(this FieldInfo field, Type type)
    {
        return field.GetCustomAttribute(type) is not null;
    }
    public static string GetCanonicalName(this Type type)
    {
        if (type.IsArray)
            return type.GetElementType()!.GetCanonicalName() + "[]";
        var name = (type.IsGenericType ? type.GetGenericTypeDefinition() : type).FullName!.Replace('+', '.');
        return System.Text.RegularExpressions.Regex.Replace(name, "`\\d+", "");
    }
    public static FieldInfo[] GetDeclaredFields(this Type type)
    {
        return type.GetFields();
    }
    public static bool DesiredAssertionStatus(this Type type)
    {
        return false;
    }
    public static string GetImplementationVersion(this Assembly type)
    {
        return type.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
    }
    public static T NewInstance<T>(this ConstructorInfo ctor, params object[] args)
    {
        return (T)ctor.Invoke(args);
    }
    public static Type AsSubclass(this Type type, Type other)
    {
        return type;
    }
    public static MethodInfo GetMethod(this Type type, string name,params Type[] argtypes)
    {
        return type.GetMethod(name, argtypes);
    }
    public static ConstructorInfo GetConstructor(this Type type,params Type[] argtypes)
    {
        var method =  type.GetConstructor(argtypes);
        if (method is null)
            throw new NoSuchMethodException();
        return method;
    }
    public static Type GetComponentType(this Type type)
    {
        return type.GetElementType();
    }
    public static Stream? GetResourceAsStream(this Type type, string res)
    {
        return FindResourceStream(type, type.Assembly, res, searchLoadedLuceneAssemblies: false);
    }

    internal static Stream? FindResourceStream(Type? anchorType, Assembly assembly, string resource, bool searchLoadedLuceneAssemblies)
    {
        var match = FindManifestResource(anchorType, assembly, resource, searchLoadedLuceneAssemblies);
        return match?.Assembly.GetManifestResourceStream(match.Value.ManifestName);
    }

    private static (Assembly Assembly, string ManifestName, string FolderPrefix, string FileName)? FindManifestResource(
        Type? anchorType,
        Assembly primaryAssembly,
        string resource,
        bool searchLoadedLuceneAssemblies)
    {
        if (string.IsNullOrEmpty(resource))
            return null;

        string normalized = resource.Replace('\\', '/');
        bool isAbsolute = normalized.StartsWith("/", StringComparison.Ordinal);
        if (isAbsolute)
            normalized = normalized.TrimStart('/');

        // Exact manifest name match (existing C# callers pass full manifest names).
        if (anchorType is not null)
        {
            for (Type? t = anchorType; t is not null && t != typeof(object); t = t.BaseType)
            {
                var exact = TryExactMatch(t.Assembly, resource);
                if (exact is not null)
                    return exact;
            }
        }
        else
        {
            var exact = TryExactMatch(primaryAssembly, resource);
            if (exact is not null)
                return exact;
        }

        if (anchorType is not null)
        {
            for (Type? t = anchorType; t is not null && t != typeof(object); t = t.BaseType)
            {
                var hit = TryResolveInAssembly(t.Assembly, t.Namespace, normalized, isAbsolute);
                if (hit is not null)
                    return hit;
            }
        }
        else
        {
            var hit = TryResolveInAssembly(primaryAssembly, null, normalized, isAbsolute);
            if (hit is not null)
                return hit;
        }

        if (searchLoadedLuceneAssemblies)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (asm == primaryAssembly || asm.IsDynamic)
                    continue;
                var asmName = asm.GetName().Name;
                if (asmName is null || !asmName.StartsWith("Lucene", StringComparison.Ordinal))
                    continue;
                var hit = TryExactMatch(asm, resource) ?? TryResolveInAssembly(asm, null, normalized, isAbsolute);
                if (hit is not null)
                    return hit;
            }
        }

        return null;
    }

    private static string[] GetManifestNames(Assembly asm)
    {
        return ManifestNamesCache.GetOrAdd(asm, static a => a.GetManifestResourceNames());
    }

    private static (Assembly Assembly, string ManifestName, string FolderPrefix, string FileName)? TryExactMatch(Assembly asm, string name)
    {
        var names = GetManifestNames(asm);
        foreach (var candidate in names)
        {
            if (string.Equals(candidate, name, StringComparison.Ordinal))
            {
                int lastDot = candidate.LastIndexOf('.');
                string folderPrefix = lastDot > 0 ? candidate[..(lastDot + 1)] : "";
                string fileName = lastDot > 0 ? candidate[(lastDot + 1)..] : candidate;
                return (asm, candidate, folderPrefix, fileName);
            }
        }
        return null;
    }

    private static (Assembly Assembly, string ManifestName, string FolderPrefix, string FileName)? TryResolveInAssembly(
        Assembly asm,
        string? ns,
        string normalizedPath,
        bool isAbsolute)
    {
        var names = GetManifestNames(asm);
        if (names.Length == 0)
            return null;

        string asmName = asm.GetName().Name ?? "";

        if (isAbsolute)
        {
            string[] strippedPrefixes = ["org/apache/lucene/tests/", "org/apache/lucene/analysis/", "org/apache/lucene/"];
            foreach (var sp in strippedPrefixes)
            {
                if (normalizedPath.StartsWith(sp, StringComparison.OrdinalIgnoreCase))
                {
                    var sub = normalizedPath[sp.Length..];
                    var hit = MatchRelativeFromBase(asm, names, asmName, sub);
                    if (hit is not null)
                        return hit;
                }
            }
            var absHit = MatchRelativeFromBase(asm, names, asmName, normalizedPath);
            if (absHit is not null)
                return absHit;
        }
        else if (!string.IsNullOrEmpty(ns))
        {
            foreach (var candidateNs in GetNamespaceCandidates(asmName, ns))
            {
                var hit = MatchRelativeFromBase(asm, names, candidateNs, normalizedPath);
                if (hit is not null)
                    return hit;
            }
        }

        // Fallback: match by suffix within the assembly (preferring matching package leaf, or unique match).
        string[] rawSegs = normalizedPath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        string fileName = rawSegs.Length > 0 ? rawSegs[^1] : normalizedPath;
        string suffix = "." + string.Join('.', rawSegs);
        string? nsLeaf = null;
        if (!string.IsNullOrEmpty(ns))
        {
            int ld = ns.LastIndexOf('.');
            nsLeaf = ld >= 0 ? ns[(ld + 1)..] : ns;
        }

        string? uniqueMatch = null;
        int matchCount = 0;
        foreach (var candidate in names)
        {
            if (candidate.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                if (nsLeaf is not null && candidate.EndsWith("." + nsLeaf + suffix, StringComparison.OrdinalIgnoreCase))
                {
                    string folderPrefix = candidate[..(candidate.Length - fileName.Length)];
                    string actualFileName = candidate[folderPrefix.Length..];
                    return (asm, candidate, folderPrefix, actualFileName);
                }
                uniqueMatch = candidate;
                matchCount++;
            }
        }
        if (matchCount == 1 && uniqueMatch is not null)
        {
            string folderPrefix = uniqueMatch[..(uniqueMatch.Length - fileName.Length)];
            string actualFileName = uniqueMatch[folderPrefix.Length..];
            return (asm, uniqueMatch, folderPrefix, actualFileName);
        }

        return null;
    }

    private static (Assembly Assembly, string ManifestName, string FolderPrefix, string FileName)? MatchRelativeFromBase(
        Assembly asm,
        string[] names,
        string baseNamespace,
        string relativePath)
    {
        var segments = new List<string>(baseNamespace.Split('.', StringSplitOptions.RemoveEmptyEntries));
        foreach (var seg in relativePath.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (seg == ".")
                continue;
            if (seg == "..")
            {
                if (segments.Count > 0)
                    segments.RemoveAt(segments.Count - 1);
                continue;
            }
            segments.Add(seg);
        }

        if (segments.Count == 0)
            return null;

        string target = string.Join('.', segments);
        string fileName = segments[^1];
        string? ciMatch = null;
        foreach (var candidate in names)
        {
            if (string.Equals(candidate, target, StringComparison.Ordinal))
            {
                string folderPrefix = candidate[..(candidate.Length - fileName.Length)];
                return (asm, candidate, folderPrefix, fileName);
            }
            if (ciMatch is null && string.Equals(candidate, target, StringComparison.OrdinalIgnoreCase))
                ciMatch = candidate;
        }

        if (ciMatch is not null)
        {
            string folderPrefix = ciMatch[..(ciMatch.Length - fileName.Length)];
            string actualFileName = ciMatch[folderPrefix.Length..];
            return (asm, ciMatch, folderPrefix, actualFileName);
        }

        return null;
    }
    public static Type GetSuperclass(this Type type)
    {
        return type.BaseType;
    }
    public static Module GetModule(this Type type)
    {
        throw new NotImplementedException();
    }
    public static bool IsAnonymousClass(this Type type)
    {
        return type.Name.StartsWith("Anonymous", StringComparison.Ordinal);
    }
    public static bool IsAnnotationPresent(this Type type, Type another)
    {
        return type.GetCustomAttribute(another) is not null;
    }
    public static bool IsInstance(this Type type, object another)
    {
        return type.IsInstanceOfType(another);
    }
    public static string GetSimpleName(this Type type)
    {
        return type.Name;
    }

    public static T Cast<T>(this Type type, object obj)
    {
        return (T)obj;
    }

    public static ClassLoader GetClassLoader(this Type type)
    {
        return new ClassLoader(type.Assembly);

    }
    public static ConstructorInfo GetConstructor<T>(this Type type, Type arg)
    {
        var method = type.GetConstructor(new Type[] { arg });
        if (method is null)
            throw new NoSuchMethodException();
        return method;
    }
    public static T? GetAnnotation<T>(this Type type, Type arg)
        where T: Attribute
    {
        return type.GetCustomAttribute<T>();
    }
    private static List<string> GetNamespaceCandidates(string asmName, string ns)
    {
        // Try namespace verbatim and with its root replaced by the assembly name
        // (e.g. Lucene.Tests.Util inside Lucene.TestFramework -> Lucene.TestFramework.Util).
        var nsCandidates = new List<string>(2) { ns };
        if (!string.IsNullOrEmpty(asmName) && !ns.StartsWith(asmName + ".", StringComparison.Ordinal) && !string.Equals(ns, asmName, StringComparison.Ordinal))
        {
            string[] knownRoots = ["Lucene.Tests.Analysis", "Lucene.Tests.QueryParser", "Lucene.Tests.Queries", "Lucene.Tests.Codecs", "Lucene.Tests.Misc", "Lucene.Tests", "Lucene.Analysis"];
            foreach (var root in knownRoots)
            {
                if (string.Equals(ns, root, StringComparison.Ordinal))
                {
                    nsCandidates.Add(asmName);
                    break;
                }
                if (ns.StartsWith(root + ".", StringComparison.Ordinal))
                {
                    nsCandidates.Add(asmName + ns[root.Length..]);
                    break;
                }
            }
            int dot = ns.IndexOf('.');
            if (dot > 0)
                nsCandidates.Add(asmName + ns[dot..]);
        }
        return nsCandidates;
    }

    private static (Assembly Assembly, string ManifestName, string FolderPrefix, string FileName)? FindResourceFolder(Type type)
    {
        for (Type? t = type; t is not null && t != typeof(object); t = t.BaseType)
        {
            if (string.IsNullOrEmpty(t.Namespace))
                continue;
            var asm = t.Assembly;
            var names = GetManifestNames(asm);
            if (names.Length == 0)
                continue;
            string asmName = asm.GetName().Name ?? "";
            foreach (var candidateNs in GetNamespaceCandidates(asmName, t.Namespace))
            {
                string prefix = candidateNs + ".";
                string? ciPrefix = null;
                foreach (var candidate in names)
                {
                    if (candidate.StartsWith(prefix, StringComparison.Ordinal))
                        return (asm, "", prefix, "");
                    if (ciPrefix is null && candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        ciPrefix = candidate[..prefix.Length];
                }
                if (ciPrefix is not null)
                    return (asm, "", ciPrefix, "");
            }
        }
        return null;
    }

    public static Uri? GetResource(this Type type, string name)
    {
        var match = string.IsNullOrEmpty(name) || name == "."
            ? FindResourceFolder(type)
            : FindManifestResource(type, type.Assembly, name, searchLoadedLuceneAssemblies: false);
        if (match is null)
            return null;

        var (asm, _, folderPrefix, fileName) = match.Value;
        string folderKey = $"{asm.GetName().Name}|{folderPrefix}";
        string[] folderParts = folderPrefix.TrimEnd('.').Split('.', StringSplitOptions.RemoveEmptyEntries);
        string folderDir = folderParts.Length > 0
            ? Path.Combine(ResourceRootDir, Path.Combine(folderParts))
            : Path.Combine(ResourceRootDir, asm.GetName().Name ?? "resources");

        lock (ExtractLock)
        {
            if (ExtractedFolders.Add(folderKey))
            {
                Directory.CreateDirectory(folderDir);
                foreach (var candidate in GetManifestNames(asm))
                {
                    if (!string.IsNullOrEmpty(folderPrefix) && !candidate.StartsWith(folderPrefix, StringComparison.Ordinal))
                        continue;

                    string relFile = candidate[folderPrefix.Length..];
                    if (relFile.Length == 0)
                        continue;

                    string targetPath = Path.Combine(folderDir, relFile);
                    using var stream = asm.GetManifestResourceStream(candidate);
                    if (stream is null)
                        continue;

                    if (File.Exists(targetPath) && new FileInfo(targetPath).Length == stream.Length)
                        continue;

                    string tempPath = $"{targetPath}.{Environment.ProcessId}.tmp";
                    using (var fs = File.Create(tempPath))
                    {
                        stream.CopyTo(fs);
                    }
                    try
                    {
                        File.Move(tempPath, targetPath, overwrite: false);
                    }
                    catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) && File.Exists(targetPath))
                    {
                        File.Delete(tempPath);
                    }
                }
            }
        }

        string fullPath = string.IsNullOrEmpty(fileName) ? folderDir : Path.Combine(folderDir, fileName);
        return new Uri(fullPath);
    }
    
}
