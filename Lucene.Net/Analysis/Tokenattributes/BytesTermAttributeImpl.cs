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
public class BytesTermAttributeImpl : AttributeImpl, BytesTermAttribute, TermToBytesRefAttribute
{
    /*required*/
    private BytesRef bytes;
    /// <summary>
    /// Initialize this attribute with no bytes.
    /// </summary>
    public BytesTermAttributeImpl()
    {
    }

    public virtual BytesRef GetBytesRef()
    {
        return bytes;
    }

    public virtual void SetBytesRef(BytesRef bytes)
    {
        this.bytes = bytes;
    }

    public override void Clear()
    {
        this.bytes = null;
    }

    public override void CopyTo(AttributeImpl target)
    {
        BytesTermAttributeImpl other = (BytesTermAttributeImpl)(target);
        other.bytes = bytes == null ? null : BytesRef.DeepCopyOf(bytes);
    }

    public override AttributeImpl Clone()
    {
        BytesTermAttributeImpl c = (BytesTermAttributeImpl)(base.Clone());
        CopyTo(c);
        return c;
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector.Reflect(typeof(TermToBytesRefAttribute), "bytes", bytes);
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (!(o is BytesTermAttributeImpl))
            return false;
        BytesTermAttributeImpl that = (BytesTermAttributeImpl)(o);
        return Objects.Equals(bytes, that.bytes);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(bytes);
    }
}