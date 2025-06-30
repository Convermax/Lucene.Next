using Lucene.Util;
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

namespace Lucene.Misc;
public sealed class TermStats
{
    public BytesRef termtext;
    public string field;
    public int docFreq;
    public long totalTermFreq;
    internal TermStats(string field, BytesRef termtext, int df, long tf)
    {
        this.termtext = BytesRef.DeepCopyOf(termtext);
        this.field = field;
        this.docFreq = df;
        this.totalTermFreq = tf;
    }

    internal string GetTermText()
    {
        return termtext.Utf8ToString();
    }

    public override string ToString()
    {
        return ("TermStats: term=" + termtext.Utf8ToString() + " docFreq=" + docFreq + " totalTermFreq=" + totalTermFreq);
    }
}