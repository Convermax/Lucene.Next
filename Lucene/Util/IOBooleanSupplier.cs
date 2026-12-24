namespace Lucene.Util;

public interface IOBooleanSupplier
{
    /// <summary>
    /// Gets the boolean result.
    /// </summary>
    /// <returns>the result</returns>
    /// <exception cref = "IOException">if supplying the result throws an {@link IOException}</exception>
    bool Get();
    /// <summary>
    /// Returns whether the TermState get should be deferred.
    /// </summary>
    /// <returns>{@code true} if the TermState get should be deferred, {@code false} otherwise</returns>
    bool DoDefer()
    {
        return false;
    }
    static IOBooleanSupplier ToSupplier(Func<bool> deleg)
    {
        return new AnonymousIBooleanSupplier(deleg);
    }
    class AnonymousIBooleanSupplier : IOBooleanSupplier
    {
        private Func<bool> deleg;

        public AnonymousIBooleanSupplier(Func<bool> deleg)
        {
            this.deleg = deleg;
        }

        public bool Get()
        {
            return deleg();
        }
    }
}
