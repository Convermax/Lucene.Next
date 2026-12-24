namespace Lucene.Index;

/// <summary>
/// Signals that no index was found in the Directory. Possibly because the directory is empty,
/// however can also indicate an index corruption.
/// </summary>
public sealed class IndexNotFoundException : FileNotFoundException
{
    /// <summary>
    /// Creates IndexFileNotFoundException with the description message.
    /// </summary>
    public IndexNotFoundException(string msg) : base(msg)
    {
    }
}
