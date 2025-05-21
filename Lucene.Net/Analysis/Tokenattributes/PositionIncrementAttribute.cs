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
public interface PositionIncrementAttribute : Org.Apache.Lucene.Util.Attribute
{
    /// <summary>
    /// Set the position increment. The default value is one.
    /// </summary>
    /// <param name = "positionIncrement">the distance from the prior term</param>
    /// <exception cref = "IllegalArgumentException">if <code>positionIncrement</code> is negative.</exception>
    /// <remarks>@see#getPositionIncrement()</remarks>
    void SetPositionIncrement(int positionIncrement);
    /// <summary>
    /// Returns the position increment of this Token.
    /// </summary>
    /// <remarks>@see#setPositionIncrement(int)</remarks>
    int GetPositionIncrement();
}