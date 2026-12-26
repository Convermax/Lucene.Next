using Lucene.Search.Suggest.Analyzing;
using Lucene.Util;
using LookupResult = Lucene.Search.Suggest.Lookup.LookupResult;

namespace Lucene.Search.Suggest;

/// <summary>
/// Interface for enumerating term,weight,payload triples for suggester consumption; currently only
/// <see cref="AnalyzingSuggester"/>, <see cref="FuzzySuggester"/> and <see cref="AnalyzingInfixSuggester"/> support
/// payloads.
/// </summary>
public interface IInputIterator : IBytesRefIterator
{
    /// <summary>
    /// A term's weight, higher numbers mean better suggestions.
    /// </summary>
    long Weight();

    /// <summary>
    /// An arbitrary byte[] to record per suggestion. See <see cref="LookupResult.Payload"/> to retrieve the
    /// payload for each suggestion.
    /// </summary>
    BytesRef Payload();

    /// <summary>
    /// Returns true if the iterator has payloads
    /// </summary>
    bool HasPayloads();

    /// <summary>
    /// A term's contexts context can be used to filter suggestions. May return null, if suggest
    /// entries do not have any context
    /// </summary>
    HashSet<BytesRef> Contexts();

    /// <summary>
    /// Returns true if the iterator has contexts
    /// </summary>
    bool HasContexts();

    /// <summary>
    /// Singleton IInputIterator that iterates over 0 BytesRefs.
    /// </summary>
    static readonly IInputIterator Empty = new InputIteratorWrapper(IBytesRefIterator.Create(() => null));

    /// <summary>
    /// Wraps a BytesRefIterator as a suggester IInputIterator, with all weights set to <c>1</c>
    /// and carries no payload
    /// </summary>
    public class InputIteratorWrapper : IInputIterator
    {
        private readonly IBytesRefIterator wrapped;

        /// <summary>
        /// Creates a new wrapper, wrapping the specified iterator and specifying a weight value of
        /// <c>1</c> for all terms and nullifies associated payloads.
        /// </summary>
        public InputIteratorWrapper(IBytesRefIterator wrapped)
        {
            this.wrapped = wrapped;
        }

        public virtual long Weight()
        {
            return 1;
        }

        public virtual BytesRef Next()
        {
            return wrapped.Next();
        }

        public virtual BytesRef Payload()
        {
            return null;
        }

        public virtual bool HasPayloads()
        {
            return false;
        }

        public virtual HashSet<BytesRef> Contexts()
        {
            return null;
        }

        public virtual bool HasContexts()
        {
            return false;
        }
    }
}
