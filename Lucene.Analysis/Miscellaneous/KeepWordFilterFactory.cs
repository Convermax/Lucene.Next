using Lucene.Analysis.En;

namespace Lucene.Analysis.Miscellaneous;

public class KeepWordFilterFactory : AbstractWordsFileFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "keepWord";
    /// <summary>
    /// Creates a new KeepWordFilterFactory
    /// </summary>
    public KeepWordFilterFactory(Dictionary<string, string> args) : base(args)
    {
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public KeepWordFilterFactory()
    {
        throw DefaultCtorException();
    }

    protected override CharArraySet CreateDefaultWords()
    {
        return null;
    }

    public override TokenStream Create(TokenStream input)
    {
        // if the set is null, it means it was empty
        if (GetWords() == null)
        {
            return input;
        }
        else
        {
            TokenStream filter = new KeepWordFilter(input, GetWords());
            return filter;
        }
    }
}
