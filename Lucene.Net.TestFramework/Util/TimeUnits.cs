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

namespace Org.Apache.Lucene.Tests.Util;
public sealed class TimeUnits
{
    private TimeUnits()
    {
    }

    /// <summary>
    /// 1 second in milliseconds
    /// </summary>
    public static readonly int SECOND = 1000;
    /// <summary>
    /// 1 minute in milliseconds
    /// </summary>
    public static readonly int MINUTE = 60 * SECOND;
    /// <summary>
    /// 1 hour in milliseconds
    /// </summary>
    public static readonly int HOUR = 60 * MINUTE;
}