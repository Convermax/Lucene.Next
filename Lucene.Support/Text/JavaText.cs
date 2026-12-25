using System.Collections;
using System.Globalization;

namespace Lucene.Support;

/// <summary>
/// Texts as Java writes them. Its numbers have a point and a digit after it, and an exponent below 0.001 and from 10,000,000 on. Its collections
/// show what is in them, where those of .NET give the name of their type
/// </summary>
public static class JavaText
{
    public static string Format(bool value) => value ? "true" : "false";
    public static string Format(char value) => char.ToString(value);
    public static string Format(long value) => value.ToString(CultureInfo.InvariantCulture);
    public static string Format(float value) => float.IsFinite(value) ? Format(Shortest(value)) : Special(value);
    public static string Format(double value) => double.IsFinite(value) ? Format(Shortest(value)) : Special(value);

    public static string Format(object? value) => value switch
    {
        null => "null",
        bool b => Format(b),
        float f => Format(f),
        double d => Format(d),
        Thread thread => Format(thread),
        Enum constant when constant.GetType().FullName!.StartsWith("Lucene.", StringComparison.Ordinal) => EnumUtils.Java(constant.ToString()),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        IEnumerable items and not Array when !HasText(items.GetType()) => FormatCollection(items),
        _ when value.GetType() is { IsGenericType: true } type && type.GetGenericTypeDefinition() == typeof(KeyValuePair<,>) =>
            $"{Format(type.GetProperty("Key")!.GetValue(value))}={Format(type.GetProperty("Value")!.GetValue(value))}",
        _ => value.ToString() ?? "null"
    };

    private static bool HasText(Type type) => type.GetMethod(nameof(ToString), Type.EmptyTypes)!.DeclaringType != typeof(object);

    internal static string FormatCollection(IEnumerable items)
    {
        bool map = items is IDictionary || Array.Exists(items.GetType().GetInterfaces(), i =>
            i.IsGenericType && (i.GetGenericTypeDefinition() == typeof(IDictionary<,>) || i.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>)));
        if (map)
        {
            string entries = string.Join(", ", items.Cast<object?>().Select(item =>
            {
                if (item is DictionaryEntry de)
                    return $"{FormatMapItem(de.Key, items)}={FormatMapItem(de.Value, items)}";
                if (item is not null && item.GetType() is { IsGenericType: true } kt && kt.GetGenericTypeDefinition() == typeof(KeyValuePair<,>))
                    return $"{FormatMapItem(kt.GetProperty("Key")!.GetValue(item), items)}={FormatMapItem(kt.GetProperty("Value")!.GetValue(item), items)}";
                return Format(item);
            }));
            return $"{{{entries}}}";
        }
        string text = string.Join(", ", items.Cast<object?>().Select(item => ReferenceEquals(item, items) ? "(this Collection)" : Format(item)));
        return $"[{text}]";
    }

    private static string FormatMapItem(object? item, object map) => ReferenceEquals(item, map) ? "(this Map)" : Format(item);

    private static string Format(Thread thread) => $"Thread[#{thread.ManagedThreadId},{thread.GetName()},{JavaPriority(thread.Priority)},]";

    private static int JavaPriority(ThreadPriority priority) => priority switch
    {
        ThreadPriority.Lowest => 1,
        ThreadPriority.BelowNormal => 3,
        ThreadPriority.Normal => 5,
        ThreadPriority.AboveNormal => 7,
        ThreadPriority.Highest => 10,
        _ => 5,
    };

    private static string Special(double value) => double.IsNaN(value) ? "NaN" : value > 0 ? "Infinity" : "-Infinity";

    private static string Shortest<T>(T value)
        where T : IFormattable
    {
        string shortest = value.ToString("R", CultureInfo.InvariantCulture);
        // where one digit is enough, Java looks for the nearest number with two: 4.9E-324, not 5.0E-324
        return shortest.IndexOf('E') == (shortest[0] == '-' ? 2 : 1) ? value.ToString("E1", CultureInfo.InvariantCulture) : shortest;
    }

    /// <param name="number">the shortest digits that give the number back, as .NET finds them: -1.5E-07, 0.001, 12</param>
    private static string Format(string number)
    {
        string sign = number.StartsWith('-') ? "-" : "";
        string[] parts = number[sign.Length..].Split('E');
        int point = parts[0].IndexOf('.');
        string digits = parts[0].Replace(".", "");
        int whole = (point < 0 ? digits.Length : point) + (parts.Length > 1 ? int.Parse(parts[1], CultureInfo.InvariantCulture) : 0); // digits before the point
        int zeros = digits.Length - digits.TrimStart('0').Length;
        digits = digits[zeros..].TrimEnd('0');
        whole -= zeros;
        if (digits.Length == 0)
            return sign + "0.0";
        if (whole is < -2 or > 7)
            return $"{sign}{digits[0]}.{(digits.Length > 1 ? digits[1..] : "0")}E{(whole - 1).ToString(CultureInfo.InvariantCulture)}";
        if (whole <= 0)
            return $"{sign}0.{new string('0', -whole)}{digits}";
        return digits.Length <= whole ? $"{sign}{digits.PadRight(whole, '0')}.0" : $"{sign}{digits[..whole]}.{digits[whole..]}";
    }
}
