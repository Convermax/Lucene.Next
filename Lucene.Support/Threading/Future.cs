namespace Lucene.Support;

public interface IFuture<T1>
{
    bool IsDone { get; }
    bool Cancel(bool v);
    T1 Get();
    T1 Get(int v, TimeUnit unit);
}
