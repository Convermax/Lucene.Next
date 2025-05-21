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
public abstract class BaseTermsEnum : Org.Apache.Lucene.Index.TermsEnum
{
    private AttributeSource atts = null;
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected BaseTermsEnum() : base()
    {
    }

    public override TermState TermState()
    {
        return new AnonymousTermState();
    }

    private sealed class AnonymousTermState : TermState
    {
        public override void CopyFrom(TermState other)
        {
            throw new NotSupportedException();
        }
    }

    public override bool SeekExact(BytesRef text)
    {
        return SeekCeil(text) == SeekStatus.FOUND;
    }

    public override IOBooleanSupplier PrepareSeekExact(BytesRef text)
    {
        return (() => SeekExact(text));
    }

    public override void SeekExact(BytesRef term, TermState state)
    {
        if (!SeekExact(term))
        {
            throw new ArgumentException("term=" + term + " does not exist");
        }
    }

    public override AttributeSource Attributes()
    {
        if (atts == null)
        {
            atts = new AttributeSource();
        }

        return atts;
    }
}