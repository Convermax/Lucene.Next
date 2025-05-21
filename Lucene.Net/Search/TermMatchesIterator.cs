using Org.Apache.Lucene.Index;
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
internal class TermMatchesIterator : MatchesIterator
{
    private int upto;
    private int pos;
    private readonly PostingsEnum pe;
    private readonly Query query;
    /// <summary>
    /// Create a new {@link TermMatchesIterator} for the given term and postings list
    /// </summary>
    internal TermMatchesIterator(Query query, PostingsEnum pe)
    {
        this.pe = pe;
        this.query = query;
        this.upto = pe.Freq();
    }

    public virtual bool Next()
    {
        if (upto-- > 0)
        {
            pos = pe.NextPosition();
            return true;
        }

        return false;
    }

    public virtual int StartPosition()
    {
        return pos;
    }

    public virtual int EndPosition()
    {
        return pos;
    }

    public virtual int StartOffset()
    {
        return pe.StartOffset();
    }

    public virtual int EndOffset()
    {
        return pe.EndOffset();
    }

    public virtual MatchesIterator GetSubMatches()
    {
        return null;
    }

    public virtual Query GetQuery()
    {
        return query;
    }
}