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
public class TypeAttributeImpl : AttributeImpl, TypeAttribute
{
    private string type;
    /// <summary>
    /// Initialize this attribute with {@link TypeAttribute#DEFAULT_TYPE}
    /// </summary>
    public TypeAttributeImpl() : this(DEFAULT_TYPE)
    {
    }

    /// <summary>
    /// Initialize this attribute with <code>type</code>
    /// </summary>
    public TypeAttributeImpl(string type)
    {
        this.type = type;
    }

    public virtual string Type()
    {
        return type;
    }

    public virtual void SetType(string type)
    {
        this.type = type;
    }

    public override void Clear()
    {
        type = DEFAULT_TYPE;
    }

    public override bool Equals(object other)
    {
        if (other == this)
        {
            return true;
        }

        if (other is TypeAttributeImpl)
        {
            TypeAttributeImpl o = (TypeAttributeImpl)(other);
            return (this.type == null ? o.type == null : this.type.Equals(o.type));
        }

        return false;
    }

    public override int GetHashCode()
    {
        return (type == null) ? 0 : type.GetHashCode();
    }

    public override void CopyTo(AttributeImpl target)
    {
        TypeAttribute t = (TypeAttribute)(target);
        t.SetType(type);
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector.Reflect(typeof(TypeAttribute), "type", type);
    }
}