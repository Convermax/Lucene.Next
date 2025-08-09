using Lucene.Index;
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

namespace Lucene.Queries.Spans;
public abstract class SpanContainQuery : SpanQuery, ICloneable
{
    internal SpanQuery big;
    internal SpanQuery little;
    internal SpanContainQuery(SpanQuery big, SpanQuery little)
    {
        this.big = Objects.RequireNonNull(big);
        this.little = Objects.RequireNonNull(little);
        Objects.RequireNonNull(big.GetField());
        Objects.RequireNonNull(little.GetField());
        if (!big.GetField().Equals(little.GetField()))
        {
            throw new ArgumentException("big and little not same field");
        }
    }

    public override string GetField()
    {
        return big.GetField();
    }

    public virtual SpanQuery GetBig()
    {
        return big;
    }

    public virtual SpanQuery GetLittle()
    {
        return little;
    }

    public abstract class SpanContainWeight : SpanWeight
    {
        internal readonly SpanWeight bigWeight;
        internal readonly SpanWeight littleWeight;
        private readonly SpanContainQuery pclass;

        public SpanContainWeight(SpanContainQuery pclass, IndexSearcher searcher, IDictionary<Term, TermStates> terms, SpanWeight bigWeight, SpanWeight littleWeight, float boost) : base(pclass, searcher, terms, boost)
        {
            this.bigWeight = bigWeight;
            this.littleWeight = littleWeight;
            this.pclass = pclass;
        }

        internal virtual List<Spans> PrepareConjunction(LeafReaderContext context, Postings postings)
        {
            Spans bigSpans = bigWeight.GetSpans(context, postings);
            if (bigSpans == null)
            {
                return null;
            }

            Spans littleSpans = littleWeight.GetSpans(context, postings);
            if (littleSpans == null)
            {
                return null;
            }

            List<Spans> bigAndLittle = new List<Spans>();
            bigAndLittle.Add(bigSpans);
            bigAndLittle.Add(littleSpans);
            return bigAndLittle;
        }

        public override void ExtractTermStates(IDictionary<Term, TermStates> contexts)
        {
            bigWeight.ExtractTermStates(contexts);
            littleWeight.ExtractTermStates(contexts);
        }
    }

    internal virtual string ToString(string field, string name)
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append(name);
        buffer.Append("(");
        buffer.Append(big.ToString(field));
        buffer.Append(", ");
        buffer.Append(little.ToString(field));
        buffer.Append(")");
        return buffer.ToString();
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        SpanQuery rewrittenBig = (SpanQuery)(big.Rewrite(indexSearcher));
        SpanQuery rewrittenLittle = (SpanQuery)(little.Rewrite(indexSearcher));
        if (big != rewrittenBig || little != rewrittenLittle)
        {
            try
            {
                SpanContainQuery clone = (SpanContainQuery)(base.MemberwiseClone());
                clone.big = rewrittenBig;
                clone.little = rewrittenLittle;
                return clone;
            }
            catch (CloneNotSupportedException e)
            {
                throw new InvalidOperationException(nameof(CloneNotSupportedException), e);
            }
        }

        return base.Rewrite(indexSearcher);
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(GetField()))
        {
            QueryVisitor v = visitor.GetSubVisitor(BooleanClause.Occur.MUST, this);
            big.Visit(v);
            little.Visit(v);
        }
    }

    public override bool Equals(object other)
    {
        return SameClassAs(other) && EqualsTo(GetType().Cast<SpanContainQuery>(other));
    }

    private bool EqualsTo(SpanContainQuery other)
    {
        return big.Equals(other.big) && little.Equals(other.little);
    }

    public override int GetHashCode()
    {
        int h = Integer.RotateLeft(ClassHash(), 1);
        h ^= big.GetHashCode();
        h = Integer.RotateLeft(h, 1);
        h ^= little.GetHashCode();
        return h;
    }

    public abstract object Clone();
}