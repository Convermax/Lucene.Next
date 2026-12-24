namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// <c>SumFloatFunction</c> returns the sum of its components.
/// </summary>
public class SumFloatFunction : MultiFloatFunction
{
    public SumFloatFunction(ValueSource[] sources) : base(sources)
    {
    }

    protected override string Name()
    {
        return "sum";
    }

    protected override float Func(int doc, FunctionValues[] valsArr)
    {
        float val = 0.0F;
        foreach (FunctionValues vals in valsArr)
        {
            val += vals.FloatVal(doc);
        }

        return val;
    }
}
