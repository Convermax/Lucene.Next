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

namespace Lucene.Index;
public abstract class TermState : ICloneable
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected TermState()
    {
    }

    /// <summary>
    /// Copies the content of the given {@link TermState} to this instance
    /// </summary>
    /// <param name = "other">the TermState to copy</param>
    public abstract void CopyFrom(TermState other);
    public virtual TermState Clone()
    {
        try
        {
            return (TermState)(base.MemberwiseClone());
        }
        catch (CloneNotSupportedException cnse)
        {
            // should not happen
            throw new Exception(nameof(CloneNotSupportedException),cnse);
        }
    }

    public override string ToString()
    {
        return "TermState";
    }

    object System.ICloneable.Clone()
    {
        return Clone();
    }
}