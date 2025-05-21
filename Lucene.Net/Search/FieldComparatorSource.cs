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

namespace Org.Apache.Lucene.Search;
public abstract class FieldComparatorSource
{
    /// <summary>
    /// Creates a comparator for the field in the given index.
    /// </summary>
    /// <param name = "fieldname">Name of the field to create comparator for.</param>
    /// <returns>FieldComparator.</returns>
    public abstract FieldComparator<object> NewComparator(string fieldname, int numHits, Pruning pruning, bool reversed);
}