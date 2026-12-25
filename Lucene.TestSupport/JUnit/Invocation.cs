namespace Lucene.Support;

public interface IInvocation<T>
{
    T Proceed();
}
