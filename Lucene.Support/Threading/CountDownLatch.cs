using System.Diagnostics;

namespace Lucene.Support;

public class CountDownLatch
{
    private int m_remain;
    private EventWaitHandle m_event;

    public CountDownLatch(int m_remain)
    {
        if (m_remain < 0)
            throw new ArgumentException($"count < 0: {m_remain}", nameof(m_remain));
        this.m_remain = m_remain;
        m_event = new ManualResetEvent(m_remain == 0);
    }

    public bool Await()
    {
        return m_event.WaitOne();
    }

    public bool Await(int v, TimeUnit mILLISECONDS)
    {
        ArgumentNullException.ThrowIfNull(mILLISECONDS);
        if (v <= 0)
            return m_event.WaitOne(0);
        long timeoutNanos = mILLISECONDS.ToNanos(v);
        if (timeoutNanos <= 0)
            return m_event.WaitOne(0);
        long start = Stopwatch.GetTimestamp();
        while (true)
        {
            long remaining = timeoutNanos - Stopwatch.GetElapsedTime(start).Ticks * 100;
            if (remaining <= 0)
                return m_event.WaitOne(0);
            int waitMs = (int)Math.Min((remaining - 1) / 1_000_000 + 1, int.MaxValue);
            if (m_event.WaitOne(waitMs))
                return true;
        }
    }

    public void CountDown()
    {
        while (true)
        {
            int current = Volatile.Read(ref m_remain);
            if (current <= 0)
                return;
            if (Interlocked.CompareExchange(ref m_remain, current - 1, current) == current)
            {
                if (current == 1)
                    m_event.Set();
                return;
            }
        }
    }

    public int GetCount()
    {
        return Volatile.Read(ref m_remain);
    }

    public override string ToString()
    {
        return $"{GetType().FullName}[Count = {GetCount()}]";
    }
}
