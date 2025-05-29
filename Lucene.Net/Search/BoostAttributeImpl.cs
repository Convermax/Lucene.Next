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

namespace Org.Apache.Lucene.Search;
public sealed class BoostAttributeImpl : AttributeImpl, BoostAttribute
{
    private float boost = 1.0F;
    public void SetBoost(float boost)
    {
        this.boost = boost;
    }

    public float GetBoost()
    {
        return boost;
    }

    public override void Clear()
    {
        boost = 1.0F;
    }

    public override void CopyTo(AttributeImpl target)
    {
        ((BoostAttribute)(target)).SetBoost(boost);
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector.Reflect(typeof(BoostAttribute), "boost", boost);
    }
}