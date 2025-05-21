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
public class PackedTokenAttributeImpl : CharTermAttributeImpl, TypeAttribute, PositionIncrementAttribute, PositionLengthAttribute, OffsetAttribute, TermFrequencyAttribute
{
    private int startOffset, endOffset;
    private string type = DEFAULT_TYPE;
    private int positionIncrement = 1;
    private int positionLength = 1;
    private int termFrequency = 1;
    /// <summary>
    /// Constructs the attribute implementation.
    /// </summary>
    public PackedTokenAttributeImpl()
    {
    }

    /// <summary>
    /// {@inheritDoc}
    /// </summary>
    /// <remarks>@seePositionIncrementAttribute</remarks>
    public virtual void SetPositionIncrement(int positionIncrement)
    {
        if (positionIncrement < 0)
        {
            throw new ArgumentException("Increment must be zero or greater: " + positionIncrement);
        }

        this.positionIncrement = positionIncrement;
    }

    /// <summary>
    /// {@inheritDoc}
    /// </summary>
    /// <remarks>@seePositionIncrementAttribute</remarks>
    public virtual int GetPositionIncrement()
    {
        return positionIncrement;
    }

    /// <summary>
    /// {@inheritDoc}
    /// </summary>
    /// <remarks>@seePositionLengthAttribute</remarks>
    public virtual void SetPositionLength(int positionLength)
    {
        if (positionLength < 1)
        {
            throw new ArgumentException("Position length must be 1 or greater: got " + positionLength);
        }

        this.positionLength = positionLength;
    }

    /// <summary>
    /// {@inheritDoc}
    /// </summary>
    /// <remarks>@seePositionLengthAttribute</remarks>
    public virtual int GetPositionLength()
    {
        return positionLength;
    }

    /// <summary>
    /// {@inheritDoc}
    /// </summary>
    /// <remarks>@seeOffsetAttribute</remarks>
    public virtual int StartOffset()
    {
        return startOffset;
    }

    /// <summary>
    /// {@inheritDoc}
    /// </summary>
    /// <remarks>@seeOffsetAttribute</remarks>
    public virtual int EndOffset()
    {
        return endOffset;
    }

    /// <summary>
    /// {@inheritDoc}
    /// </summary>
    /// <remarks>@seeOffsetAttribute</remarks>
    public virtual void SetOffset(int startOffset, int endOffset)
    {
        if (startOffset < 0 || endOffset < startOffset)
        {
            throw new ArgumentException("startOffset must be non-negative, and endOffset must be >= startOffset; got " + "startOffset=" + startOffset + ",endOffset=" + endOffset);
        }

        this.startOffset = startOffset;
        this.endOffset = endOffset;
    }

    /// <summary>
    /// {@inheritDoc}
    /// </summary>
    /// <remarks>@seeTypeAttribute</remarks>
    public virtual string Type()
    {
        return type;
    }

    /// <summary>
    /// {@inheritDoc}
    /// </summary>
    /// <remarks>@seeTypeAttribute</remarks>
    public virtual void SetType(string type)
    {
        this.type = type;
    }

    public virtual void SetTermFrequency(int termFrequency)
    {
        if (termFrequency < 1)
        {
            throw new ArgumentException("Term frequency must be 1 or greater; got " + termFrequency);
        }

        this.termFrequency = termFrequency;
    }

    public virtual int GetTermFrequency()
    {
        return termFrequency;
    }

    /// <summary>
    /// Resets the attributes
    /// </summary>
    public override void Clear()
    {
        base.Clear();
        positionIncrement = positionLength = 1;
        termFrequency = 1;
        startOffset = endOffset = 0;
        type = DEFAULT_TYPE;
    }

    /// <summary>
    /// Resets the attributes at end
    /// </summary>
    public override void End()
    {
        base.End();
        // super.end already calls this.clear, so we only set values that are different from clear:
        positionIncrement = 0;
    }

    public override PackedTokenAttributeImpl Clone()
    {
        return (PackedTokenAttributeImpl)(base.Clone());
    }

    public override bool Equals(object obj)
    {
        if (obj == this)
            return true;
        if (obj is PackedTokenAttributeImpl)
        {
            PackedTokenAttributeImpl other = (PackedTokenAttributeImpl)(obj);
            return (startOffset == other.startOffset && endOffset == other.endOffset && positionIncrement == other.positionIncrement && positionLength == other.positionLength && (type == null ? other.type == null : type.Equals(other.type)) && termFrequency == other.termFrequency && base.Equals(obj));
        }
        else
        {
            return false;
        }
    }

    public override int GetHashCode()
    {
        int code = base.GetHashCode();
        code = code * 31 + startOffset;
        code = code * 31 + endOffset;
        code = code * 31 + positionIncrement;
        code = code * 31 + positionLength;
        if (type != null)
            code = code * 31 + type.GetHashCode();
        code = code * 31 + termFrequency;
        return code;
    }

    public override void CopyTo(AttributeImpl target)
    {
        if (target is PackedTokenAttributeImpl)
        {
            PackedTokenAttributeImpl to = (PackedTokenAttributeImpl)(target);
            to.CopyBuffer(Buffer(), 0, Length());
            to.positionIncrement = positionIncrement;
            to.positionLength = positionLength;
            to.startOffset = startOffset;
            to.endOffset = endOffset;
            to.type = type;
            to.termFrequency = termFrequency;
        }
        else
        {
            base.CopyTo(target);
            ((OffsetAttribute)(target)).SetOffset(startOffset, endOffset);
            ((PositionIncrementAttribute)(target)).SetPositionIncrement(positionIncrement);
            ((PositionLengthAttribute)(target)).SetPositionLength(positionLength);
            ((TypeAttribute)(target)).SetType(type);
            ((TermFrequencyAttribute)(target)).SetTermFrequency(termFrequency);
        }
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        base.ReflectWith(reflector);
        reflector.Reflect(typeof(OffsetAttribute), "startOffset", startOffset);
        reflector.Reflect(typeof(OffsetAttribute), "endOffset", endOffset);
        reflector.Reflect(typeof(PositionIncrementAttribute), "positionIncrement", positionIncrement);
        reflector.Reflect(typeof(PositionLengthAttribute), "positionLength", positionLength);
        reflector.Reflect(typeof(TypeAttribute), "type", type);
        reflector.Reflect(typeof(TermFrequencyAttribute), "termFrequency", termFrequency);
    }
}