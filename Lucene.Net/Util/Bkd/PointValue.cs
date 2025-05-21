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

namespace Org.Apache.Lucene.Util.Bkd;
public interface PointValue
{
    /// <summary>
    /// Returns the packed values for the dimensions
    /// </summary>
    BytesRef PackedValue();
    /// <summary>
    /// Returns the docID
    /// </summary>
    int DocID();
    /// <summary>
    /// Returns the byte representation of the packed value together with the docID
    /// </summary>
    BytesRef PackedValueDocIDBytes();
}