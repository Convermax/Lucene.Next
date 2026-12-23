using Lucene.Util;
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
/// <summary>
/// A mutable entry object used when enumerating dictionary entries.
/// </summary>
public abstract class FlyweightEntry
{
    internal FlyweightEntry()
    {
    }

    /// <summary>
    /// whether this entry's root is title-cased
    /// </summary>
    public abstract bool HasTitleCase();

    /// <summary>
    /// the dictionary root
    /// </summary>
    public abstract CharsRef Root();

    /// <summary>
    /// the lower-case dictionary root
    /// </summary>
    public abstract ICharSequence LowerCaseRoot();

    /// <summary>
    /// encoded form data for this entry
    /// </summary>
    public abstract IntsRef Forms();
}