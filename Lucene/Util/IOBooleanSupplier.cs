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
public interface IOBooleanSupplier
{
    /// <summary>
    /// Gets the boolean result.
    /// </summary>
    /// <returns>the result</returns>
    /// <exception cref = "IOException">if supplying the result throws an {@link IOException}</exception>
    bool Get();
    /// <summary>
    /// Returns whether the TermState get should be deferred.
    /// </summary>
    /// <returns>{@code true} if the TermState get should be deferred, {@code false} otherwise</returns>
    bool DoDefer()
    {
        return false;
    }
    static IOBooleanSupplier ToSupplier(Func<bool> deleg)
    {
        return new AnonymousIBooleanSupplier(deleg);
    }
    class AnonymousIBooleanSupplier : IOBooleanSupplier
    {
        private Func<bool> deleg;

        public AnonymousIBooleanSupplier(Func<bool> deleg)
        {
            this.deleg = deleg;
        }

        public bool Get()
        {
            return deleg();
        }

    }
}