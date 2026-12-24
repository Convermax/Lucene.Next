namespace Lucene.Queries.Function.ValueSources;

public class DivFloatFunction : DualFloatFunction
{
    /// <summary>
    /// </summary>
    /// <param name = "a">the numerator.</param>
    /// <param name = "b">the denominator.</param>
    public DivFloatFunction(ValueSource a, ValueSource b) : base(a, b)
    {
    }

    protected override string Name()
    {
        return "div";
    }

    protected override float Func(int doc, FunctionValues aVals, FunctionValues bVals)
    {
        return aVals.FloatVal(doc) / bVals.FloatVal(doc);
    }
}
