using Lucene.Index;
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

namespace Lucene.Analysis.Tokenattributes;
public interface TermFrequencyAttribute : Lucene.Util.Attribute
{
    /// <summary>
    /// Set the custom term frequency of the current term within one document.
    /// </summary>
    void SetTermFrequency(int termFrequency);
    /// <summary>
    /// Returns the custom term frequency.
    /// </summary>
    int GetTermFrequency();
}