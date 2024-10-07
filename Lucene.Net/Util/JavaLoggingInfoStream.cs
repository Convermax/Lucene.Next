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
public sealed class JavaLoggingInfoStream : InfoStream
{
    private readonly ConcurrentDictionary<string, Logger> cache = new ConcurrentDictionary<string, Logger>();
    private readonly Func<string, string> componentToLoggerName;
    private readonly Level level;
    /// <summary>
    /// Gets an implementation using the given log level with a default prefix {@code
    /// "org.apache.lucene."}.
    /// </summary>
    /// <param name = "level">Requested log level to be used while logging</param>
    public JavaLoggingInfoStream(Level level) : this("org.apache.lucene.", level)
    {
    }

    /// <summary>
    /// Gets an implementation that logs using the given log level and adds a prefix to the component
    /// name.
    /// </summary>
    /// <param name = "namePrefix">Prefix to be applied to all component names. It must be empty or include a
    ///     final dot</param>
    /// <param name = "level">Requested log level to be used while logging</param>
    public JavaLoggingInfoStream(string namePrefix, Level level) : this(s=>Objects.RequireNonNull(namePrefix, "namePrefix")+s, level)
    {
    }

    /// <summary>
    /// Gets an implementation that logs using the given log level with a logger name derived from the
    /// component name.
    /// </summary>
    /// <param name = "componentToLoggerName">A function to convert a component name to a valid JUL logger name</param>
    /// <param name = "level">Requested log level to be used while logging</param>
    public JavaLoggingInfoStream(Func<string, string> componentToLoggerName, Level level)
    {
        this.componentToLoggerName = Objects.RequireNonNull(componentToLoggerName, "componentToLoggerName");
        this.level = Objects.RequireNonNull(level, "level");
    }

    public override void Message(string component, string message)
    {
        // We pass null as class/method name, because it is irrelevant and useless anyways.
        // This prevents stack trace inspection.
        GetLogger(component).Logp(level, null, null, message);
    }

    public override bool IsEnabled(string component)
    {
        return GetLogger(component).IsLoggable(level);
    }

    public override void Dispose()
    {
        cache.Clear();
    }

    private Logger GetLogger(string component)
    {
        return cache.ComputeIfAbsent(Objects.RequireNonNull(component, "component"), ((c) => Logger.GetLogger(componentToLoggerName.Apply(c))));
    }
}