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
public sealed class SingleTermsEnum : FilteredTermsEnum
{
    private readonly BytesRef singleRef;
    /// <summary>
    /// Creates a new <code>SingleTermsEnum</code>.
    /// 
    /// <p>After calling the constructor the enumeration is already pointing to the term, if it exists.
    /// </summary>
    public SingleTermsEnum(Org.Apache.Lucene.Index.TermsEnum tenum, BytesRef termText) : base(tenum)
    {
        singleRef = termText;
        SetInitialSeekTerm(termText);
    }

    protected override AcceptStatus Accept(BytesRef term)
    {
        return term.Equals(singleRef) ? AcceptStatus.YES : AcceptStatus.END;
    }
}