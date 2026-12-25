namespace Lucene.Index;

/// <summary>
/// <para>
/// Controls the health status of a <see cref="DocumentsWriter"/> sessions. This class used to block
/// incoming indexing threads if flushing significantly slower than indexing to ensure the <see cref="DocumentsWriter"/>s healthiness. If flushing is significantly slower than indexing the net memory
/// used within an <see cref="IndexWriter"/> session can increase very quickly and easily exceed the JVM's
/// available memory.
/// </para>
/// <para>
/// To prevent OOM Errors and ensure IndexWriter's stability this class blocks incoming threads
/// from indexing once 2 x number of available <see cref="DocumentsWriterPerThread"/>s in <see cref="DocumentsWriterPerThreadPool"/> is exceeded. Once flushing catches up and the number of flushing
/// DWPT is equal or lower than the number of active <see cref="DocumentsWriterPerThread"/>s threads are
/// released and can continue indexing.
/// </para>
/// </summary>
internal sealed class DocumentsWriterStallControl
{
    private volatile bool stalled;
    // only with assert
    private int numWaiting;
    // only with assert
    private bool wasStalled;
    // only with assert
    private readonly Dictionary<ThreadWrapper, bool> waiting = new IdentityHashMap<ThreadWrapper, bool>();
    /// <summary>
    /// Update the stalled flag status. This method will set the stalled flag to <c>true</c> iff
    /// the number of flushing <see cref="DocumentsWriterPerThread"/> is greater than the number of active
    /// <see cref="DocumentsWriterPerThread"/>. Otherwise it will reset the <see cref="DocumentsWriterStallControl"/> to healthy and release all threads waiting on <see cref="WaitIfStalled()"/>
    /// </summary>
    internal void UpdateStalled(bool stalled)
    {
        lock (this)
        {
            if (this.stalled != stalled)
            {
                this.stalled = stalled;
                if (stalled)
                {
                    wasStalled = true;
                }

                this.NotifyAll();
            }
        }
    }

    /// <summary>
    /// Blocks if documents writing is currently in a stalled state.
    /// </summary>
    internal void WaitIfStalled()
    {
        if (stalled)
        {
            lock (this)
            {
                if (stalled)
                {
                    // react on the first wakeup call!
                    // don't loop here, higher level logic will re-stall!
                    try
                    {
                        IncWaiters();
                        // Defensive, in case we have a concurrency bug that fails to .notify/All our thread:
                        // just wait for up to 1 second here, and let caller re-stall if it's still needed:
                        this.Wait(1000);
                        DecrWaiters();
                    }
                    catch (System.Threading.ThreadInterruptedException e)
                    {
                        throw new Util.ThreadInterruptedException(e);
                    }
                }
            }
        }
    }

    internal bool AnyStalledThreads()
    {
        return stalled;
    }

    private void IncWaiters()
    {
        numWaiting++;
        if (Asserts.Enabled && !(waiting.Put(Thread.CurrentThread, true) == null))
            throw new InvalidOperationException("waiting.Put(Thread.CurrentThread(),true)==null");
        if (Asserts.Enabled && !(numWaiting > 0))
            throw new InvalidOperationException("numWaiting>0");
    }

    private void DecrWaiters()
    {
        numWaiting--;
        if (Asserts.Enabled && !waiting.Remove(Thread.CurrentThread))
            throw new InvalidOperationException("waiting.Remove(Thread.CurrentThread())!=null");
        if (Asserts.Enabled && !(numWaiting >= 0))
            throw new InvalidOperationException("numWaiting>=0");
    }

    internal bool HasBlocked
    {
        get
        {
            lock (this)
            {
                // for tests
                return numWaiting > 0;
            }
        }
    }

    internal int NumWaiting
    {
        get
        {
            lock (this)
            {
                // for tests
                return numWaiting;
            }
        }
    }

    internal bool IsHealthy
    {
        get
        {
            // for tests
            // volatile read!
            return !stalled;
        }
    }

    internal bool IsThreadQueued(ThreadWrapper t)
    {
        lock (this)
        {
            // for tests
            return waiting.ContainsKey(t);
        }
    }

    internal bool WasStalled()
    {
        lock (this)
        {
            // for tests
            return wasStalled;
        }
    }
}
