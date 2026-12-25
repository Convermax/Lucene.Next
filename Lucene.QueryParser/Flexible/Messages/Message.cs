using System.Globalization;

namespace Lucene.QueryParsers.Flexible.Messages;

/// <summary>
/// Message Interface for a lazy loading. For Native Language Support (NLS), system of software
/// internationalization.
/// </summary>
public interface IMessage
{
    string Key { get; }
    object[] Arguments { get; }
    string LocalizedMessage { get; }
    string GetLocalizedMessage(CultureInfo locale);
}
