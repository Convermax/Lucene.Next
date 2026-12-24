namespace Lucene.Support;

public interface Future<T1>
{
    bool Cancel(bool v);
    T1 Get();
    T1 Get(int v, TimeUnit sECONDS);
    //internal T1 val;
    //internal bool complete;

    //public Future(T1 val)
    //{
    //    complete = true;
    //    this.val = val;
    //}
    //public Future()
    //{
    //    complete = false;
    //}

    //public virtual bool Cancel(bool v)
    //{
    //    throw new NotImplementedException();
    //}
    //public T1 Get()
    //{
    //    if (!complete)
    //        throw new NotImplementedException();
    //    return val;
    //}

    //public T1 Get(int v, TimeUnit sECONDS)
    //{
    //    if (!complete)
    //        throw new NotImplementedException();
    //    return val;
    //}
}
