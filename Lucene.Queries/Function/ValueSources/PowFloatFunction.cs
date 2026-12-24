namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// Function to raise the base "a" to the power "b"
/// </summary>
public class PowFloatFunction : DualFloatFunction
{
    /// <summary>
    /// </summary>
    /// <param name = "a">the base.</param>
    /// <param name = "b">the exponent.</param>
    public PowFloatFunction(ValueSource a, ValueSource b) : base(a, b)
    {
    }

    protected override string Name()
    {
        return "pow";
    }

    protected override float Func(int doc, FunctionValues aVals, FunctionValues bVals)
    {
        return (float)Math.Pow(aVals.FloatVal(doc), bVals.FloatVal(doc));
    }
}
