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

namespace Lucene.Analysis.Morph;
public abstract class Token
{
    protected readonly char[] surfaceForm;
    protected readonly int offset;
    protected readonly int length;
    protected readonly int startOffset;
    protected readonly int endOffset;
    protected int posIncr = 1;
    protected int posLen = 1;
    protected readonly TokenType type;
    protected Token(char[] surfaceForm, int offset, int length, int startOffset, int endOffset, TokenType type)
    {
        this.surfaceForm = surfaceForm;
        this.offset = offset;
        this.length = length;
        this.startOffset = startOffset;
        this.endOffset = endOffset;
        this.type = type;
    }

    /// <summary>
    /// </summary>
    /// <returns>surfaceForm</returns>
    public virtual char[] GetSurfaceForm()
    {
        return surfaceForm;
    }

    /// <summary>
    /// </summary>
    /// <returns>offset into surfaceForm</returns>
    public virtual int GetOffset()
    {
        return offset;
    }

    /// <summary>
    /// </summary>
    /// <returns>length of surfaceForm</returns>
    public virtual int GetLength()
    {
        return length;
    }

    /// <summary>
    /// </summary>
    /// <returns>surfaceForm as a String</returns>
    public virtual string GetSurfaceFormString()
    {
        return new string (surfaceForm, offset, length);
    }

    /// <summary>
    /// Get the start offset of the term in the analyzed text.
    /// </summary>
    public virtual int GetStartOffset()
    {
        return startOffset;
    }

    /// <summary>
    /// Get the end offset of the term in the analyzed text.
    /// </summary>
    public virtual int GetEndOffset()
    {
        return endOffset;
    }

    public virtual void SetPositionIncrement(int posIncr)
    {
        this.posIncr = posIncr;
    }

    public virtual int GetPositionIncrement()
    {
        return posIncr;
    }

    /// <summary>
    /// Set the position length (in tokens) of this token. For normal tokens this is 1; for compound
    /// tokens it's &gt; 1.
    /// </summary>
    public virtual void SetPositionLength(int posLen)
    {
        this.posLen = posLen;
    }

    /// <summary>
    /// Get the length (in tokens) of this token. For normal tokens this is 1; for compound tokens it's
    /// &gt; 1.
    /// </summary>
    public virtual int GetPositionLength()
    {
        return posLen;
    }

    /// <summary>
    /// Returns the type of this token
    /// </summary>
    public virtual TokenType GetType()
    {
        return type;
    }
}