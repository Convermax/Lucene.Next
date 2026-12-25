using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Core;

/// <summary>
/// <para>
/// Normalizes token text to UPPER CASE.
/// </para>
/// <para>
/// <b>NOTE:</b> In Unicode, this transformation may lose information when the upper case
/// character represents more than one lower case character. Use this filter when you require
/// uppercase tokens. Use the <see cref="LowerCaseFilter"/> for general search matching
/// </para>
/// </summary>
public sealed class UpperCaseFilter : TokenFilter
{
    private readonly ICharTermAttribute termAtt;
    /// <summary>
    /// Create a new UpperCaseFilter, that normalizes token text to upper case.
    /// </summary>
    /// <param name = "in">TokenStream to filter</param>
    public UpperCaseFilter(TokenStream @in) : base(@in)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            CharacterUtils.ToUpperCase(termAtt.Buffer, 0, termAtt.Length);
            return true;
        }
        else
        {
            return false;
        }
    }
}
