using Lucene.Index;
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
public class MaxDocValueSource : ValueSource
{
    public virtual string Name()
    {
        return "maxdoc";
    }

    public override string Description()
    {
        return Name() + "()";
    }

    public override void CreateWeight(IDictionary<object, object> context, IndexSearcher searcher)
    {
        context.Put("searcher", searcher);
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        IndexSearcher searcher = (IndexSearcher)(context["searcher"]);
        return new DocFreqValueSource.ConstIntDocValues(searcher.GetIndexReader().MaxDoc(), this);
    }

    public override bool Equals(object o)
    {
        return this.GetType() == o.GetType();
    }

    public override int GetHashCode()
    {
        return this.GetType().GetHashCode();
    }
}