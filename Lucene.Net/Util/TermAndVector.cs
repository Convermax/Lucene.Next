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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util;
public class TermAndVector
{
    private readonly BytesRef term;
    private readonly float[] vector;
    public TermAndVector(BytesRef term, float[] vector)
    {
        this.term = term;
        this.vector = vector;
    }

    public virtual BytesRef GetTerm()
    {
        return this.term;
    }

    public virtual float[] GetVector()
    {
        return this.vector;
    }

    public virtual int Size()
    {
        return vector.Length;
    }

    public virtual void NormalizeVector()
    {
        float vectorLength = 0;
        for (int i = 0; i < vector.Length; i++)
        {
            vectorLength += vector[i] * vector[i];
        }

        vectorLength = (float)(Math.Sqrt(vectorLength));
        for (int i = 0; i < vector.Length; i++)
        {
            vector[i] /= vectorLength;
        }
    }

    public override string ToString()
    {
        StringBuilder builder = new StringBuilder(this.term.Utf8ToString());
        builder.Append(" [");
        if (vector.Length > 0)
        {
            for (int i = 0; i < vector.Length - 1; i++)
            {
                builder.Append(String.Format(Locale.ROOT, "%.3f,", vector[i]));
            }

            builder.Append(String.Format(Locale.ROOT, "%.3f]", vector[vector.Length - 1]));
        }

        return builder.ToString();
    }
}