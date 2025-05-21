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
public class PayloadAttributeImpl : AttributeImpl, PayloadAttribute
{
    private BytesRef payload;
    /// <summary>
    /// Initialize this attribute with no payload.
    /// </summary>
    public PayloadAttributeImpl()
    {
    }

    /// <summary>
    /// Initialize this attribute with the given payload.
    /// </summary>
    public PayloadAttributeImpl(BytesRef payload)
    {
        this.payload = payload;
    }

    public virtual BytesRef GetPayload()
    {
        return this.payload;
    }

    public virtual void SetPayload(BytesRef payload)
    {
        this.payload = payload;
    }

    public override void Clear()
    {
        payload = null;
    }

    public override PayloadAttributeImpl Clone()
    {
        PayloadAttributeImpl clone = (PayloadAttributeImpl)(base.Clone());
        if (payload != null)
        {
            clone.payload = BytesRef.DeepCopyOf(payload);
        }

        return clone;
    }

    public override bool Equals(object other)
    {
        if (other == this)
        {
            return true;
        }

        if (other is PayloadAttributeImpl)
        {
            PayloadAttributeImpl o = (PayloadAttributeImpl)(other);
            if (o.payload == null || payload == null)
            {
                return o.payload == null && payload == null;
            }

            return o.payload.Equals(payload);
        }

        return false;
    }

    public override int GetHashCode()
    {
        return (payload == null) ? 0 : payload.GetHashCode();
    }

    public override void CopyTo(AttributeImpl target)
    {
        PayloadAttribute t = (PayloadAttribute)(target);
        t.SetPayload((payload == null) ? null : BytesRef.DeepCopyOf(payload));
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector.Reflect(typeof(PayloadAttribute), "payload", payload);
    }
}