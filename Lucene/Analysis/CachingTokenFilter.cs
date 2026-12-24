using Lucene.Util;

namespace Lucene.Analysis;

/// <summary>
/// <para>
/// This class can be used if the token attributes of a TokenStream are intended to be consumed more
/// than once. It caches all token attribute states locally in a List when the first call to <c>IncrementToken()</c> is called. Subsequent calls will use the cache.
/// </para>
/// <para>
/// <i>Important:</i> Like any proper TokenFilter, <c>Reset()</c> propagates to the input,
/// although only before <c>IncrementToken()</c> is called the first time. Prior to Lucene 5, it
/// was never propagated.
/// </para>
/// </summary>
[IgnoreRandomChains(reason: "doesn't actual reset itself! TODO: this statement is probably obsolete as of LUCENE-6121")]
public sealed class CachingTokenFilter : TokenFilter
{
    private IList<AttributeSource.State> cache = null;
    private IEnumerator<AttributeSource.State> iterator = null;
    private AttributeSource.State finalState;
    /// <summary>
    /// Create a new CachingTokenFilter around <c>input</c>. As with any normal TokenFilter, do
    /// <i>not</i> call reset on the input; this filter will do it normally.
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
            cache = new List<State>(64);
            FillCache();
            iterator = cache.GetEnumerator();
        }

        if (!iterator.MoveNext())
        {
            // the cache is exhausted, return false
            return false;
        }

        // Since the TokenFilter can be reset, the tokens need to be preserved as immutable.
        RestoreState(iterator.Current);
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
