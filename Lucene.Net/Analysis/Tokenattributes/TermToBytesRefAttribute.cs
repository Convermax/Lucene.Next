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
public interface TermToBytesRefAttribute : Org.Apache.Lucene.Util.Attribute
{
    /// <summary>
    /// Retrieve this attribute's BytesRef. The bytes are updated from the current term. The
    /// implementation may return a new instance or keep the previous one.
    /// </summary>
    /// <returns>a BytesRef to be indexed (only stays valid until token stream gets incremented)</returns>
    BytesRef GetBytesRef();
}