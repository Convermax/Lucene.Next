namespace Lucene.Analysis.Hunspell;

public class SuggestionTimeoutException : Exception
{
    private readonly IList<string> partialResult;
    public SuggestionTimeoutException(string message, IList<string> partialResult) : base(message)
    {
        this.partialResult = partialResult == null ? null : Collections.UnmodifiableList(partialResult);
    }

    /// <summary>
    /// </summary>
    /// <returns>partial result calculated by {@link Hunspell#suggest} before the time limit was
    ///     exceeded, or {@code null} if there's none available</returns>
    public virtual IList<string> GetPartialResult()
    {
        return partialResult;
    }
}
