using Lucene.Index;
using Lucene.Queries.Function.DocValues;
using Lucene.Util;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// Pass a the field value through as a String, no matter the type // Q: doesn't this mean it's a
/// "string"?
/// </summary>
public class LiteralValueSource : ValueSource
{
    protected readonly string @string;
    protected readonly BytesRef bytesRef;
    public LiteralValueSource(string @string)
    {
        this.@string = @string;
        this.bytesRef = new BytesRef(@string);
    }

    /// <summary>
    /// returns the literal value
    /// </summary>
    public virtual string GetValue()
    {
        return @string;
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        return new AnonymousStrDocValues(this, this);
    }

    private sealed class AnonymousStrDocValues : StrDocValues
    {
        public override string StrVal(int doc)
        {
            return this.pclass.@string;
        }

        public override bool BytesVal(int doc, BytesRefBuilder target)
        {
            target.CopyBytes(this.pclass.bytesRef);
            return true;
        }

        public override string ToString(int doc)
        {
            return this.pclass.@string;
        }

        private readonly LiteralValueSource pclass;
        public AnonymousStrDocValues(ValueSource vs, LiteralValueSource pclass) : base(vs)
        {
            this.pclass = pclass;
        }
    }

    public override string Description()
    {
        return "literal(" + @string + ")";
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (!(o is LiteralValueSource that))
            return false;
        return @string.Equals(that.@string);
    }

    public static readonly int hash = typeof(LiteralValueSource).GetHashCode();
    public override int GetHashCode()
    {
        return hash + @string.GetHashCode();
    }
}
