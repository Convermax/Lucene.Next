using J2N;
using Lucene.Analysis.Tokenattributes;

namespace Lucene.Analysis.Core;

public sealed class TypeTokenFilter : FilteringTokenFilter
{
    private readonly ISet<string> stopTypes;
    private readonly TypeAttribute typeAttribute;
    private readonly bool useWhiteList;
    /// <summary>
    /// Create a new {@link TypeTokenFilter}.
    /// </summary>
    /// <param name = "input">the {@link TokenStream} to consume</param>
    /// <param name = "stopTypes">the types to filter</param>
    /// <param name = "useWhiteList">if true, then tokens whose type is in stopTypes will be kept, otherwise
    ///     they will be filtered out</param>
    public TypeTokenFilter(TokenStream input, ISet<string> stopTypes, bool useWhiteList) : base(input)
    {
        typeAttribute = AddAttribute<TypeAttribute>(typeof(TypeAttribute));
        this.stopTypes = Objects.RequireNonNull(stopTypes, "stopTypes");
        this.useWhiteList = useWhiteList;
    }

    /// <summary>
    /// Create a new {@link TypeTokenFilter} that filters tokens out (useWhiteList=false).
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
