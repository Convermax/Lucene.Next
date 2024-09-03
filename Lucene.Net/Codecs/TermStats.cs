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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Codecs;
public class TermStats
{
    /// <summary>
    /// How many documents have at least one occurrence of this term.
    /// </summary>
    public readonly int docFreq;
    /// <summary>
    /// Total number of times this term occurs across all documents in the field.
    /// </summary>
    public readonly long totalTermFreq;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public TermStats(int docFreq, long totalTermFreq)
    {
        this.docFreq = docFreq;
        this.totalTermFreq = totalTermFreq;
    }
}