using Lucene.Analysis.Util;
using Lucene.Util;

namespace Lucene.Analysis.Core;

/// <summary>
/// A tokenizer that divides text at whitespace characters as defined by <c>char.IsWhitespace(int)</c>. Note: That definition explicitly excludes the non-breaking space.
/// Adjacent sequences of non-Whitespace characters form tokens.
/// </summary>
/// <seealso cref="UnicodeWhitespaceTokenizer"/>
public sealed class WhitespaceTokenizer : CharTokenizer
{
    /// <summary>
    /// Construct a new WhitespaceTokenizer.
    /// </summary>
    public WhitespaceTokenizer()
    {
    }

    /// <summary>
    /// Construct a new WhitespaceTokenizer using a given <c>Lucene.Util.AttributeFactory</c>.
    /// </summary>
    /// <param name="factory">the attribute factory to use for this <see cref="Lucene.Analysis.Tokenizer"/></param>
    public WhitespaceTokenizer(AttributeFactory factory) : base(factory)
    {
    }

    /// <summary>
    /// Construct a new WhitespaceTokenizer using a given max token length
    /// </summary>
    /// <param name="maxTokenLen">maximum token length the tokenizer will emit. Must be greater than 0 and
    ///     less than MAX_TOKEN_LENGTH_LIMIT (1024*1024)</param>
    /// <exception cref="ArgumentException">if maxTokenLen is invalid.</exception>
    public WhitespaceTokenizer(int maxTokenLen) : base(TokenStream.DEFAULT_TOKEN_ATTRIBUTE_FACTORY, maxTokenLen)
    {
    }

    /// <summary>
    /// Construct a new WhitespaceTokenizer using a given <c>Lucene.Util.AttributeFactory</c>.
    /// </summary>
    /// <param name="factory">the attribute factory to use for this <see cref="Lucene.Analysis.Tokenizer"/></param>
    /// <param name="maxTokenLen">maximum token length the tokenizer will emit. Must be greater than 0 and
    ///     less than MAX_TOKEN_LENGTH_LIMIT (1024*1024)</param>
    /// <exception cref="ArgumentException">if maxTokenLen is invalid.</exception>
    public WhitespaceTokenizer(AttributeFactory factory, int maxTokenLen) : base(factory, maxTokenLen)
    {
    }

    /// <summary>
    /// Collects only characters which do not satisfy <c>char.IsWhitespace(int)</c>.
    /// </summary>
    protected override bool IsTokenChar(int c)
    {
        return !Character.IsWhiteSpace(c);
    }
}
