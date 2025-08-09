using Lucene.Index;
using Lucene.Queries.Function;
using Lucene.Queries.Function.Docvalues;
using Lucene.Search;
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
public class SortedSetFieldSource : FieldCacheSource
{
    protected readonly SortedSetSelector.Type selector;
    public SortedSetFieldSource(string field) : this(field, SortedSetSelector.Type.MIN)
    {
    }

    public SortedSetFieldSource(string field, SortedSetSelector.Type selector) : base(field)
    {
        this.selector = selector;
    }

    public override SortField GetSortField(bool reverse)
    {
        return new SortedSetSortField(this.field, reverse, this.selector);
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        SortedSetDocValues sortedSet = DocValues.GetSortedSet(readerContext.Reader(), field);
        SortedDocValues view = SortedSetSelector.Wrap(sortedSet, selector);
        return new AnonymousDocTermsIndexDocValues(this, view);
    }

    private sealed class AnonymousDocTermsIndexDocValues : DocTermsIndexDocValues
    {
        public AnonymousDocTermsIndexDocValues(ValueSource vs, SortedDocValues termsIndex) : base(vs, termsIndex)
        {
        }

        protected override string ToTerm(string readableValue)
        {
            return readableValue;
        }

        public override object ObjectVal(int doc)
        {
            return StrVal(doc);
        }
    }

    public override string Description()
    {
        return "sortedset(" + field + ",selector=" + selector + ')';
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = base.GetHashCode();
        result = prime * result + ((selector == null) ? 0 : selector.GetHashCode());
        return result;
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (!base.Equals(obj))
            return false;
        if (GetType() != obj.GetType())
            return false;
        SortedSetFieldSource other = (SortedSetFieldSource)(obj);
        if (selector != other.selector)
            return false;
        return true;
    }
}