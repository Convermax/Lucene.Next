namespace Lucene.Queries.Function.Valuesource;

public class ProductFloatFunction : MultiFloatFunction
{
    public ProductFloatFunction(ValueSource[] sources) : base(sources)
    {
    }

    protected override string Name()
    {
        return "product";
    }

    protected override float Func(int doc, FunctionValues[] valsArr)
    {
        float val = 1.0F;
        foreach (FunctionValues vals in valsArr)
        {
            val *= vals.FloatVal(doc);
        }

        return val;
    }
}
