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
public class FlagsAttributeImpl : AttributeImpl, Org.Apache.Lucene.Analysis.Tokenattributes.FlagsAttribute
{
    private int flags = 0;
    /// <summary>
    /// Initialize this attribute with no bits set
    /// </summary>
    public FlagsAttributeImpl()
    {
    }

    public virtual int GetFlags()
    {
        return flags;
    }

    public virtual void SetFlags(int flags)
    {
        this.flags = flags;
    }

    public override void Clear()
    {
        flags = 0;
    }

    public override bool Equals(object other)
    {
        if (this == other)
        {
            return true;
        }

        if (other is FlagsAttributeImpl)
        {
            return ((FlagsAttributeImpl)(other)).flags == flags;
        }

        return false;
    }

    public override int GetHashCode()
    {
        return flags;
    }

    public override void CopyTo(AttributeImpl target)
    {
        Org.Apache.Lucene.Analysis.Tokenattributes.FlagsAttribute t = (Org.Apache.Lucene.Analysis.Tokenattributes.FlagsAttribute)(target);
        t.SetFlags(flags);
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector.Reflect(typeof(Org.Apache.Lucene.Analysis.Tokenattributes.FlagsAttribute), "flags", flags);
    }
}