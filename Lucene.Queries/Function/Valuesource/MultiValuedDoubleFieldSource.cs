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
public class MultiValuedDoubleFieldSource : DoubleFieldSource
{
    protected readonly SortedNumericSelector.Type selector;
    private readonly double? missingValue;
    public MultiValuedDoubleFieldSource(string field, SortedNumericSelector.Type selector) : this(field, selector, null)
    {
    }

    public MultiValuedDoubleFieldSource(string field, SortedNumericSelector.Type selector, double? missingValue) : base(field)
    {
        this.selector = selector;
        this.missingValue = missingValue;
        Objects.RequireNonNull(field, "Field is required to create a MultiValuedDoubleFieldSource");
        Objects.RequireNonNull(selector, "SortedNumericSelector is required to create a MultiValuedDoubleFieldSource");
    }

    public override SortField GetSortField(bool reverse)
    {
        return new SortedNumericSortField(field, SortField.Type.DOUBLE, reverse, selector, missingValue);
    }

    public override string Description()
    {
        return "double(" + field + ',' + selector.Name() + ')';
    }

    protected override NumericDocValues GetNumericDocValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        SortedNumericDocValues sortedDv = DocValues.GetSortedNumeric(readerContext.Reader(), field);
        return SortedNumericSelector.Wrap(sortedDv, selector, SortField.Type.DOUBLE);
    }

    public override bool Equals(object o)
    {
        if (o.GetType() != typeof(MultiValuedDoubleFieldSource))
            return false;
        MultiValuedDoubleFieldSource other = (MultiValuedDoubleFieldSource)(o);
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