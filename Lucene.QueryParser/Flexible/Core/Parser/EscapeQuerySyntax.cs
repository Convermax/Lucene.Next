using System.Globalization;

namespace Lucene.QueryParsers.Flexible.Core.Parser;

public interface IEscapeQuerySyntax
{
    public enum Type
    {
        String,
        Normal
    }

    ICharSequence Escape(ICharSequence text, CultureInfo locale, Type type);
}
