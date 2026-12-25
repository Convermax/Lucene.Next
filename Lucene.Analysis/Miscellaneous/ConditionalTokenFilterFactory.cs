using Lucene.Util;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Abstract parent class for analysis factories that create <see cref="ConditionalTokenFilter"/> instances
/// </summary>
/// <remarks>
/// <para>Since: 7.4.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public abstract class ConditionalTokenFilterFactory : TokenFilterFactory, IResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "conditional";
    private IList<TokenFilterFactory> innerFilters;
    protected ConditionalTokenFilterFactory(IDictionary<string, string> args) : base(args)
    {
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public ConditionalTokenFilterFactory()
    {
        throw DefaultCtorException();
    }

    /// <summary>
    /// Set the inner filter factories to produce the <see cref="Lucene.Analysis.TokenFilter"/>s that will be wrapped by the
    /// <see cref="ConditionalTokenFilter"/>
    /// </summary>
    public virtual void SetInnerFilters(IList<TokenFilterFactory> innerFilters)
    {
        this.innerFilters = innerFilters;
    }

    public override TokenStream Create(TokenStream input)
    {
        if (innerFilters == null || innerFilters.Count == 0)
        {
            return input;
        }

        Func<TokenStream, TokenStream> innerStream = (ts) =>
        {
            foreach (TokenFilterFactory factory in innerFilters)
            {
                ts = factory.Create(ts);
            }

            return ts;
        };
        return Create(input, innerStream);
    }

    public virtual void Inform(IResourceLoader loader)
    {
        if (innerFilters == null)
            return;
        foreach (TokenFilterFactory factory in innerFilters)
        {
            if (factory is IResourceLoaderAware rla)
            {
                rla.Inform(loader);
            }
        }

        DoInform(loader);
    }

    /// <summary>
    /// Initialises this component with the corresponding <see cref="IResourceLoader"/>
    /// </summary>
    protected virtual void DoInform(IResourceLoader loader)
    {
    }

    /// <summary>
    /// Modify the incoming <see cref="Lucene.Analysis.TokenStream"/> with a <see cref="ConditionalTokenFilter"/>
    /// </summary>
    protected abstract ConditionalTokenFilter Create(TokenStream input, Func<TokenStream, TokenStream> inner);
}
