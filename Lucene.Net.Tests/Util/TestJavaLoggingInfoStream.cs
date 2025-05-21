using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Util;
public class TestJavaLoggingInfoStream : LuceneTestCase
{
    public virtual void Test()
    {
        AssumeTrue("invalid logging configuration for testing", Logger.GetGlobal().IsLoggable(Level.WARNING));
        var component = "TESTCOMPONENT" + Random().NextInt();
        var loggerName = "org.apache.lucene." + component;
        using (var stream = new JavaLoggingInfoStream(Level.WARNING))
        {
            AssertTrue(stream.IsEnabled(component));
            stream.Message(component, "Test message to be logged.");
        }

        AssertTrue("logger with correct name not found", StreamOfEnumeration(LogManager.GetLogManager().GetLoggerNames()).AnyMatch(loggerName.Equals()));
    }

    private static Stream<T> StreamOfEnumeration<T>(Enumeration<T> e)
    {
        return StreamSupport.Stream(Spliterators.SpliteratorUnknownSize(e.AsIterator(), Spliterator.ORDERED), false);
    }
}