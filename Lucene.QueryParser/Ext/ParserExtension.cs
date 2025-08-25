using Lucene.Queryparser.Classic;
using Lucene.Search;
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

namespace Lucene.Queryparser.Ext;
public abstract class ParserExtension
{
    /// <summary>
    /// Processes the given {@link ExtensionQuery} and returns a corresponding {@link Query} instance.
    /// Subclasses must either return a {@link Query} instance or raise a {@link ParseException}. This
    /// method must not return <code>null</code>.
    /// </summary>
    /// <param name = "query">the extension query</param>
    /// <returns>a new query instance</returns>
    /// <exception cref = "ParseException">if the query can not be parsed.</exception>
    public abstract Query Parse(ExtensionQuery query);
}