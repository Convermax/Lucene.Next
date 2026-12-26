using Lucene.Analysis;

namespace Lucene.Search.Highlight;

/// <summary>
/// A Scorer is responsible for scoring a stream of tokens. These token scores can then be used to
/// compute <see cref="TextFragment"/> scores.
/// </summary>
public interface IScorer
{
    /// <summary>
    /// Called to init the Scorer with a <see cref="TokenStream"/>. You can grab references to the attributes
    /// you are interested in here and access them from <see cref="TokenScore"/>.
    /// </summary>
    /// <param name="tokenStream">the <see cref="TokenStream"/> that will be scored.</param>
    /// <returns>either a <see cref="TokenStream"/> that the Highlighter should continue using (eg if you read
    ///     the tokenSream in this method) or null to continue using the same <see cref="TokenStream"/> that
    ///     was passed in.</returns>
    /// <exception cref="IOException">If there is a low-level I/O error</exception>
    TokenStream Init(TokenStream tokenStream);

    /// <summary>
    /// Called when a new fragment is started for consideration.
    /// </summary>
    /// <param name="newFragment">the fragment that will be scored next</param>
    void StartFragment(TextFragment newFragment);

    /// <summary>
    /// Called for each token in the current fragment. The <see cref="Highlighter"/> will increment the
    /// <see cref="TokenStream"/> passed to init on every call.
    /// </summary>
    /// <returns>a score which is passed to the <see cref="Highlighter"/> class to influence the mark-up of
    ///     the text (this return value is NOT used to score the fragment)</returns>
    float TokenScore { get; }

    /// <summary>
    /// Called when the <see cref="Highlighter"/> has no more tokens for the current fragment - the Scorer
    /// returns the weighting it has derived for the most recent fragment, typically based on the
    /// results of <see cref="TokenScore"/>.
    /// </summary>
    float FragmentScore { get; }
}
