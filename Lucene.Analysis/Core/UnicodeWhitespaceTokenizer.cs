using Lucene.Analysis.Util;
using Lucene.Util;

namespace Lucene.Analysis.Core;

public sealed class UnicodeWhitespaceTokenizer : CharTokenizer
{
    /// <summary>
    /// Construct a new UnicodeWhitespaceTokenizer.
    /// </summary>
    public UnicodeWhitespaceTokenizer()
    {
    }

    /// <summary>
    /// Construct a new UnicodeWhitespaceTokenizer using a given {@link
    /// org.apache.lucene.util.AttributeFactory}.
    /// </summary>
    /// <param name = "factory">the attribute factory to use for this {@link Tokenizer}</param>
    public UnicodeWhitespaceTokenizer(AttributeFactory factory) : base(factory)
    {
    }

    /// <summary>
    /// Construct a new UnicodeWhitespaceTokenizer using a given {@link
    /// org.apache.lucene.util.AttributeFactory}.
    /// </summary>
    /// <param name = "factory">the attribute factory to use for this {@link Tokenizer}</param>
    /// <param name = "maxTokenLen">maximum token length the tokenizer will emit. Must be greater than 0 and
    ///     less than MAX_TOKEN_LENGTH_LIMIT (1024*1024)</param>
    /// <exception cref = "IllegalArgumentException">if maxTokenLen is invalid.</exception>
    public UnicodeWhitespaceTokenizer(AttributeFactory factory, int maxTokenLen) : base(factory, maxTokenLen)
    {
    }

    /// <summary>
    /// Collects only characters which do not satisfy Unicode's WHITESPACE property.
    /// </summary>
    protected override bool IsTokenChar(int c)
    {
        return !UnicodeProps.WHITESPACE[c];
    }
}
