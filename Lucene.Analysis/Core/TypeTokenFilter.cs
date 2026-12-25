using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Core;

/// <summary>
/// Removes tokens whose types appear in a set of blocked types from a token stream.
/// </summary>
public sealed class TypeTokenFilter : FilteringTokenFilter
{
    private readonly ISet<string> stopTypes;
    private readonly ITypeAttribute typeAttribute;
    private readonly bool useWhiteList;
    /// <summary>
    /// Create a new <see cref="Lucene.Analysis.Core.TypeTokenFilter"/>.
    /// </summary>
    /// <param name="input">the <see cref="Lucene.Analysis.TokenStream"/> to consume</param>
    /// <param name="stopTypes">the types to filter</param>
    /// <param name="useWhiteList">if true, then tokens whose type is in stopTypes will be kept, otherwise
    ///     they will be filtered out</param>
    public TypeTokenFilter(TokenStream input, ISet<string> stopTypes, bool useWhiteList) : base(input)
    {
        typeAttribute = AddAttribute<ITypeAttribute>(typeof(ITypeAttribute));
        this.stopTypes = Objects.RequireNonNull(stopTypes, "stopTypes");
        this.useWhiteList = useWhiteList;
    }

    /// <summary>
    /// Create a new <see cref="Lucene.Analysis.Core.TypeTokenFilter"/> that filters tokens out (useWhiteList=false).
    /// </summary>
    public TypeTokenFilter(TokenStream input, ISet<string> stopTypes) : this(input, stopTypes, false)
    {
    }

    /// <summary>
    /// By default accept the token if its type is not a stop type. When the useWhiteList parameter is
    /// set to true then accept the token if its type is contained in the stopTypes
    /// </summary>
    protected override bool Accept()
    {
        return useWhiteList == stopTypes.Contains(typeAttribute.Type());
    }
}
