using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Util.Fst;
public interface FSTReader : Accountable
{
    /// <summary>
    /// Get the reverse BytesReader for this FST
    /// </summary>
    /// <returns>the reverse BytesReader</returns>
    FST.BytesReader GetReverseBytesReader();
    /// <summary>
    /// Write this FST to another DataOutput
    /// </summary>
    /// <param name = "out">the DataOutput</param>
    /// <exception cref = "IOException">if exception occurred during writing</exception>
    void WriteTo(Org.Apache.Lucene.Store.DataOutput @out);
}