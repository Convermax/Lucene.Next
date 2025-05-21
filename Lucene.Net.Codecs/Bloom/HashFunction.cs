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

namespace Org.Apache.Lucene.Codecs.Bloom;
public abstract class HashFunction
{
    /// <summary>
    /// Hashes the contents of the referenced bytes
    /// </summary>
    /// <param name = "bytes">the data to be hashed</param>
    /// <returns>the hash of the bytes referenced by bytes.offset and length bytes.length</returns>
    public abstract long Hash(BytesRef bytes);
}