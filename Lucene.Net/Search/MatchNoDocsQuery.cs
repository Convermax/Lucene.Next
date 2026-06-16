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
public class MatchNoDocsQuery : Query
{
    private readonly string reason;
    /// <summary>
    /// A singleton instance with a blank reason
    /// </summary>
    /// <remarks>@see#MatchNoDocsQuery(String)</remarks>
    public static readonly MatchNoDocsQuery INSTANCE = new MatchNoDocsQuery();
    /// <summary>
    /// Default constructor
    /// </summary>
    /// <remarks>@deprecatedUse either {@link MatchAllDocsQuery#INSTANCE} or {@link #MatchNoDocsQuery(String)}</remarks>
    public MatchNoDocsQuery() : this("")
    {
    }

    /// <summary>
    /// Provides a reason explaining why this query was used.
    /// 
    /// <p>NOTE: All instances of this class are equal, even if they were constructed with distinct
    /// reasons.
    /// </summary>
    public MatchNoDocsQuery(string reason)
    {
        this.reason = reason;
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return new AnonymousWeight(this, this);
    }

    private sealed class AnonymousWeight : Weight
    {
        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            return Explanation.NoMatch(this.pclass.reason);
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            return null;
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }

        public override int Count(LeafReaderContext context)
        {
            return 0;
        }

        private readonly Lucene.Search.Query query;
        private readonly MatchNoDocsQuery pclass;
        public AnonymousWeight(Lucene.Search.Query query, MatchNoDocsQuery pclass) : base(query)
        {
            this.pclass = pclass;
        }
    }

    public override void Visit(QueryVisitor visitor)
    {
        visitor.VisitLeaf(this);
    }

    public override string ToString(string field)
    {
        return "MatchNoDocsQuery(\"" + reason + "\")";
    }

    public override bool Equals(object o)
    {
        return SameClassAs(o);
    }

    public override int GetHashCode()
    {
        return ClassHash();
    }
}