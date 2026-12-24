using Lucene.Queryparser.Flexible.Core.Nodes;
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

namespace Lucene.Queryparser.Flexible.Spans;

public class UniqueFieldAttributeImpl : AttributeImpl, UniqueFieldAttribute
{
    private CharSequence uniqueField;
    public UniqueFieldAttributeImpl()
    {
        Clear();
    }

    public override void Clear()
    {
        this.uniqueField = "";
    }

    public virtual void SetUniqueField(CharSequence uniqueField)
    {
        this.uniqueField = uniqueField;
    }

    public virtual CharSequence GetUniqueField()
    {
        return this.uniqueField;
    }

    public override void CopyTo(AttributeImpl target)
    {
        if (!(target is UniqueFieldAttributeImpl))
        {
            throw new ArgumentException("cannot copy the values from attribute UniqueFieldAttribute to an instance of " + target.GetType().GetName());
        }

        UniqueFieldAttributeImpl uniqueFieldAttr = (UniqueFieldAttributeImpl)(target);
        uniqueFieldAttr.uniqueField = uniqueField.ToString();
    }

    public override bool Equals(object other)
    {
        if (other is UniqueFieldAttributeImpl)
        {
            return ((UniqueFieldAttributeImpl)(other)).uniqueField.Equals(this.uniqueField);
        }

        return false;
    }

    public override int GetHashCode()
    {
        return this.uniqueField.GetHashCode();
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector.Reflect(typeof(UniqueFieldAttribute), "uniqueField", uniqueField);
    }
}
