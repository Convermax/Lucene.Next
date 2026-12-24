namespace Lucene.Analysis.Miscellaneous;

public sealed class EmptyTokenStream : TokenStream
{
    public override bool IncrementToken()
    {
        return false;
    }
}
