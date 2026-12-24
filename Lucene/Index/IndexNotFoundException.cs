namespace Lucene.Index;

public sealed class IndexNotFoundException : FileNotFoundException
{
    /// <summary>
    /// Creates IndexFileNotFoundException with the description message.
    /// </summary>
    public IndexNotFoundException(string msg) : base(msg)
    {
    }
}
