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
public sealed class KeywordAttributeImpl : AttributeImpl, KeywordAttribute
{
    private bool keyword;
    /// <summary>
    /// Initialize this attribute with the keyword value as false.
    /// </summary>
    public KeywordAttributeImpl()
    {
    }

    public override void Clear()
    {
        keyword = false;
    }

    public override void CopyTo(AttributeImpl target)
    {
        KeywordAttribute attr = (KeywordAttribute)(target);
        attr.SetKeyword(keyword);
    }

    public override int GetHashCode()
    {
        return keyword ? 31 : 37;
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (GetType() != obj.GetType())
            return false;
        KeywordAttributeImpl other = (KeywordAttributeImpl)(obj);
        return keyword == other.keyword;
    }

    public bool IsKeyword()
    {
        return keyword;
    }

    public void SetKeyword(bool isKeyword)
    {
        keyword = isKeyword;
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector.Reflect(typeof(KeywordAttribute), "keyword", keyword);
    }
}