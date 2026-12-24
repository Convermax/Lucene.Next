namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// <c>MaxFloatFunction</c> returns the max of its components.
/// </summary>
public class MaxFloatFunction : MultiFloatFunction
{
    public MaxFloatFunction(ValueSource[] sources) : base(sources)
    {
    }

    protected override string Name()
    {
        return "max";
    }

    protected override float Func(int doc, FunctionValues[] valsArr)
    {
        bool noneFound = true;
        float val = float.NegativeInfinity;
        foreach (FunctionValues vals in valsArr)
        {
            if (vals.Exists(doc))
            {
                noneFound = false;
                val = Math.Max(vals.FloatVal(doc), val);
            }
        }

        if (noneFound)
        {
            return 0.0F;
        }

        return val;
    }

    /// <summary>
    /// True if <i>any</i> of the specified <c>values</c> <see cref="Lucene.Queries.Function.FunctionValues.Exists"/> for the
    /// specified doc, else false.
    /// </summary>
    /// <seealso cref="MultiFunction.AnyExists(int, FunctionValues[])"/>
    protected override bool Exists(int doc, FunctionValues[] valsArr)
    {
        return MultiFunction.AnyExists(doc, valsArr);
    }
}
