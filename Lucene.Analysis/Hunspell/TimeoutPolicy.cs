namespace Lucene.Analysis.Hunspell;

/// <summary>
/// A strategy determining what to do when Hunspell API calls take too much time
/// </summary>
public enum TimeoutPolicy
{
    /// <summary>
    /// Let the computation complete even if it takes ages
    /// </summary>
    NoTimeout,
    /// <summary>
    /// Just stop the calculation and return whatever has been computed so far
    /// </summary>
    ReturnPartialResult,
    /// <summary>
    /// Throw an exception (e.g. <see cref="SuggestionTimeoutException"/>) to make it more clear to the
    /// caller that the timeout happened and the returned results might not be reliable or
    /// reproducible.
    /// </summary>
    ThrowException
}
