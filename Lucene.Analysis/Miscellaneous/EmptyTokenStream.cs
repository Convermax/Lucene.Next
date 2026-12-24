namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// An always exhausted token stream.
/// </summary>
public sealed class EmptyTokenStream : TokenStream
{
    public override bool IncrementToken()
    {
        return false;
    }
}
