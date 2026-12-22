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

namespace Lucene.Analysis.Hunspell;
record Root<T>(T word, int entryId) : IComparable<Root<T>>
    where T:IComparable<T>
{
    public override string ToString()
    {
        return word.ToString();
    }

    public virtual int CompareTo(Root<T> o)
    {
        return Comparator.NaturalOrder<T>().Compare(word, o.word);
    }
}