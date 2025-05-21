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
public class PositionIncrementAttributeImpl : AttributeImpl, PositionIncrementAttribute
{
    private int positionIncrement = 1;
    /// <summary>
    /// Initialize this attribute with position increment of 1
    /// </summary>
    public PositionIncrementAttributeImpl()
    {
    }

    public virtual void SetPositionIncrement(int positionIncrement)
    {
        if (positionIncrement < 0)
        {
            throw new ArgumentException("Position increment must be zero or greater; got " + positionIncrement);
        }

        this.positionIncrement = positionIncrement;
    }

    public virtual int GetPositionIncrement()
    {
        return positionIncrement;
    }

    public override void Clear()
    {
        this.positionIncrement = 1;
    }

    public override void End()
    {
        this.positionIncrement = 0;
    }

    public override bool Equals(object other)
    {
        if (other == this)
        {
            return true;
        }

        if (other is PositionIncrementAttributeImpl)
        {
            PositionIncrementAttributeImpl _other = (PositionIncrementAttributeImpl)(other);
            return positionIncrement == _other.positionIncrement;
        }

        return false;
    }

    public override int GetHashCode()
    {
        return positionIncrement;
    }

    public override void CopyTo(AttributeImpl target)
    {
        PositionIncrementAttribute t = (PositionIncrementAttribute)(target);
        t.SetPositionIncrement(positionIncrement);
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector.Reflect(typeof(PositionIncrementAttribute), "positionIncrement", positionIncrement);
    }
}