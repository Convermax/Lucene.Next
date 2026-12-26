using System.Globalization;
using Lucene.QueryParsers.Flexible.Core.Util;

namespace Lucene.QueryParsers.Flexible.Core.Parser;

public interface IEscapeQuerySyntax
{
    public enum Type
    {
        String,
        Normal
    }

    string Escape(string text, CultureInfo locale, Type type);

    /// <summary>
    /// The same for a text of which it is known what was escaped in the query. Java passes both as a <c>CharSequence</c>.
    /// </summary>
    string Escape(UnescapedCharSequence text, CultureInfo locale, Type type)
    {
        return Escape(text?.ToString(), locale, type);
    }
}
