using Lucene.Util;

namespace Lucene.Search.Suggest;

/// <summary>
/// Reusable Logic for confirming that Lookup impls can return suggestions during a 'rebuild'
/// </summary>
public sealed class SuggestRebuildTestUtil
{
    /// <summary>
    /// Given a <see cref="Lookup"/> impl and some assertion callbacks, confirms that assertions which pass
    /// after an initial build will continue to pass during a (slow) rebuild w/new data (in a
    /// background thread), and that (optional) new assertions will pass once the rebuild is complete
    /// </summary>
    /// <param name="suggester">to be tested</param>
    /// <param name="initialData">initial data to use for initial <see cref="Lookup.Build"/></param>
    /// <param name="initialChecks">assertions to test after the initial build, and during the re-<see cref="Lookup.Build"/></param>
    /// <param name="extraData">will be added to <c>initialData</c> and used to re-<c>build()</c>
    ///     the suggester</param>
    /// <param name="finalChecks">assertions to test after the re-<c>build()</c> completes</param>
    public static void TestLookupsDuringReBuild(Lookup suggester, IList<Input> initialData, ExceptionalCallback initialChecks, IList<Input> extraData, ExceptionalCallback finalChecks)
    {
        // copy we can mutate
        IList<Input> data = new List<Input>(initialData);
        suggester.Build(new InputArrayIterator(data));

        // sanity check initial results
        initialChecks(suggester);

        // modify source data we're going to build from, and spin up background thread that
        // will rebuild (slowly)
        data.AddAll(extraData);
        Lucene.Support.Semaphore readyToCheck = new Lucene.Support.Semaphore(0);
        Lucene.Support.Semaphore readyToAdvance = new Lucene.Support.Semaphore(0);
        AtomicReference<Exception> buildError = new AtomicReference<Exception>();
        ThreadWrapper rebuilder = new ThreadWrapper(() =>
        {
            try
            {
                suggester.Build(new DelayedInputIterator(readyToCheck, readyToAdvance, new InputArrayIterator(data.GetEnumerator())));
            }
            catch (Exception t)
            {
                buildError.Set(t);
                readyToCheck.Release(data.Count * 100); // flood the semaphore so we don't block
            }
        });
        rebuilder.Start();
        // at every stage of the slow rebuild, we should still be able to get our original suggestions
        // (+1 iteration to ensure final next() call can return null)
        for (int i = 0; i < data.Count + 1; i++)
        {
            try
            {
                Assert.Null(buildError.Get());
                readyToCheck.Acquire();
                initialChecks(suggester);
                readyToAdvance.Release();
            }
            catch (Exception)
            {
                readyToAdvance.Release(data.Count * 100); // flood the semaphore so we don't block
                throw;
            }
        }
        // once all the data is released from the iterator, the background rebuild should finish, and
        // suggest results
        // should change
        rebuilder.Join();
        Assert.Null(buildError.Get());
        finalChecks(suggester);
    }

    /// <summary>
    /// Simple marker interface to allow <see cref="TestLookupsDuringReBuild"/> callbacks to throw
    /// Exceptions
    /// </summary>
    public delegate void ExceptionalCallback(Lookup suggester);

    /// <summary>
    /// An InputArrayIterator wrapper whose <see cref="IInputIterator.Next"/> method releases on a Semaphore,
    /// and then acquires from a different Semaphore.
    /// </summary>
    private sealed class DelayedInputIterator : IInputIterator
    {
        private readonly Lucene.Support.Semaphore ReleaseOnNext;
        private readonly Lucene.Support.Semaphore AcquireOnNext;
        private readonly IInputIterator Inner;

        internal DelayedInputIterator(Lucene.Support.Semaphore releaseOnNext, Lucene.Support.Semaphore acquireOnNext, IInputIterator inner)
        {
            if (Asserts.Enabled && !(null != releaseOnNext))
                throw new InvalidOperationException("null!=ReleaseOnNext");
            if (Asserts.Enabled && !(null != acquireOnNext))
                throw new InvalidOperationException("null!=AcquireOnNext");
            if (Asserts.Enabled && !(null != inner))
                throw new InvalidOperationException("null!=Inner");
            ReleaseOnNext = releaseOnNext;
            AcquireOnNext = acquireOnNext;
            Inner = inner;
        }

        public BytesRef Next()
        {
            ReleaseOnNext.Release();
            try
            {
                AcquireOnNext.Acquire();
            }
            catch (System.Threading.ThreadInterruptedException e)
            {
                throw new Exception(e.Message, e);
            }

            return Inner.Next();
        }

        public long Weight()
        {
            return Inner.Weight();
        }

        public BytesRef Payload()
        {
            return Inner.Payload();
        }

        public bool HasPayloads()
        {
            return Inner.HasPayloads();
        }

        public HashSet<BytesRef> Contexts()
        {
            return Inner.Contexts();
        }

        public bool HasContexts()
        {
            return Inner.HasContexts();
        }
    }
}
