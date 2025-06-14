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

namespace Lucene.Analysis;
public abstract class CharFilter : System.IO.TextReader
{
    /// <summary>
    /// The underlying character-input stream.
    /// </summary>
    protected readonly System.IO.TextReader input;
    /// <summary>
    /// Create a new CharFilter wrapping the provided reader.
    /// </summary>
    /// <param name = "input">a Reader, can also be a CharFilter for chaining.</param>
    public CharFilter(System.IO.TextReader input)
    {
        this.input = input;
    }

    /// <summary>
    /// Closes the underlying input stream.
    /// 
    /// <p><b>NOTE:</b> The default implementation closes the input Reader, so be sure to call <code>
    /// super.close()</code> when overriding this method.
    /// </summary>
    protected override void Dispose(bool disposing)
    {
        input.Dispose();
    }

    /// <summary>
    /// Subclasses override to correct the current offset.
    /// </summary>
    /// <param name = "currentOff">current offset</param>
    /// <returns>corrected offset</returns>
    protected abstract int Correct(int currentOff);
    /// <summary>
    /// Chains the corrected offset through the input CharFilter(s).
    /// </summary>
    public int CorrectOffset(int currentOff)
    {
        int corrected = Correct(currentOff);
        return (input is CharFilter charFilter) ? charFilter.CorrectOffset(corrected) : corrected;
    }
    public abstract override int Read(char[] buffer, int index, int count);

    public override int Read()
    {
        var buffer = new char[1];
        int count = Read(buffer, 0, 1);
        return (count < 1) ? -1 : buffer[0];
    }
}