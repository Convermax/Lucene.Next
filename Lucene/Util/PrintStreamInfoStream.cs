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
public class PrintStreamInfoStream : InfoStream
{
    // Used for printing messages
    private static readonly AtomicInt32 MESSAGE_ID = new AtomicInt32();
    protected readonly int messageID;
    protected readonly TextWriter stream;
    public PrintStreamInfoStream(TextWriter stream) : this(stream, MESSAGE_ID.GetAndIncrement())
    {
    }

    public PrintStreamInfoStream(TextWriter stream, int messageID)
    {
        // Java's PrintStream takes messages from several threads, a StreamWriter breaks.
        this.stream = TextWriter.Synchronized(stream);
        this.messageID = messageID;
    }

    public override void Message(string component, string message)
    {
        stream.Println(component + " " + messageID + " " + message);
    }

    public override bool IsEnabled(string component)
    {
        return true;
    }

    public override void Dispose()
    {
        if (!IsSystemStream())
        {
            stream.Dispose();
        }
    }

    [SuppressForbidden(reason: "System.out/err detection")]
    public virtual bool IsSystemStream()
    {
        return stream == DummySystem.@out || stream == DummySystem.err;
    }

    /// <summary>
    /// Returns the current time as string for insertion into log messages.
    /// </summary>
    protected virtual string GetTimestamp()
    {
        return Instant.Now().ToString();
    }
}