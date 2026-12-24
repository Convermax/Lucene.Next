using Lucene.Index;
using Lucene.Queries.Function.DocValues;
using Lucene.Search;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// Base class for comparison operators useful within an "if"/conditional.
/// </summary>
public abstract class ComparisonBoolFunction : BoolFunction
{
    private readonly ValueSource lhs;
    private readonly ValueSource rhs;
    private readonly string name;
    public ComparisonBoolFunction(ValueSource lhs, ValueSource rhs, string name)
    {
        this.lhs = lhs;
        this.rhs = rhs;
        this.name = name;
    }

    /// <summary>
    /// Perform the comparison, returning true or false
    /// </summary>
    public abstract bool Compare(int doc, FunctionValues lhs, FunctionValues rhs);
    /// <summary>
    /// Uniquely identify the operation (ie "gt", "lt" "gte", etc)
    /// </summary>
    public virtual string Name()
    {
        return this.name;
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        FunctionValues lhsVal = this.lhs.GetValues(context, readerContext);
        FunctionValues rhsVal = this.rhs.GetValues(context, readerContext);
        string compLabel = this.Name();
        return new AnonymousBoolDocValues(this, lhsVal, rhsVal, compLabel);
    }

    private sealed class AnonymousBoolDocValues : BoolDocValues
    {
        public override bool BoolVal(int doc)
        {
            return this.pclass.Compare(doc, lhsVal, rhsVal);
        }

        public override string ToString(int doc)
        {
            return compLabel + "(" + lhsVal.ToString(doc) + "," + rhsVal.ToString(doc) + ")";
        }

        public override bool Exists(int doc)
        {
            return lhsVal.Exists(doc) && rhsVal.Exists(doc);
        }

        private readonly FunctionValues lhsVal;
        private readonly FunctionValues rhsVal;
        private readonly string compLabel;
        private readonly ComparisonBoolFunction pclass;
        public AnonymousBoolDocValues(ComparisonBoolFunction pclass, FunctionValues lhsVal, FunctionValues rhsVal, string compLabel) : base(pclass)
        {
            this.lhsVal = lhsVal;
            this.rhsVal = rhsVal;
            this.compLabel = compLabel;
            this.pclass = pclass;
        }
    }

    public override bool Equals(object o)
    {
        if (this.GetType() != o.GetType())
            return false;
        ComparisonBoolFunction other = (ComparisonBoolFunction)o;
        return Name().Equals(other.Name()) && lhs.Equals(other.lhs) && rhs.Equals(other.rhs);
    }

    public override int GetHashCode()
    {
        int h = this.GetType().GetHashCode();
        h = h * 31 + this.Name().GetHashCode();
        h = h * 31 + lhs.GetHashCode();
        h = h * 31 + rhs.GetHashCode();
        return h;
    }

    public override string Description()
    {
        return Name() + "(" + lhs.Description() + "," + rhs.Description() + ")";
    }

    public override void CreateWeight(IDictionary<object, object> context, IndexSearcher searcher)
    {
        lhs.CreateWeight(context, searcher);
        rhs.CreateWeight(context, searcher);
    }
}
