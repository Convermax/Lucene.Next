namespace Lucene.Util;

/// <summary>
/// Boolean supplier that is allowed to throw an IOException.
/// </summary>
/// <remarks>See <c>java.util.function.BooleanSupplier</c></remarks>
public interface IOBooleanSupplier
{
    /// <summary>
    /// Gets the boolean result.
    /// </summary>
    /// <returns>the result</returns>
    /// <exception cref="IOException">if supplying the result throws an <see cref="IOException"/></exception>
    bool Get();
    /// <summary>
    /// Returns whether the TermState get should be deferred.
    /// </summary>
    /// <returns><c>true</c> if the TermState get should be deferred, <c>false</c> otherwise</returns>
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
