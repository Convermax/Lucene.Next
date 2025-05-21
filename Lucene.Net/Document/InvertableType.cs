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

namespace Org.Apache.Lucene.Document;
public enum InvertableType
{
    /// <summary>
    /// The field should be treated as a single value whose binary content is returned by {@link
    /// IndexableField#binaryValue()}. The term frequency is assumed to be one. If you need to index
    /// multiple values, you should pass multiple {@link IndexableField} instances to the {@link
    /// IndexWriter}. If the same value is provided multiple times, the term frequency will be equal to
    /// the number of times that this value occurred in the same document.
    /// </summary>
    BINARY,
    /// <summary>
    /// The field should be inverted through its {@link
    /// IndexableField#tokenStream(org.apache.lucene.analysis.Analyzer,
    /// org.apache.lucene.analysis.TokenStream)}.
    /// </summary>
    TOKEN_STREAM
}