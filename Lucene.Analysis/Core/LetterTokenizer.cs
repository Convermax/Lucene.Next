using Lucene.Analysis.Util;
using Lucene.Util;

namespace Lucene.Analysis.Core;

/// <summary>
/// <para>
/// A LetterTokenizer is a tokenizer that divides text at non-letters. That's to say, it defines
/// tokens as maximal strings of adjacent letters, as defined by java.lang.Character.isLetter()
/// predicate.
/// </para>
/// <para>
/// Note: this does a decent job for most European languages, but does a terrible job for some
/// Asian languages, where words are not separated by spaces.
/// </para>
/// </summary>
public class LetterTokenizer : CharTokenizer
{
    /// <summary>
    /// Construct a new LetterTokenizer.
    /// </summary>
    public LetterTokenizer()
    {
    }

    /// <summary>
    /// Construct a new LetterTokenizer using a given <c>Lucene.Util.AttributeFactory</c>.
    /// </summary>
    /// <param name="factory">the attribute factory to use for this <see cref="Lucene.Analysis.Tokenizer"/></param>
    public LetterTokenizer(AttributeFactory factory) : base(factory)
    {
    }

    /// <summary>
    /// Construct a new LetterTokenizer using a given <c>Lucene.Util.AttributeFactory</c>.
    /// </summary>
    /// <param name="factory">the attribute factory to use for this <see cref="Lucene.Analysis.Tokenizer"/></param>
    /// <param name="maxTokenLen">maximum token length the tokenizer will emit. Must be greater than 0 and
    ///     less than MAX_TOKEN_LENGTH_LIMIT (1024*1024)</param>
    /// <exception cref="ArgumentException">if maxTokenLen is invalid.</exception>
    public LetterTokenizer(AttributeFactory factory, int maxTokenLen) : base(factory, maxTokenLen)
    {
    }

    /// <summary>
    /// Collects only characters which satisfy <c>char.IsLetter(int)</c>.
    /// </summary>
    protected override bool IsTokenChar(int c)
    {
        return Character.IsLetter(c);
    }
}
