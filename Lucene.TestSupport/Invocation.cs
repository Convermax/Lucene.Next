namespace Lucene.Support;

public interface Invocation<T>
{
    T Proceed();
}
