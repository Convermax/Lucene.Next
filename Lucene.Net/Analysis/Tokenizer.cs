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

namespace Org.Apache.Lucene.Analysis;
public abstract class Tokenizer : TokenStream
{
    /// <summary>
    /// The text source for this Tokenizer.
    /// </summary>
    protected System.IO.TextReader input = ILLEGAL_STATE_READER;
    /// <summary>
    /// Pending reader: not actually assigned to input until reset()
    /// </summary>
    private System.IO.TextReader inputPending = ILLEGAL_STATE_READER;
    /// <summary>
    /// Construct a tokenizer with no input, awaiting a call to {@link #setReader(java.io.Reader)} to
    /// provide input.
    /// </summary>
    protected Tokenizer()
    {
    }

    /// <summary>
    /// Construct a tokenizer with no input, awaiting a call to {@link #setReader(java.io.Reader)} to
    /// provide input.
    /// </summary>
    /// <param name = "factory">attribute factory.</param>
    protected Tokenizer(AttributeFactory factory) : base(factory)
    {
    }

    /// <summary>
    /// {@inheritDoc}
    /// 
    /// <p><b>NOTE:</b> The default implementation closes the input Reader, so be sure to call <code>
    /// super.close()</code> when overriding this method.
    /// </summary>
    public override void Dispose()
    {
        input.Dispose();
        // LUCENE-2387: don't hold onto Reader after close, so
        // GC can reclaim
        inputPending = input = ILLEGAL_STATE_READER;
    }

    /// <summary>
    /// Return the corrected offset. If {@link #input} is a {@link CharFilter} subclass this method
    /// calls {@link CharFilter#correctOffset}, else returns <code>currentOff</code>.
    /// </summary>
    /// <param name = "currentOff">offset as seen in the output</param>
    /// <returns>corrected offset based on the input</returns>
    /// <remarks>@seeCharFilter#correctOffset</remarks>
    protected int CorrectOffset(int currentOff)
    {
        return (input is CharFilter) ? ((CharFilter)(input)).CorrectOffset(currentOff) : currentOff;
    }

    /// <summary>
    /// Expert: Set a new reader on the Tokenizer. Typically, an analyzer (in its tokenStream method)
    /// will use this to re-use a previously created tokenizer.
    /// </summary>
    public void SetReader(System.IO.TextReader input)
    {
        if (input == null)
        {
            throw new NullReferenceException("input must not be null");
        }
        else if (this.input != ILLEGAL_STATE_READER)
        {
            throw new InvalidOperationException("TokenStream contract violation: close() call missing");
        }

        this.inputPending = input;
        SetReaderTestPoint();
    }

    public override void Reset()
    {
        base.Reset();
        input = inputPending;
        inputPending = ILLEGAL_STATE_READER;
    }

    /// <summary>
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    protected virtual void SetReaderTestPoint()
    {
    }

    private static readonly System.IO.TextReader ILLEGAL_STATE_READER = new AnonymousSystemIOTextReader();
    private sealed class AnonymousSystemIOTextReader : System.IO.TextReader
    {
        public override int Read(char[] cbuf, int off, int len)
        {
            throw new InvalidOperationException("TokenStream contract violation: reset()/close() call missing, " + "reset() called multiple times, or subclass does not call super.reset(). " + "Please see Javadocs of TokenStream class for more information about the correct consuming workflow.");
        }

        public void Dispose()
        {
        }
    }
}