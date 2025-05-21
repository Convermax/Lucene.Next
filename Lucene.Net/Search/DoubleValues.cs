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
public abstract class DoubleValues
{
    /// <summary>
    /// Get the double value for the current document
    /// </summary>
    public abstract double DoubleValue();
    /// <summary>
    /// Advance this instance to the given document id
    /// </summary>
    /// <returns>true if there is a value for this document</returns>
    public abstract bool AdvanceExact(int doc);
    /// <summary>
    /// Wrap a DoubleValues instance, returning a default if the wrapped instance has no value
    /// </summary>
    public static DoubleValues WithDefault(DoubleValues @in, double missingValue)
    {
        return new AnonymousDoubleValues(@in, missingValue);
    }

    private sealed class AnonymousDoubleValues : DoubleValues
    {
        internal bool hasValue = false;
        public override double DoubleValue()
        {
            return hasValue ? @in.DoubleValue() : missingValue;
        }

        public override bool AdvanceExact(int doc)
        {
            hasValue = @in.AdvanceExact(doc);
            return true;
        }

        private readonly DoubleValues @in;
        private readonly double missingValue;
        public AnonymousDoubleValues(DoubleValues @in, double missingValue)
        {
            this.@in = @in;
            this.missingValue = missingValue;
        }
    }

    /// <summary>
    /// An empty DoubleValues instance that always returns {@code false} from {@link
    /// #advanceExact(int)}
    /// </summary>
    public static readonly DoubleValues EMPTY = new AnonymousDoubleValues1();
    private sealed class AnonymousDoubleValues1 : DoubleValues
    {
        public override double DoubleValue()
        {
            throw new NotSupportedException();
        }

        public override bool AdvanceExact(int doc)
        {
            return false;
        }
    }
}