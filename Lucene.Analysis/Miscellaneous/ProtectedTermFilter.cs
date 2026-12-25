using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// A ConditionalTokenFilter that only applies its wrapped filters to tokens that are not contained
/// in a protected set.
/// </summary>
public class ProtectedTermFilter : ConditionalTokenFilter
{
    private readonly CharArraySet protectedTerms;
    private readonly ICharTermAttribute termAtt;
    /// <summary>
    /// Creates a new ProtectedTermFilter
    /// </summary>
    /// <param name = "protectedTerms">the set of terms to skip the wrapped filters for</param>
    /// <param name = "input">the input TokenStream</param>
    /// <param name = "inputFactory">a factory function to create the wrapped filter(s)</param>
    public ProtectedTermFilter(CharArraySet protectedTerms, TokenStream input, Func<TokenStream, TokenStream> inputFactory) : base(input, inputFactory)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        this.protectedTerms = protectedTerms;
    }

    protected override bool ShouldFilter()
    {
        bool b = protectedTerms.Contains(termAtt.Buffer, 0, termAtt.Length);
        return b == false;
    }
}
