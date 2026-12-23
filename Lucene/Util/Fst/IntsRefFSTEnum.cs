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

namespace Lucene.Util.Fst;
public sealed class IntsRefFSTEnum<T> : FSTEnum<T>
    where T : class
{
    private readonly IntsRef current = new IntsRef(10);
    private readonly InputOutput<T> result = new InputOutput<T>();
    private IntsRef target;
    /// <summary>
    /// Holds a single input (IntsRef) + output pair.
    /// </summary>
    public class InputOutput<T>
    {
        public IntsRef input;
        public T output;
    }

    /// <summary>
    /// doFloor controls the behavior of advance: if it's true doFloor is true, advance positions to
    /// the biggest term before target.
    /// </summary>
    public IntsRefFSTEnum(FST<T> fst) : base(fst)
    {
        result.input = current;
        current.offset = 1;
    }

    public InputOutput<T> Current()
    {
        return result;
    }

    public InputOutput<T> Next()
    {
        // System.out.println("  enum.next");
        DoNext();
        return SetResult();
    }

    /// <summary>
    /// Seeks to smallest term that's &gt;= target.
    /// </summary>
    public InputOutput<T> SeekCeil(IntsRef target)
    {
        this.target = target;
        targetLength = target.length;
        base.DoSeekCeil();
        return SetResult();
    }

    /// <summary>
    /// Seeks to biggest term that's &lt;= target.
    /// </summary>
    public InputOutput<T> SeekFloor(IntsRef target)
    {
        this.target = target;
        targetLength = target.length;
        base.DoSeekFloor();
        return SetResult();
    }

    /// <summary>
    /// Seeks to exactly this term, returning null if the term doesn't exist. This is faster than using
    /// {@link #seekFloor} or {@link #seekCeil} because it short-circuits as soon the match is not
    /// found.
    /// </summary>
    public InputOutput<T> SeekExact(IntsRef target)
    {
        this.target = target;
        targetLength = target.length;
        if (DoSeekExact())
        {
            if (Asserts.Enabled && !(upto == 1 + target.length))
                throw new InvalidOperationException("upto==1+target.length");
            return SetResult();
        }
        else
        {
            return null;
        }
    }

    protected override int GetTargetLabel()
    {
        if (upto - 1 == target.length)
        {
            return FST.END_LABEL;
        }
        else
        {
            return target.ints[target.offset + upto - 1];
        }
    }

    protected override int GetCurrentLabel()
    {
        // current.offset fixed at 1
        return current.ints[upto];
    }

    protected override void SetCurrentLabel(int label)
    {
        current.ints[upto] = label;
    }

    protected override void Grow()
    {
        current.ints = ArrayUtil.Grow(current.ints, upto + 1);
    }

    private InputOutput<T> SetResult()
    {
        if (upto == 0)
        {
            return null;
        }
        else
        {
            current.length = upto - 1;
            result.output = output[upto];
            return result;
        }
    }
}