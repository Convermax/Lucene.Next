using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Search;
internal sealed class DisjunctionMatchesIterator : MatchesIterator
{
    /// <summary>
    /// Create a {@link DisjunctionMatchesIterator} over a list of terms
    /// 
    /// <p>Only terms that have at least one match in the given document will be included
    /// </summary>
    internal static MatchesIterator FromTerms(LeafReaderContext context, int doc, Query query, string field, IList<Term> terms)
    {
        Objects.RequireNonNull(field);
        foreach (Term term in terms)
        {
            if (Objects.Equals(field, term.Field()) == false)
            {
                throw new ArgumentException("Tried to generate iterator from terms in multiple fields: expected [" + field + "] but got [" + term.Field() + "]");
            }
        }

        return FromTermsEnum(context, doc, query, field, AsBytesRefIterator(terms));
    }

    private static BytesRefIterator AsBytesRefIterator(IList<Term> terms)
    {
        return new AnonymousBytesRefIterator(terms);
    }

    private sealed class AnonymousBytesRefIterator : BytesRefIterator
    {
        internal int i = 0;
        public BytesRef Next()
        {
            if (i >= terms.Count)
                return null;
            return terms[i++].Bytes();
        }

        private readonly IList<Term> terms;
        public AnonymousBytesRefIterator(IList<Term> terms)
        {
            this.terms = terms;
        }
    }

    /// <summary>
    /// Create a {@link DisjunctionMatchesIterator} over a list of terms extracted from a {@link
    /// BytesRefIterator}
    /// 
    /// <p>Only terms that have at least one match in the given document will be included
    /// </summary>
    internal static MatchesIterator FromTermsEnum(LeafReaderContext context, int doc, Query query, string field, BytesRefIterator terms)
    {
        Objects.RequireNonNull(field);
        Terms t = Terms.GetTerms(context.Reader(), field);
        Org.Apache.Lucene.Index.TermsEnum te = t.GetEnumerator();
        PostingsEnum reuse = null;
        for (BytesRef term = terms.Next(); term != null; term = terms.Next())
        {
            if (te.SeekExact(term))
            {
                PostingsEnum pe = te.Postings(reuse, PostingsEnum.OFFSETS);
                if (pe.Advance(doc) == doc)
                {
                    return new TermsEnumDisjunctionMatchesIterator(new TermMatchesIterator(query, pe), terms, te, doc, query);
                }
                else
                {
                    reuse = pe;
                }
            }
        }

        return null;
    }

    // MatchesIterator over a set of terms that only loads the first matching term at construction,
    // waiting until the iterator is actually used before it loads all other matching terms.
    private class TermsEnumDisjunctionMatchesIterator : MatchesIterator
    {
        private readonly MatchesIterator first;
        private readonly BytesRefIterator terms;
        private readonly Org.Apache.Lucene.Index.TermsEnum te;
        private readonly int doc;
        private readonly Query query;
        private MatchesIterator it = null;
        internal TermsEnumDisjunctionMatchesIterator(MatchesIterator first, BytesRefIterator terms, Org.Apache.Lucene.Index.TermsEnum te, int doc, Query query)
        {
            this.first = first;
            this.terms = terms;
            this.te = te;
            this.doc = doc;
            this.query = query;
        }

        private void Init()
        {
            IList<MatchesIterator> mis = new List();
            mis.Add(first);
            PostingsEnum reuse = null;
            for (BytesRef term = terms.Next(); term != null; term = terms.Next())
            {
                if (te.SeekExact(term))
                {
                    PostingsEnum pe = te.Postings(reuse, PostingsEnum.OFFSETS);
                    if (pe.Advance(doc) == doc)
                    {
                        mis.Add(new TermMatchesIterator(query, pe));
                        reuse = null;
                    }
                    else
                    {
                        reuse = pe;
                    }
                }
            }

            it = FromSubIterators(mis);
        }

        public virtual bool Next()
        {
            if (it == null)
            {
                Init();
            }

            if (!(it != null))
                Debug.Fail("it!=null");
            return it.Next();
        }

        public virtual int StartPosition()
        {
            return it.StartPosition();
        }

        public virtual int EndPosition()
        {
            return it.EndPosition();
        }

        public virtual int StartOffset()
        {
            return it.StartOffset();
        }

        public virtual int EndOffset()
        {
            return it.EndOffset();
        }

        public virtual MatchesIterator GetSubMatches()
        {
            return it.GetSubMatches();
        }

        public virtual Query GetQuery()
        {
            return it.GetQuery();
        }
    }

    internal static MatchesIterator FromSubIterators(IList<MatchesIterator> mis)
    {
        if (mis.Count == 0)
            return null;
        if (mis.Count == 1)
            return mis[0];
        return new DisjunctionMatchesIterator(mis);
    }

    private readonly PriorityQueue<MatchesIterator> queue;
    private bool started = false;
    private DisjunctionMatchesIterator(IList<MatchesIterator> matches)
    {
        queue = new AnonymousPriorityQueue(matches.Count);
        foreach (MatchesIterator mi in matches)
        {
            if (mi.Next())
            {
                queue.Add(mi);
            }
        }
    }

    private sealed class AnonymousPriorityQueue : PriorityQueue<MatchesIterator>
    {
        protected override bool LessThan(MatchesIterator a, MatchesIterator b)
        {
            if (a.StartPosition() == -1 && b.StartPosition() == -1)
            {
                try
                {
                    return a.StartOffset() < b.StartOffset() || (a.StartOffset() == b.StartOffset() && a.EndOffset() < b.EndOffset()) || (a.StartOffset() == b.StartOffset() && a.EndOffset() == b.EndOffset());
                }
                catch (System.IO.IOException e)
                {
                    throw new ArgumentException("Failed to retrieve term offset", e);
                }
            }

            return a.StartPosition() < b.StartPosition() || (a.StartPosition() == b.StartPosition() && a.EndPosition() < b.EndPosition()) || (a.StartPosition() == b.StartPosition() && a.EndPosition() == b.EndPosition());
        }
    }

    public bool Next()
    {
        if (started == false)
        {
            started = true;
            return queue.Count() > 0;
        }

        if (queue.Top().Next() == false)
        {
            queue.Pop();
        }

        if (queue.Count() > 0)
        {
            queue.UpdateTop();
            return true;
        }

        return false;
    }

    public int StartPosition()
    {
        return queue.Top().StartPosition();
    }

    public int EndPosition()
    {
        return queue.Top().EndPosition();
    }

    public int StartOffset()
    {
        return queue.Top().StartOffset();
    }

    public int EndOffset()
    {
        return queue.Top().EndOffset();
    }

    public MatchesIterator GetSubMatches()
    {
        return queue.Top().GetSubMatches();
    }

    public Query GetQuery()
    {
        return queue.Top().GetQuery();
    }
}
