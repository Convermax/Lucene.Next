namespace Lucene.Util;

/// <summary>
/// A simple iterator interface for <see cref="BytesRef"/> iteration.
/// </summary>
public interface IBytesRefIterator
{
    /// <summary>
    /// Increments the iteration to the next <see cref="BytesRef"/> in the iterator. Returns the resulting
    /// <see cref="BytesRef"/> or <c>null</c> if the end of the iterator is reached. The returned
    /// BytesRef may be re-used across calls to next. After this method returns null, do not call it
    /// again: the results are undefined.
    /// </summary>
    /// <returns>the next <see cref="BytesRef"/> in the iterator or <c>null</c> if the end of the
    ///     iterator is reached.</returns>
    /// <exception cref="IOException">If there is a low-level I/O error.</exception>
    BytesRef Next();
    /// <summary>
    /// Singleton BytesRefIterator that iterates over 0 BytesRefs.
    /// </summary>
    internal static IBytesRefIterator Empty = new AnonymousBytesRefIterator(() => null);
    private class AnonymousBytesRefIterator : IBytesRefIterator
    {
        private Func<BytesRef> value;

        public AnonymousBytesRefIterator(Func<BytesRef> value)
        {
            this.value = value;
        }

        public BytesRef Next()
        {
            return value();
        }
    }
    static IBytesRefIterator Create(Func<BytesRef> callback) => new AnonymousBytesRefIterator(callback);
}
