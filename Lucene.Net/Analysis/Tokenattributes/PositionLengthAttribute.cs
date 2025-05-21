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
public interface PositionLengthAttribute : Org.Apache.Lucene.Util.Attribute
{
    /// <summary>
    /// Set the position length of this Token.
    /// 
    /// <p>The default value is one.
    /// </summary>
    /// <param name = "positionLength">how many positions this token spans.</param>
    /// <exception cref = "IllegalArgumentException">if <code>positionLength</code> is zero or negative.</exception>
    /// <remarks>@see#getPositionLength()</remarks>
    void SetPositionLength(int positionLength);
    /// <summary>
    /// Returns the position length of this Token.
    /// </summary>
    /// <remarks>@see#setPositionLength</remarks>
    int GetPositionLength();
}