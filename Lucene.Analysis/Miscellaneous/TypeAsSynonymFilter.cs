using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Adds the <c>TypeAttribute.Type()</c> as a synonym, i.e. another token at the same position,
/// optionally with a specified prefix prepended, optionally transferring flags, and optionally
/// ignoring some types. See <see cref="TypeAsSynonymFilterFactory"/> for full details.
/// </summary>
public sealed class TypeAsSynonymFilter : TokenFilter
{
    private readonly ICharTermAttribute termAtt;
    private readonly ITypeAttribute typeAtt;
    private readonly IPositionIncrementAttribute posIncrAtt;
    private readonly Lucene.Analysis.TokenAttributes.IFlagsAttribute flagsAtt;
    private readonly string prefix;
    private readonly ISet<string> ignore;
    private readonly int synFlagsMask;
    private AttributeSource.State savedToken = null;
    public TypeAsSynonymFilter(TokenStream input) : this(input, null, null, ~0)
    {
    }

    /// <summary>
    /// </summary>
    /// <param name = "input">input tokenstream</param>
    /// <param name = "prefix">Prepend this string to every token type emitted as token text. If null, nothing
    ///     will be prepended.</param>
    public TypeAsSynonymFilter(TokenStream input, string prefix) : this(input, prefix, null, ~0)
    {
    }

    /// <summary>
    /// </summary>
    /// <param name = "input">input tokenstream</param>
    /// <param name = "prefix">Prepend this string to every token type emitted as token text. If null, nothing
    ///     will be prepended.</param>
    /// <param name = "ignore">types to ignore (and not convert to a synonym)</param>
    /// <param name = "synFlagsMask">a mask to control what flags are propagated to the synonym.</param>
    public TypeAsSynonymFilter(TokenStream input, string prefix, ISet<string> ignore, int synFlagsMask) : base(input)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        typeAtt = AddAttribute<ITypeAttribute>(typeof(ITypeAttribute));
        posIncrAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        flagsAtt = AddAttribute<TokenAttributes.IFlagsAttribute>(typeof(Lucene.Analysis.TokenAttributes.IFlagsAttribute));
        this.prefix = prefix;
        this.ignore = ignore;
        this.synFlagsMask = synFlagsMask;
    }

    public override bool IncrementToken()
    {
        if (savedToken != null)
        {
            // Emit last token's type at the same position
            RestoreState(savedToken);
            savedToken = null;
            termAtt.SetEmpty();
            if (prefix != null)
            {
                termAtt.Append(prefix);
            }

            termAtt.Append(typeAtt.Type());
            posIncrAtt.SetPositionIncrement(0);
            // control what flags transfer to synonym
            flagsAtt.SetFlags(flagsAtt.GetFlags() & synFlagsMask);
            return true;
        }
        else if (input.IncrementToken())
        {
            // No pending token type to emit
            string type = typeAtt.Type();
            if (ignore == null || !ignore.Contains(type))
            {
                savedToken = CaptureState();
            }

            return true;
        }

        return false;
    }

    public override void Reset()
    {
        base.Reset();
        savedToken = null;
    }
}
