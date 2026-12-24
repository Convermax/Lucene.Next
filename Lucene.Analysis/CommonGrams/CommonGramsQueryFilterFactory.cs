namespace Lucene.Analysis.CommonGrams;

public class CommonGramsQueryFilterFactory : CommonGramsFilterFactory
{
    public new static readonly string NAME = "commonGramsQuery";
    /// <summary>
    /// Creates a new CommonGramsQueryFilterFactory
    /// </summary>
    public CommonGramsQueryFilterFactory(Dictionary<string, string> args) : base(args)
    {
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public CommonGramsQueryFilterFactory()
    {
        throw DefaultCtorException();
    }

    /// <summary>
    /// Create a CommonGramsFilter and wrap it with a CommonGramsQueryFilter
    /// </summary>
    public override TokenFilter Create(TokenStream input)
    {
        CommonGramsFilter commonGrams = (CommonGramsFilter)(base.Create(input));
        return new CommonGramsQueryFilter(commonGrams);
    }
}
