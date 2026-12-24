namespace Lucene.Analysis.Miscellaneous;

public sealed class DropIfFlaggedFilter : FilteringTokenFilter
{
    private readonly Lucene.Analysis.Tokenattributes.FlagsAttribute flagsAtt;
    private readonly int dropFlags;
    /// <summary>
    /// Construct a token stream filtering the given input.
    /// </summary>
    /// <param name = "input">the source stream</param>
    /// <param name = "dropFlags">a combination of flags that indicates that the token should be dropped.</param>
    public DropIfFlaggedFilter(TokenStream input, int dropFlags) : base(input)
    {
        flagsAtt = AddAttribute<Tokenattributes.FlagsAttribute>(typeof(Lucene.Analysis.Tokenattributes.FlagsAttribute));
        this.dropFlags = dropFlags;
    }

    protected override bool Accept()
    {
        return (flagsAtt.GetFlags() & dropFlags) != dropFlags;
    }
}
