namespace Lucene.Support;

public static class ObjectUtils
{
    public static void Wait(this Object obj, long time)
    {
        Monitor.Wait(obj, (int)time);
    }

    public static void Wait(this Object obj)
    {
        Monitor.Wait(obj);
    }

    public static void NotifyAll(this Object obj)
    {
        Monitor.PulseAll(obj);
    }
}
