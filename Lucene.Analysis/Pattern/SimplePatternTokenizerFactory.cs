using J2N;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Analysis.Pattern;

public class SimplePatternTokenizerFactory : TokenizerFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "simplePattern";
    public static readonly string PATTERN = "pattern";
    private readonly Lucene.Util.Automaton.Automaton automaton;
    /// <summary>
    /// Creates a new SimplePatternTokenizerFactory
    /// </summary>
    public SimplePatternTokenizerFactory(Dictionary<string, string> args) : base(args)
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
    public SimplePatternTokenizerFactory()
    {
        throw DefaultCtorException();
    }

    public override SimplePatternTokenizer Create(AttributeFactory factory)
    {
        return new SimplePatternTokenizer(factory, automaton);
    }
}
