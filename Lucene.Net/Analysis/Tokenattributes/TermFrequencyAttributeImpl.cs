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
public class TermFrequencyAttributeImpl : AttributeImpl, TermFrequencyAttribute
{
    private int termFrequency = 1;
    /// <summary>
    /// Initialize this attribute with term frequency of 1
    /// </summary>
    public TermFrequencyAttributeImpl()
    {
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

    public override void Clear()
    {
        this.termFrequency = 1;
    }

    public override void End()
    {
        this.termFrequency = 1;
    }

    public override bool Equals(object other)
    {
        if (other == this)
        {
            return true;
        }

        if (other is TermFrequencyAttributeImpl)
        {
            TermFrequencyAttributeImpl _other = (TermFrequencyAttributeImpl)(other);
            return termFrequency == _other.termFrequency;
        }

        return false;
    }

    public override int GetHashCode()
    {
        return Integer.GetHashCode(termFrequency);
    }

    public override void CopyTo(AttributeImpl target)
    {
        TermFrequencyAttribute t = (TermFrequencyAttribute)(target);
        t.SetTermFrequency(termFrequency);
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector.Reflect(typeof(TermFrequencyAttribute), "termFrequency", termFrequency);
    }
}