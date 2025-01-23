
namespace System;
public class CountDownLatch
{
    private int v;

    public CountDownLatch(int v)
    {
        this.v = v;
    }

    public bool Await()
    {
        throw new NotImplementedException();
    }

    public bool Await(int v, TimeUnit mILLISECONDS)
    {
        throw new NotImplementedException();
    }

    public void CountDown()
    {
        throw new NotImplementedException();
    }

    public int GetCount()
    {
        throw new NotImplementedException();
    }
}