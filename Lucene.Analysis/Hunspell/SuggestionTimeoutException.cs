namespace Lucene.Analysis.Hunspell;

/// <summary>
/// An exception thrown when <see cref="Hunspell.Suggest(string)"/> call takes too long, if <see cref="TimeoutPolicy.THROW_EXCEPTION"/> is used.
/// </summary>
public class SuggestionTimeoutException : Exception
{
    private readonly IList<string> partialResult;
    public SuggestionTimeoutException(string message, IList<string> partialResult) : base(message)
    {
        this.partialResult = partialResult == null ? null : Collections.UnmodifiableList(partialResult);
    }

    /// <returns>partial result calculated by <see cref="Hunspell.Suggest(string)"/> before the time limit was
    ///     exceeded, or <c>null</c> if there's none available</returns>
    public virtual IList<string> GetPartialResult()
    {
        return partialResult;
    }
}
