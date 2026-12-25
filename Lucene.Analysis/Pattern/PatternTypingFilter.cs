using System.Text.RegularExpressions;
using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Pattern;

/// <summary>
/// Set a type attribute to a parameterized value when tokens are matched by any of a several regex
/// patterns. The value set in the type attribute is parameterized with the match groups of the regex
/// used for matching. In combination with TypeAsSynonymFilter and DropIfFlagged filter this can
/// supply complex synonym patterns that are protected from subsequent analysis, and optionally drop
/// the original term based on the flag set in this filter. See <see cref="PatternTypingFilterFactory"/>
/// for full documentation.
/// </summary>
/// <remarks>Since: 8.8.0</remarks>
/// <seealso cref="PatternTypingFilterFactory"/>
public class PatternTypingFilter : TokenFilter
{
    private readonly PatternTypingRule[] replacementAndFlagByPattern;
    private readonly ICharTermAttribute termAtt;
    private readonly Lucene.Analysis.TokenAttributes.IFlagsAttribute flagAtt;
    private readonly ITypeAttribute typeAtt;
    public PatternTypingFilter(TokenStream input, params PatternTypingRule[] replacementAndFlagByPattern) : base(input)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        flagAtt = AddAttribute<TokenAttributes.IFlagsAttribute>(typeof(Lucene.Analysis.TokenAttributes.IFlagsAttribute));
        typeAtt = AddAttribute<ITypeAttribute>(typeof(ITypeAttribute));
        if (replacementAndFlagByPattern == null || Stream<PatternTypingRule>.Of(replacementAndFlagByPattern).AnyMatch(Objects.IsNull))
        {
            throw new NullReferenceException("replacementAndFlagByPattern");
        }

        this.replacementAndFlagByPattern = replacementAndFlagByPattern;
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            foreach (PatternTypingRule rule in replacementAndFlagByPattern)
            {
                Matcher matcher = rule.pattern.Matcher(termAtt);
                if (matcher.Find())
                {
                    // allow 2nd reset() and find() that occurs inside replaceFirst to avoid excess string
                    // creation
                    typeAtt.SetType(matcher.ReplaceFirst(rule.typeTemplate));
                    flagAtt.SetFlags(rule.flags);
                    return true;
                }
            }

            return true;
        }

        return false;
    }

    /// <summary>
    /// Value holding class for pattern typing rules.
    /// </summary>
    public record PatternTypingRule(Regex pattern, int flags, string typeTemplate)
    {
    }
}
