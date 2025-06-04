using Lucene.Index;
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

namespace Lucene.Search;
public abstract class FilterWeight : Weight
{
    protected readonly Weight @in;
    /// <summary>
    /// Default constructor.
    /// </summary>
    protected FilterWeight(Weight weight) : this(weight.GetQuery(), weight)
    {
    }

    /// <summary>
    /// Alternative constructor. Use this variant only if the <code>weight</code> was not obtained via
    /// the {@link Query#createWeight(IndexSearcher, ScoreMode, float)} method of the <code>query
    /// </code> object.
    /// </summary>
    protected FilterWeight(Query query, Weight weight) : base(query)
    {
        this.@in = weight;
    }

    public override bool IsCacheable(LeafReaderContext ctx)
    {
        return @in.IsCacheable(ctx);
    }

    public override Explanation Explain(LeafReaderContext context, int doc)
    {
        return @in.Explain(context, doc);
    }

    public override Matches Matches(LeafReaderContext context, int doc)
    {
        return @in.Matches(context, doc);
    }

    public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
    {
        return @in.ScorerSupplier(context);
    }

    public override int Count(LeafReaderContext context)
    {
        return @in.Count(context);
    }
}