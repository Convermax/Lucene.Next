using J2N;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Analysis.Pattern;

public class SimplePatternSplitTokenizerFactory : TokenizerFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "simplePatternSplit";
    public static readonly string PATTERN = "pattern";
    private readonly Lucene.Util.Automaton.Automaton automaton;
    /// <summary>
    /// Creates a new SimpleSplitPatternTokenizerFactory
    /// </summary>
    public SimplePatternSplitTokenizerFactory(Dictionary<string, string> args) : base(args)
    {
        automaton = new RegExp(Require(args, PATTERN)).ToAutomaton();
        if (args.IsEmpty() == false)
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public SimplePatternSplitTokenizerFactory()
    {
        throw DefaultCtorException();
    }

    public override SimplePatternSplitTokenizer Create(AttributeFactory factory)
    {
        return new SimplePatternSplitTokenizer(factory, automaton);
    }
}
