using Lucene.Index;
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
public abstract class InfoStream : IDisposable
{
    /// <summary>
    /// Instance of InfoStream that does no logging at all.
    /// </summary>
    public static readonly InfoStream NO_OUTPUT = new NoOutput();
    private sealed class NoOutput : InfoStream
    {
        public override void Message(string component, string message)
        {
            if (Asserts.Enabled && !(false))
                throw new InvalidOperationException("message() should not be called when isEnabled returns false");
        }

        public override bool IsEnabled(string component)
        {
            return false;
        }

        public override void Dispose()
        {
        }
    }

    /// <summary>
    /// prints a message
    /// </summary>
    public abstract void Message(string component, string message);
    /// <summary>
    /// returns true if messages are enabled and should be posted to {@link #message}.
    /// </summary>
    public abstract bool IsEnabled(string component);
    private static InfoStream defaultInfoStream = NO_OUTPUT;
    /// <summary>
    /// The default {@code InfoStream} used by a newly instantiated classes.
    /// </summary>
    /// <remarks>@see#setDefault</remarks>
    public static InfoStream GetDefault()
    {
        lock (typeof(InfoStream))
        {
            return defaultInfoStream;
        }
    }

    /// <summary>
    /// Sets the default {@code InfoStream} used by a newly instantiated classes. It cannot be {@code
    /// null}, to disable logging use {@link #NO_OUTPUT}.
    /// </summary>
    /// <remarks>@see#getDefault</remarks>
    public static void SetDefault(InfoStream infoStream)
    {
        lock (typeof(InfoStream))
        {
            if (infoStream == null)
            {
                throw new ArgumentException("Cannot set InfoStream default implementation to null. " + "To disable logging use InfoStream.NO_OUTPUT");
            }

            defaultInfoStream = infoStream;
        }
    }

    public abstract void Dispose();
}