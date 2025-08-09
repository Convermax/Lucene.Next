using Lucene.Queries.Function;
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
public abstract class SingleFunction : ValueSource
{
    protected readonly ValueSource source;
    public SingleFunction(ValueSource source)
    {
        this.source = source;
    }

    protected abstract string Name();
    public override string Description()
    {
        return Name() + '(' + source.Description() + ')';
    }

    public override int GetHashCode()
    {
        return source.GetHashCode() + Name().GetHashCode();
    }

    public override bool Equals(object o)
    {
        if (this.GetType() != o.GetType())
            return false;
        SingleFunction other = (SingleFunction)(o);
        return this.Name().Equals(other.Name()) && this.source.Equals(other.source);
    }

    public override void CreateWeight(IDictionary<object, object> context, IndexSearcher searcher)
    {
        source.CreateWeight(context, searcher);
    }
}