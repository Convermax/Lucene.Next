namespace Lucene.QueryParsers.Flexible.Messages;

/// <summary>
/// Interface that exceptions should implement to support lazy loading of messages.
/// </summary>
public interface INLSException
{
    IMessage MessageObject { get; }
}
