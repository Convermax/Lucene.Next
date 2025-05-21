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
public class PositionLengthAttributeImpl : AttributeImpl, PositionLengthAttribute
{
    private int positionLength = 1;
    /// <summary>
    /// Initializes this attribute with position length of 1.
    /// </summary>
    public PositionLengthAttributeImpl()
    {
    }

    public virtual void SetPositionLength(int positionLength)
    {
        if (positionLength < 1)
        {
            throw new ArgumentException("Position length must be 1 or greater; got " + positionLength);
        }

        this.positionLength = positionLength;
    }

    public virtual int GetPositionLength()
    {
        return positionLength;
    }

    public override void Clear()
    {
        this.positionLength = 1;
    }

    public override bool Equals(object other)
    {
        if (other == this)
        {
            return true;
        }

        if (other is PositionLengthAttributeImpl)
        {
            PositionLengthAttributeImpl _other = (PositionLengthAttributeImpl)(other);
            return positionLength == _other.positionLength;
        }

        return false;
    }

    public override int GetHashCode()
    {
        return positionLength;
    }

    public override void CopyTo(AttributeImpl target)
    {
        PositionLengthAttribute t = (PositionLengthAttribute)(target);
        t.SetPositionLength(positionLength);
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector.Reflect(typeof(PositionLengthAttribute), "positionLength", positionLength);
    }
}