namespace Lucene.Search.Similarities;

public abstract class Independence
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    public Independence()
    {
    }

    /// <summary>
    /// Computes distance from independence
    /// </summary>
    /// <param name = "freq">actual term frequency</param>
    /// <param name = "expected">expected term frequency</param>
    public abstract double Score(double freq, double expected);
    // subclasses must provide a name
    public abstract override string ToString();
}
