namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Allows Tokens with a given combination of flags to be dropped. If all flags specified are present
/// the token is dropped, otherwise it is retained.
/// </summary>
/// <remarks>Since: 8.8.0</remarks>
/// <seealso cref="DropIfFlaggedFilterFactory"/>
public sealed class DropIfFlaggedFilter : FilteringTokenFilter
{
    private readonly Lucene.Analysis.TokenAttributes.IFlagsAttribute flagsAtt;
    private readonly int dropFlags;
    /// <summary>
    /// Construct a token stream filtering the given input.
    /// </summary>
    /// <param name = "input">the source stream</param>
    /// <param name = "dropFlags">a combination of flags that indicates that the token should be dropped.</param>
    public DropIfFlaggedFilter(TokenStream input, int dropFlags) : base(input)
    {
        flagsAtt = AddAttribute<TokenAttributes.IFlagsAttribute>(typeof(Lucene.Analysis.TokenAttributes.IFlagsAttribute));
        this.dropFlags = dropFlags;
    }

    protected override bool Accept()
    {
        return (flagsAtt.GetFlags() & dropFlags) != dropFlags;
    }
}
