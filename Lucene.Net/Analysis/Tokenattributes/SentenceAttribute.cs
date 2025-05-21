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

namespace Org.Apache.Lucene.Analysis.Tokenattributes;
public interface SentenceAttribute : Org.Apache.Lucene.Util.Attribute
{
    /// <summary>
    /// Get the sentence index for the current token
    /// </summary>
    /// <returns>The index of the sentence</returns>
    /// <remarks>@see#getSentenceIndex()</remarks>
    int GetSentenceIndex();
    /// <summary>
    /// Set the sentence of the current token
    /// </summary>
    /// <remarks>@see#setSentenceIndex(int sentenceIndex)</remarks>
    void SetSentenceIndex(int sentenceIndex);
}