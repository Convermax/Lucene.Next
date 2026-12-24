using J2N;
using Lucene.Analysis.Util;
using Lucene.Util;

namespace Lucene.Analysis.Core;

public sealed class WhitespaceTokenizer : CharTokenizer
{
    /// <summary>
    /// Construct a new WhitespaceTokenizer.
    /// </summary>
    public WhitespaceTokenizer()
    {
    }

    /// <summary>
    /// Construct a new WhitespaceTokenizer using a given {@link
    /// org.apache.lucene.util.AttributeFactory}.
    /// </summary>
    /// <param name = "factory">the attribute factory to use for this {@link Tokenizer}</param>
    public WhitespaceTokenizer(AttributeFactory factory) : base(factory)
    {
    }

    /// <summary>
    /// Construct a new WhitespaceTokenizer using a given max token length
    /// </summary>
    /// <param name = "maxTokenLen">maximum token length the tokenizer will emit. Must be greater than 0 and
    ///     less than MAX_TOKEN_LENGTH_LIMIT (1024*1024)</param>
    /// <exception cref = "IllegalArgumentException">if maxTokenLen is invalid.</exception>
    public WhitespaceTokenizer(int maxTokenLen) : base(TokenStream.DEFAULT_TOKEN_ATTRIBUTE_FACTORY, maxTokenLen)
    {
    }

    /// <summary>
    /// Construct a new WhitespaceTokenizer using a given {@link
    /// org.apache.lucene.util.AttributeFactory}.
    /// </summary>
    /// <param name = "factory">the attribute factory to use for this {@link Tokenizer}</param>
    /// <param name = "maxTokenLen">maximum token length the tokenizer will emit. Must be greater than 0 and
    ///     less than MAX_TOKEN_LENGTH_LIMIT (1024*1024)</param>
    /// <exception cref = "IllegalArgumentException">if maxTokenLen is invalid.</exception>
    public WhitespaceTokenizer(AttributeFactory factory, int maxTokenLen) : base(factory, maxTokenLen)
    {
    }

    /// <summary>
    /// Collects only characters which do not satisfy {@link Character#isWhitespace(int)}.
    /// </summary>
    protected override bool IsTokenChar(int c)
    {
        return !Character.IsWhiteSpace(c);
    }
}
