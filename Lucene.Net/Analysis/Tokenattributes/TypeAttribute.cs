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
public interface TypeAttribute : Org.Apache.Lucene.Util.Attribute
{
    /// <summary>
    /// the default type
    /// </summary>
    public static readonly string DEFAULT_TYPE = "word";
    /// <summary>
    /// Returns this Token's lexical type. Defaults to "word".
    /// </summary>
    /// <remarks>@see#setType(String)</remarks>
    string Type();
    /// <summary>
    /// Set the lexical type.
    /// </summary>
    /// <remarks>@see#type()</remarks>
    void SetType(string type);
}