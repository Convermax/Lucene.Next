using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.Util;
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

namespace Lucene.QueryParsers.Flexible.Spans;

public class UniqueFieldAttribute : AttributeImpl, IUniqueFieldAttribute
{
    private CharSequence uniqueField;
    public UniqueFieldAttribute()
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
        if (!(target is UniqueFieldAttribute))
        {
            throw new ArgumentException("cannot copy the values from attribute UniqueFieldAttribute to an instance of " + target.GetType().GetName());
        }

        UniqueFieldAttribute uniqueFieldAttr = (UniqueFieldAttribute)(target);
        uniqueFieldAttr.uniqueField = uniqueField.ToString();
    }

    public override bool Equals(object other)
    {
        if (other is UniqueFieldAttribute)
        {
            return ((UniqueFieldAttribute)(other)).uniqueField.Equals(this.uniqueField);
        }

        return false;
    }

    public override int GetHashCode()
    {
        return this.uniqueField.GetHashCode();
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector.Reflect(typeof(IUniqueFieldAttribute), "uniqueField", uniqueField);
    }
}
