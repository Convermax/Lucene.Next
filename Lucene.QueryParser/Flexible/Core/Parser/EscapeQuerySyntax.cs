using System.Globalization;

namespace Lucene.QueryParsers.Flexible.Core.Parser;

public interface IEscapeQuerySyntax
{
    public enum Type
    {
        String,
        Normal
    }

    string Escape(string text, CultureInfo locale, Type type);
}
