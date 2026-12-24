namespace Lucene.Queries.Function.ValueSources;

public class MinFloatFunction : MultiFloatFunction
{
    public MinFloatFunction(ValueSource[] sources) : base(sources)
    {
    }

    protected override string Name()
    {
        return "min";
    }

    protected override float Func(int doc, FunctionValues[] valsArr)
    {
        bool noneFound = true;
        float val = float.PositiveInfinity;
        foreach (FunctionValues vals in valsArr)
        {
            if (vals.Exists(doc))
            {
                noneFound = false;
                val = Math.Min(vals.FloatVal(doc), val);
            }
        }

        if (noneFound)
        {
            return 0.0F;
        }

        return val;
    }

    /// <summary>
    /// True if <em>any</em> of the specified <code>values</code> {@link FunctionValues#exists} for the
    /// specified doc, else false.
    /// </summary>
    /// <remarks>@seeMultiFunction#anyExists</remarks>
    protected override bool Exists(int doc, FunctionValues[] valsArr)
    {
        return MultiFunction.AnyExists(doc, valsArr);
    }
}
