using Lucene.Util;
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

namespace Lucene.Index;
public sealed class MultiFields : Fields
{
    private readonly Fields[] subs;
    private readonly ReaderSlice[] subSlices;
    private readonly ConcurrentDictionary<string, Terms> terms = new ConcurrentDictionary<string, Terms>();
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public MultiFields(Fields[] subs, ReaderSlice[] subSlices)
    {
        this.subs = subs;
        this.subSlices = subSlices;
    }

    public override IEnumerator<string> GetEnumerator()
    {
        IPeekableEnumerator<string>[] subIterators = new IPeekableEnumerator<string>[subs.Length];
        for (int i = 0; i < subs.Length; i++)
        {
            subIterators[i] = subs[i].GetEnumerator().AsPeekable();
        }

        return new MergedIterator<string>(subIterators);
    }

    public override Terms Terms(string field)
    {
        Terms? result = terms.GetValueOrDefault(field);
        if (result != null)
            return result;
        // Lazy init: first time this field is requested, we
        // create & add to terms:
        IList<Terms> subs2 = new List<Terms>();
        IList<ReaderSlice> slices2 = new List<ReaderSlice>();
        // Gather all sub-readers that share this field
        for (int i = 0; i < subs.Length; i++)
        {
            Terms terms = subs[i].Terms(field);
            if (terms != null)
            {
                subs2.Add(terms);
                slices2.Add(subSlices[i]);
            }
        }

        if (subs2.Count != 0)
        {
            result = new MultiTerms(subs2.ToArray<Terms[]>(), slices2.ToArray<ReaderSlice[]>());
            terms.Put(field, result);
        }

        return result;
    }

    public override int Size()
    {
        return -1;
    }
}