namespace Lucene.Analysis.MinHash;

/// <summary>
/// <see cref="Lucene.Analysis.TokenFilterFactory"/> for <see cref="MinHashFilter"/>.
/// </summary>
/// <remarks>
/// <para>Since: 6.2.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class MinHashFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "minHash";
    private readonly int hashCount;
    private readonly int bucketCount;
    private readonly int hashSetSize;
    private readonly bool withRotation;
    /// <summary>
    /// Create a <see cref="Lucene.Analysis.MinHash.MinHashFilterFactory"/>.
    /// </summary>
    public MinHashFilterFactory(Dictionary<string, string> args) : base(args)
    {
        hashCount = GetInt(args, "hashCount", MinHashFilter.DEFAULT_HASH_COUNT);
        bucketCount = GetInt(args, "bucketCount", MinHashFilter.DEFAULT_BUCKET_COUNT);
        hashSetSize = GetInt(args, "hashSetSize", MinHashFilter.DEFAULT_HASH_SET_SIZE);
        withRotation = GetBoolean(args, "withRotation", bucketCount > 1);
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public MinHashFilterFactory()
    {
        throw DefaultCtorException();
    }

    /*
     * (non-Javadoc)
     *
     * @see org.apache.lucene.analysis.TokenFilterFactory#create(org.apache.lucene.analysis.TokenStream)
     */
    public override TokenStream Create(TokenStream input)
    {
        return new MinHashFilter(input, hashCount, bucketCount, hashSetSize, withRotation);
    }
}
