namespace Lucene.Support;

public class CountDownLatch
{
    private int m_remain;
    private EventWaitHandle m_event;

    public CountDownLatch(int m_remain)
    {
        this.m_remain = m_remain;
        m_event = new ManualResetEvent(m_remain <= 0);
    }

    public bool Await()
    {
        return m_event.WaitOne();
    }

    public bool Await(int v, TimeUnit mILLISECONDS)
    {
        return m_event.WaitOne(TimeSpan.FromMilliseconds(mILLISECONDS.ToMillis(v)));
    }

    public void CountDown()
    {
        if (Interlocked.Decrement(ref m_remain) == 0)
            m_event.Set();
    }

    public int GetCount()
    {
        return Math.Max(0, Volatile.Read(ref m_remain));
    }
}
