using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace Lucene.QueryParsers.Flexible.Messages;

/// <summary>
/// <para>
/// MessageBundles classes extend this class, to implement a bundle.
/// </para>
/// <para>
/// For Native Language Support (NLS), system of software internationalization.
/// </para>
/// </summary>
public class NLS
{
    private static readonly ConcurrentDictionary<string, Type> bundles = new();
    private static readonly ConcurrentDictionary<(Type Type, string ResourceName), Dictionary<string, string>> propertyCache = new();
    private static readonly Regex keyRegex = new("(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", RegexOptions.Compiled);

    protected NLS()
    {
    }

    public static string GetLocalizedMessage(string key)
    {
        return GetLocalizedMessage(key, CultureInfo.CurrentCulture);
    }

    public static string GetLocalizedMessage(string key, CultureInfo locale)
    {
        object message = GetResourceBundleObject(key, locale);
        if (message == null)
        {
            return "Message with key:" + key + " and locale: " + locale + " not found.";
        }

        return message.ToString();
    }

    public static string GetLocalizedMessage(string key, CultureInfo locale, params object[] args)
    {
        string str = GetLocalizedMessage(key, locale);
        if (args.Length > 0)
        {
            str = FormatMessage(str, args);
        }

        return str;
    }

    public static string GetLocalizedMessage(string key, params object[] args)
    {
        return GetLocalizedMessage(key, CultureInfo.CurrentCulture, args);
    }

    protected static void InitializeMessages(string bundleName, Type clazz)
    {
        try
        {
            Load(clazz);
            bundles.TryAdd(bundleName, clazz);
        }
        catch
        {
            // Ignored at class load time, matching Java NLS.initializeMessages.
        }
    }

    private static object GetResourceBundleObject(string messageKey, CultureInfo locale)
    {
        foreach (Type clazz in bundles.Values)
        {
            foreach (string resourceName in GetCandidateResourceNames(clazz.Name, locale))
            {
                Dictionary<string, string> props = LoadProperties(clazz, resourceName);
                if (props != null && props.TryGetValue(messageKey, out string value))
                {
                    return value;
                }
            }
        }

        return null;
    }

    private static IEnumerable<string> GetCandidateResourceNames(string baseName, CultureInfo locale)
    {
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (string suffix in GetLocaleSuffixes(locale))
        {
            if (seen.Add(suffix))
            {
                yield return baseName + suffix + ".properties";
            }
        }

        CultureInfo defaultLocale = CultureInfo.CurrentCulture;
        if (!Equals(defaultLocale, locale))
        {
            foreach (string suffix in GetLocaleSuffixes(defaultLocale))
            {
                if (seen.Add(suffix))
                {
                    yield return baseName + suffix + ".properties";
                }
            }
        }

        if (seen.Add(""))
        {
            yield return baseName + ".properties";
        }
    }

    private static IEnumerable<string> GetLocaleSuffixes(CultureInfo locale)
    {
        if (locale == null || string.IsNullOrEmpty(locale.Name))
        {
            yield break;
        }

        string tag = locale.Name.Replace('-', '_');
        yield return "_" + tag;

        int sep = tag.IndexOf('_');
        if (sep > 0)
        {
            yield return "_" + tag[..sep];
        }
    }

    private static Dictionary<string, string> LoadProperties(Type clazz, string resourceName)
    {
        return propertyCache.GetOrAdd((clazz, resourceName), static key =>
        {
            using Stream stream = key.Type.GetResourceAsStream(key.ResourceName);
            if (stream == null)
            {
                return null;
            }

            return ParseProperties(stream);
        });
    }

    private static Dictionary<string, string> ParseProperties(Stream stream)
    {
        Dictionary<string, string> result = new(StringComparer.Ordinal);
        using StreamReader reader = new(stream, Encoding.Latin1);
        string line;
        while ((line = reader.ReadLine()) != null)
        {
            int pos = 0;
            while (pos < line.Length && (line[pos] == ' ' || line[pos] == '\t' || line[pos] == '\f'))
            {
                pos++;
            }

            if (pos >= line.Length || line[pos] == '#' || line[pos] == '!')
            {
                continue;
            }

            StringBuilder logical = new();
            while (true)
            {
                int backslashes = 0;
                for (int i = line.Length - 1; i >= pos && line[i] == '\\'; i--)
                {
                    backslashes++;
                }

                if ((backslashes & 1) == 1)
                {
                    logical.Append(line, pos, line.Length - pos - 1);
                    line = reader.ReadLine();
                    if (line == null)
                    {
                        break;
                    }

                    pos = 0;
                    while (pos < line.Length && (line[pos] == ' ' || line[pos] == '\t' || line[pos] == '\f'))
                    {
                        pos++;
                    }
                }
                else
                {
                    logical.Append(line, pos, line.Length - pos);
                    break;
                }
            }

            string entry = logical.ToString();
            int keyEnd = 0;
            bool escaped = false;
            while (keyEnd < entry.Length)
            {
                char c = entry[keyEnd];
                if (escaped)
                {
                    escaped = false;
                }
                else if (c == '\\')
                {
                    escaped = true;
                }
                else if (c == '=' || c == ':' || c == ' ' || c == '\t' || c == '\f')
                {
                    break;
                }

                keyEnd++;
            }

            int valueStart = keyEnd;
            while (valueStart < entry.Length && (entry[valueStart] == ' ' || entry[valueStart] == '\t' || entry[valueStart] == '\f'))
            {
                valueStart++;
            }

            if (valueStart < entry.Length && (entry[valueStart] == '=' || entry[valueStart] == ':'))
            {
                valueStart++;
                while (valueStart < entry.Length && (entry[valueStart] == ' ' || entry[valueStart] == '\t' || entry[valueStart] == '\f'))
                {
                    valueStart++;
                }
            }

            string key = UnescapeProperty(entry, 0, keyEnd);
            string value = UnescapeProperty(entry, valueStart, entry.Length - valueStart);
            result[key] = value;
        }

        return result;
    }

    private static string UnescapeProperty(string text, int start, int length)
    {
        StringBuilder sb = new(length);
        int end = start + length;
        for (int i = start; i < end; i++)
        {
            char c = text[i];
            if (c == '\\' && i + 1 < end)
            {
                char next = text[++i];
                switch (next)
                {
                    case 't':
                        sb.Append('\t');
                        break;
                    case 'r':
                        sb.Append('\r');
                        break;
                    case 'n':
                        sb.Append('\n');
                        break;
                    case 'f':
                        sb.Append('\f');
                        break;
                    case 'u' when i + 4 < end:
                        string hex = text.Substring(i + 1, 4);
                        if (int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                        {
                            sb.Append((char)code);
                            i += 4;
                        }
                        else
                        {
                            sb.Append('u');
                        }
                        break;
                    default:
                        sb.Append(next);
                        break;
                }
            }
            else
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }

    private static string FormatMessage(string pattern, object[] args)
    {
        StringBuilder sb = new(pattern.Length + 16);
        bool inQuote = false;
        for (int i = 0; i < pattern.Length; i++)
        {
            char c = pattern[i];
            if (c == '\'')
            {
                if (i + 1 < pattern.Length && pattern[i + 1] == '\'')
                {
                    sb.Append('\'');
                    i++;
                }
                else
                {
                    inQuote = !inQuote;
                }
            }
            else if (!inQuote && c == '{')
            {
                int close = pattern.IndexOf('}', i + 1);
                if (close > i + 1 && int.TryParse(pattern.AsSpan(i + 1, close - i - 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int idx) && idx >= 0 && idx < args.Length)
                {
                    sb.Append(Convert.ToString(args[idx], CultureInfo.InvariantCulture));
                    i = close;
                }
                else
                {
                    sb.Append(c);
                }
            }
            else
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }

    private static void Load(Type clazz)
    {
        FieldInfo[] fieldArray = clazz.GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
        foreach (FieldInfo field in fieldArray)
        {
            if (field.FieldType == typeof(string) && !field.IsInitOnly && !field.IsLiteral)
            {
                string key = keyRegex.Replace(field.Name, "_").ToUpperInvariant();
                field.SetValue(null, key);
                ValidateMessage(key, clazz);
            }
        }
    }

    private static void ValidateMessage(string key, Type clazz)
    {
        try
        {
            foreach (string resourceName in GetCandidateResourceNames(clazz.Name, CultureInfo.CurrentCulture))
            {
                Dictionary<string, string> props = LoadProperties(clazz, resourceName);
                if (props != null && props.ContainsKey(key))
                {
                    return;
                }
            }
        }
        catch
        {
            // Ignored, matching Java NLS.validateMessage.
        }
    }
}
