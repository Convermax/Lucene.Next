using Org.Apache.Lucene.Analysis;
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
public interface KeywordAttribute : Org.Apache.Lucene.Util.Attribute
{
    /// <summary>
    /// Returns <code>true</code> if the current token is a keyword, otherwise <code>false</code>
    /// </summary>
    /// <returns><code>true</code> if the current token is a keyword, otherwise <code>false</code></returns>
    /// <remarks>@see#setKeyword(boolean)</remarks>
    bool IsKeyword();
    /// <summary>
    /// Marks the current token as keyword if set to <code>true</code>.
    /// </summary>
    /// <param name = "isKeyword"><code>true</code> if the current token is a keyword, otherwise <code>false
    ///     </code>.</param>
    /// <remarks>@see#isKeyword()</remarks>
    void SetKeyword(bool isKeyword);
}