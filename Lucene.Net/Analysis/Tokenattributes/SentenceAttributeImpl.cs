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
public class SentenceAttributeImpl : AttributeImpl, SentenceAttribute
{
    private int index = 0;
    /// <summary>
    /// Initialize this attribute to default
    /// </summary>
    public SentenceAttributeImpl()
    {
    }

    public override void Clear()
    {
        index = 0;
    }

    public override bool Equals(object other)
    {
        if (this == other)
        {
            return true;
        }

        if (other is SentenceAttributeImpl)
        {
            return ((SentenceAttributeImpl)(other)).index == index;
        }

        return false;
    }

    public override int GetHashCode()
    {
        return index;
    }

    public override void CopyTo(AttributeImpl target)
    {
        SentenceAttribute t = (SentenceAttribute)(target);
        t.SetSentenceIndex(index);
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector.Reflect(typeof(SentenceAttribute), "sentences", index);
    }

    public virtual int GetSentenceIndex()
    {
        return index;
    }

    public virtual void SetSentenceIndex(int sentence)
    {
        this.index = sentence;
    }
}