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

namespace Org.Apache.Lucene.Internal.Hppc;
public class BufferAllocationException : Exception
{
    public BufferAllocationException(string message) : base(message)
    {
    }

    public BufferAllocationException(string message, params object[] args) : this(message, null, args)
    {
    }

    public BufferAllocationException(string message, Exception t, params object[] args) : base(FormatMessage(message, t, args), t)
    {
    }

    private static string FormatMessage(string message, Exception t, params object[] args)
    {
        try
        {
            return String.Format(Locale.ROOT, message, args);
        }
        catch (IllegalFormatException e)
        {
            BufferAllocationException substitute = new BufferAllocationException(message + " [ILLEGAL FORMAT, ARGS SUPPRESSED]");
            if (t != null)
            {
                substitute.AddSuppressed(t);
            }

            substitute.AddSuppressed(e);
            throw substitute;
        }
    }
}