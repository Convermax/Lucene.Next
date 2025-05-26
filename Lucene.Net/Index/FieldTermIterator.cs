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

namespace Org.Apache.Lucene.Index;
internal abstract class FieldTermIterator : BytesRefIterator
{
    /// <summary>
    /// Returns current field. This method should not be called after iteration is done. Note that you
    /// may use == to detect a change in field.
    /// </summary>
    internal abstract string Field();
    /// <summary>
    /// Del gen of the current term.
    /// </summary>
     // TODO: this is really per-iterator not per term, but when we use MergedPrefixCodedTermsIterator
    // we need to know which iterator we are on
    internal abstract long DelGen();
    public abstract Org.Apache.Lucene.Util.BytesRef Next();
}