using Lucene.Index;
using Lucene.Search;
using static Lucene.Search.SortedNumericSelector;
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
public class MultiValuedFloatFieldSource : FloatFieldSource
{
    protected readonly SortedNumericSelector.Type selector;
    private readonly float? missingValue;
    public MultiValuedFloatFieldSource(string field, SortedNumericSelector.Type selector) : this(field, selector, null)
    {
    }

    public MultiValuedFloatFieldSource(string field, SortedNumericSelector.Type selector, float? missingValue) : base(field)
    {
        this.selector = selector;
        this.missingValue = missingValue;
        Objects.RequireNonNull(field, "Field is required to create a MultiValuedFloatFieldSource");
        Objects.RequireNonNull(selector, "SortedNumericSelector is required to create a MultiValuedFloatFieldSource");
    }

    public override SortField GetSortField(bool reverse)
    {
        return new SortedNumericSortField(field, SortField.Type.FLOAT, reverse, selector, missingValue);
    }

    public override string Description()
    {
        return "float(" + field + ',' + selector.Name() + ')';
    }

    protected override NumericDocValues GetNumericDocValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        SortedNumericDocValues sortedDv = DocValues.GetSortedNumeric(readerContext.Reader(), field);
        return SortedNumericSelector.Wrap(sortedDv, selector, SortField.Type.FLOAT);
    }

    public override bool Equals(object o)
    {
        if (o.GetType() != typeof(MultiValuedFloatFieldSource))
            return false;
        MultiValuedFloatFieldSource other = (MultiValuedFloatFieldSource)(o);
        if (this.selector != other.selector)
            return false;
        return this.field.Equals(other.field);
    }

    public override int GetHashCode()
    {
        int h = base.GetHashCode();
        h += selector.GetHashCode();
        return h;
    }
}