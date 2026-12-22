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

namespace Lucene.Analysis.Util;
public abstract class CharArrayIterator : CharacterIterator
{
    private char[] array;
    private int start;
    private int index;
    private int length;
    private int limit;
    public virtual char[] GetText()
    {
        return array;
    }

    public virtual int GetStart()
    {
        return start;
    }

    public virtual int GetLength()
    {
        return length;
    }

    /// <summary>
    /// Set a new region of text to be examined by this iterator
    /// </summary>
    /// <param name = "array">text buffer to examine</param>
    /// <param name = "start">offset into buffer</param>
    /// <param name = "length">maximum length to examine</param>
    public virtual void SetText(char[] array, int start, int length)
    {
        this.array = array;
        this.start = start;
        this.index = start;
        this.length = length;
        this.limit = start + length;
    }

    public override char Current()
    {
        return (index == limit) ? DONE : JreBugWorkaround(array[index]);
    }

    protected abstract char JreBugWorkaround(char ch);
    public override char First()
    {
        index = start;
        return Current();
    }

    public override int GetBeginIndex()
    {
        return 0;
    }

    public override int GetEndIndex()
    {
        return length;
    }

    public virtual int GetIndex()
    {
        return index - start;
    }

    public virtual char Last()
    {
        index = (limit == start) ? limit : limit - 1;
        return Current();
    }

    public override char Next()
    {
        if (++index >= limit)
        {
            index = limit;
            return DONE;
        }
        else
        {
            return Current();
        }
    }

    public virtual char Previous()
    {
        if (--index < start)
        {
            index = start;
            return DONE;
        }
        else
        {
            return Current();
        }
    }

    public virtual char SetIndex(int position)
    {
        if (position < GetBeginIndex() || position > GetEndIndex())
            throw new ArgumentException("Illegal Position: " + position);
        index = start + position;
        return Current();
    }

    public override CharArrayIterator Clone()
    {
        try
        {
            return (CharArrayIterator)(base.Clone());
        }
        catch (CloneNotSupportedException e)
        {
            // CharacterIterator does not allow you to throw CloneNotSupported
            throw new Exception(nameof(CloneNotSupportedException), e);
        }
    }

    /// <summary>
    /// Create a new CharArrayIterator that works around JRE bugs in a manner suitable for {@link
    /// BreakIterator#getSentenceInstance()}
    /// </summary>
    public static CharArrayIterator NewSentenceInstance()
    {
        if (HAS_BUGGY_BREAKITERATORS)
        {
            return new AnonymousCharArrayIterator();
        }
        else
        {
            return new AnonymousCharArrayIterator1();
        }
    }

    private sealed class AnonymousCharArrayIterator : CharArrayIterator
    {
        // work around this for now by lying about all surrogates to
        // the sentence tokenizer, instead we treat them all as
        // SContinue so we won't break around them.
        protected override char JreBugWorkaround(char ch)
        {
            return ch >= (char)0xD800 && ch <= (char)0xDFFF ? (char)0x002C : ch;
        }
    }

    private sealed class AnonymousCharArrayIterator1 : CharArrayIterator
    {
        // no bugs
        protected override char JreBugWorkaround(char ch)
        {
            return ch;
        }
    }

    /// <summary>
    /// Create a new CharArrayIterator that works around JRE bugs in a manner suitable for {@link
    /// BreakIterator#getWordInstance()}
    /// </summary>
    public static CharArrayIterator NewWordInstance()
    {
        if (HAS_BUGGY_BREAKITERATORS)
        {
            return new AnonymousCharArrayIterator2();
        }
        else
        {
            return new AnonymousCharArrayIterator3();
        }
    }

    private sealed class AnonymousCharArrayIterator2 : CharArrayIterator
    {
        // work around this for now by lying about all surrogates to the word,
        // instead we treat them all as ALetter so we won't break around them.
        protected override char JreBugWorkaround(char ch)
        {
            return ch >= (char)0xD800 && ch <= (char)0xDFFF ? (char)0x0041 : ch;
        }
    }

    private sealed class AnonymousCharArrayIterator3 : CharArrayIterator
    {
        // no bugs
        protected override char JreBugWorkaround(char ch)
        {
            return ch;
        }
    }

    /// <summary>
    /// True if this JRE has a buggy BreakIterator implementation
    /// </summary>
    public static readonly bool HAS_BUGGY_BREAKITERATORS;
    static CharArrayIterator()
    {
        bool v;
        try
        {
            BreakIterator bi = BreakIterator.GetSentenceInstance(Locale.US);
            bi.SetText("󠁓");
            bi.Next();
            v = false;
        }
        catch (Exception _)
        {
            v = true;
        }

        HAS_BUGGY_BREAKITERATORS = v;
    }
}