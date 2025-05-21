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
public sealed class MaxNonCompetitiveBoostAttributeImpl : AttributeImpl, MaxNonCompetitiveBoostAttribute
{
    private float maxNonCompetitiveBoost = Float.NEGATIVE_INFINITY;
    private BytesRef competitiveTerm = null;
    public void SetMaxNonCompetitiveBoost(float maxNonCompetitiveBoost)
    {
        this.maxNonCompetitiveBoost = maxNonCompetitiveBoost;
    }

    public float GetMaxNonCompetitiveBoost()
    {
        return maxNonCompetitiveBoost;
    }

    public void SetCompetitiveTerm(BytesRef competitiveTerm)
    {
        this.competitiveTerm = competitiveTerm;
    }

    public BytesRef GetCompetitiveTerm()
    {
        return competitiveTerm;
    }

    public override void Clear()
    {
        maxNonCompetitiveBoost = Float.NEGATIVE_INFINITY;
        competitiveTerm = null;
    }

    public override void CopyTo(AttributeImpl target)
    {
        MaxNonCompetitiveBoostAttributeImpl t = (MaxNonCompetitiveBoostAttributeImpl)(target);
        t.SetMaxNonCompetitiveBoost(maxNonCompetitiveBoost);
        t.SetCompetitiveTerm(competitiveTerm);
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector.Reflect(typeof(MaxNonCompetitiveBoostAttribute), "maxNonCompetitiveBoost", maxNonCompetitiveBoost);
        reflector.Reflect(typeof(MaxNonCompetitiveBoostAttribute), "competitiveTerm", competitiveTerm);
    }
}