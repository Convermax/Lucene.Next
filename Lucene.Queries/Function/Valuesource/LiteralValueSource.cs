using Lucene.Index;
using Lucene.Queries.Function;
using Lucene.Queries.Function.Docvalues;
using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Queries.Function.Valuesource;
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

    public override FunctionValues GetValues(Dictionary<object, object> context, LeafReaderContext readerContext)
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

        private readonly Lucene.Queries.Function.ValueSource vs;
        private readonly LiteralValueSource pclass;
        public AnonymousStrDocValues(Lucene.Queries.Function.ValueSource vs, LiteralValueSource pclass) : base(vs)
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
        if (!(o is LiteralValueSource))
            return false;
        LiteralValueSource that = (LiteralValueSource)(o);
        return @string.Equals(that.@string);
    }

    public static readonly int hash = typeof(LiteralValueSource).GetHashCode();
    public override int GetHashCode()
    {
        return hash + @string.GetHashCode();
    }
}