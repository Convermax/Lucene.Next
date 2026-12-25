using System.Collections.Frozen;
using System.Text.RegularExpressions;

namespace Lucene.Support;

public static partial class EnumUtils
{
    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])")]
    private static partial Regex Words { get; }

    private static class Names<T>
        where T : struct, Enum
    {
        public static readonly FrozenDictionary<T, string> Of = Enum.GetNames<T>().DistinctBy(Enum.Parse<T>).ToFrozenDictionary(Enum.Parse<T>, Java);
        public static readonly FrozenDictionary<string, T> By = Enum.GetNames<T>().ToFrozenDictionary(Java, Enum.Parse<T>);
    }

    /// <summary>A name as Java writes it: SORTED_NUMERIC for SortedNumeric.</summary>
    internal static string Java(string name) => Words.Replace(name, "_").ToUpperInvariant();

    /// <summary>
    /// The name of a value as Java writes it. Messages have it, and so do some files of an index, therefore it is not to change.
    /// </summary>
    public static string Name<T>(this T value)
        where T : struct, Enum
    {
        return Names<T>.Of.TryGetValue(value, out string? name) ? name : value.ToString();
    }

    /// <summary>The value to a name that Java, or <see cref="Name"/>, has written.</summary>
    public static T ValueOf<T>(string name)
        where T : struct, Enum
    {
        return Names<T>.By.TryGetValue(name, out T value) ? value : throw new ArgumentException($"No enum constant {typeof(T).FullName}.{name}");
    }

    public static int Ordinal<T>(this T eval)
        where T : struct, Enum
    {
        return Array.IndexOf(Enum.GetValues<T>(), eval);
    }
}
