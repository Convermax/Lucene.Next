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

namespace Lucene.Util;
public interface IOIntConsumer
{
    /// <summary>
    /// Performs this operation on the given argument.
    /// </summary>
    /// <param name = "value">the value to accept</param>
    /// <exception cref = "IOException">if producing the result throws an {@link IOException}</exception>
    void Accept(int value);
}