using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Analysis;
[IgnoreRandomChains(reason: "doesn't actual reset itself! TODO: this statement is probably obsolete as of LUCENE-6121")]
public sealed class CachingTokenFilter : TokenFilter
{
    private IList<AttributeSource.State> cache = null;
    private IEnumerator<AttributeSource.State> iterator = null;
    private AttributeSource.State finalState;
    /// <summary>
    /// Create a new CachingTokenFilter around <code>input</code>. As with any normal TokenFilter, do
    /// <em>not</em> call reset on the input; this filter will do it normally.
    /// </summary>
    public CachingTokenFilter(TokenStream input) : base(input)
    {
    }

    /// <summary>
    /// Propagates reset if incrementToken has not yet been called. Otherwise it rewinds the iterator
    /// to the beginning of the cached list.
    /// </summary>
    public override void Reset()
    {
        if (cache == null)
        {
            // first time
            input.Reset();
        }
        else
        {
            iterator = cache.GetEnumerator();
        }
    }

    /// <summary>
    /// The first time called, it'll read and cache all tokens from the input.
    /// </summary>
    public override bool IncrementToken()
    {
        if (cache == null)
        {
            // first-time
            // fill cache lazily
            cache = new List(64);
            FillCache();
            iterator = cache.GetEnumerator();
        }

        if (!iterator.HasNext())
        {
            // the cache is exhausted, return false
            return false;
        }

        // Since the TokenFilter can be reset, the tokens need to be preserved as immutable.
        RestoreState(iterator.Next());
        return true;
    }

    public override void End()
    {
        if (finalState != null)
        {
            RestoreState(finalState);
        }
    }

    private void FillCache()
    {
        while (input.IncrementToken())
        {
            cache.Add(CaptureState());
        }

        // capture final state
        input.End();
        finalState = CaptureState();
    }

    /// <summary>
    /// If the underlying token stream was consumed and cached.
    /// </summary>
    public bool IsCached()
    {
        return cache != null;
    }
}