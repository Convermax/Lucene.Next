using Lucene.Analysis;
using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Analysis.Miscellaneous;
public abstract class ConditionalTokenFilterFactory : TokenFilterFactory, ResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "conditional";
    private IList<TokenFilterFactory> innerFilters;
    protected ConditionalTokenFilterFactory(Dictionary<string, string> args) : base(args)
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
    /// Set the inner filter factories to produce the {@link TokenFilter}s that will be wrapped by the
    /// {@link ConditionalTokenFilter}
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

        Func<TokenStream, TokenStream> innerStream = ((ts) =>
        {
            foreach (TokenFilterFactory factory in innerFilters)
            {
                ts = factory.Create(ts);
            }

            return ts;
        });
        return Create(input, innerStream);
    }

    public virtual void Inform(ResourceLoader loader)
    {
        if (innerFilters == null)
            return;
        foreach (TokenFilterFactory factory in innerFilters)
        {
            if (factory is ResourceLoaderAware)
            {
                ((ResourceLoaderAware)(factory)).Inform(loader);
            }
        }

        DoInform(loader);
    }

    /// <summary>
    /// Initialises this component with the corresponding {@link ResourceLoader}
    /// </summary>
    protected virtual void DoInform(ResourceLoader loader)
    {
    }

    /// <summary>
    /// Modify the incoming {@link TokenStream} with a {@link ConditionalTokenFilter}
    /// </summary>
    protected abstract ConditionalTokenFilter Create(TokenStream input, Func<TokenStream, TokenStream> inner);
}