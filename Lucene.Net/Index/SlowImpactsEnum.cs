using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Index;
public sealed class SlowImpactsEnum : ImpactsEnum
{
    private static readonly Impacts DUMMY_IMPACTS = new AnonymousImpacts();
    private sealed class AnonymousImpacts : Impacts
    {
        private readonly IList<Org.Apache.Lucene.Index.Impact> impacts = Collections.SingletonList(new Org.Apache.Lucene.Index.Impact(int.MaxValue, 1L));
        public override int NumLevels()
        {
            return 1;
        }

        public override int GetDocIdUpTo(int level)
        {
            return DocIdSetIterator.NO_MORE_DOCS;
        }

        public override IList<Org.Apache.Lucene.Index.Impact> GetImpacts(int level)
        {
            return impacts;
        }
    }

    private readonly PostingsEnum @delegate;
    /// <summary>
    /// Wrap the given {@link PostingsEnum}.
    /// </summary>
    public SlowImpactsEnum(PostingsEnum @delegate)
    {
        this.@delegate = @delegate;
    }

    public override int NextDoc()
    {
        return @delegate.NextDoc();
    }

    public override int DocID()
    {
        return @delegate.DocID();
    }

    public override long Cost()
    {
        return @delegate.Cost();
    }

    public override int Advance(int target)
    {
        return @delegate.Advance(target);
    }

    public override int StartOffset()
    {
        return @delegate.StartOffset();
    }

    public override int NextPosition()
    {
        return @delegate.NextPosition();
    }

    public override BytesRef GetPayload()
    {
        return @delegate.GetPayload();
    }

    public override int Freq()
    {
        return @delegate.Freq();
    }

    public override int EndOffset()
    {
        return @delegate.EndOffset();
    }

    public override void AdvanceShallow(int target)
    {
    }

    public override Impacts GetImpacts()
    {
        return DUMMY_IMPACTS;
    }
}