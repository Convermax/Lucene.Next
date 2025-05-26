using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Analysis.Tokenattributes;
public class OffsetAttributeImpl : AttributeImpl, OffsetAttribute
{
    private int startOffset;
    private int endOffset;
    /// <summary>
    /// Initialize this attribute with startOffset and endOffset of 0.
    /// </summary>
    public OffsetAttributeImpl()
    {
    }

    public virtual int StartOffset()
    {
        return startOffset;
    }

    public virtual void SetOffset(int startOffset, int endOffset)
    {
        if (startOffset < 0 || endOffset < startOffset)
        {
            throw new ArgumentException("startOffset must be non-negative, and endOffset must be >= startOffset; got " + "startOffset=" + startOffset + ",endOffset=" + endOffset);
        }

        this.startOffset = startOffset;
        this.endOffset = endOffset;
    }

    public virtual int EndOffset()
    {
        return endOffset;
    }

    public override void Clear()
    {
        // TODO: we could use -1 as default here?  Then we can
        // assert in setOffset...
        startOffset = 0;
        endOffset = 0;
    }

    public override bool Equals(object other)
    {
        if (other == this)
        {
            return true;
        }

        if (other is OffsetAttributeImpl)
        {
            OffsetAttributeImpl o = (OffsetAttributeImpl)(other);
            return o.startOffset == startOffset && o.endOffset == endOffset;
        }

        return false;
    }

    public override int GetHashCode()
    {
        int code = startOffset;
        code = code * 31 + endOffset;
        return code;
    }

    public override void CopyTo(AttributeImpl target)
    {
        OffsetAttribute t = (OffsetAttribute)(target);
        t.SetOffset(startOffset, endOffset);
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector.Reflect(typeof(OffsetAttribute), "startOffset", startOffset);
        reflector.Reflect(typeof(OffsetAttribute), "endOffset", endOffset);
    }
}