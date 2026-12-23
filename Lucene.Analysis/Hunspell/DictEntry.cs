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

namespace Lucene.Analysis.Hunspell;
public abstract class DictEntry
{
    private readonly string stem;
    internal DictEntry(string stem)
    {
        this.stem = stem;
    }

    public override string ToString()
    {
        string result = stem;
        string flags = GetFlags();
        if (!flags.IsEmpty())
        {
            result += "/" + flags;
        }

        string morph = GetMorphologicalData();
        if (!morph.IsEmpty())
        {
            result += " " + morph;
        }

        return result;
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (!(o is DictEntry that))
            return false;
        return stem.Equals(that.stem) && GetMorphologicalData().Equals(that.GetMorphologicalData()) && GetFlags().Equals(that.GetFlags());
    }

    public override int GetHashCode()
    {
        return Objects.Hash(stem, GetFlags(), GetMorphologicalData());
    }

    /// <summary>
    /// </summary>
    /// <returns>the stem word in the dictionary</returns>
    public virtual string GetStem()
    {
        return stem;
    }

    /// <summary>
    /// </summary>
    /// <returns>the flags associated with the dictionary entry, encoded in the same format as in the
    ///     *.dic file, but possibly in a different order</returns>
    public abstract string GetFlags();
    /// <summary>
    /// </summary>
    /// <returns>morphological fields (of {@code kk:vvvvvv} form, sorted, space-separated, excluding
    ///     {@code ph:}) associated with the homonym at the given entry index, or an empty string</returns>
    public abstract string GetMorphologicalData();
    /// <summary>
    /// </summary>
    /// <param name = "key">the key in the form {@code kk:} by which to filter the morphological fields</param>
    /// <returns>the values (of {@code vvvvvv} form) of morphological fields with the given key
    ///     associated with the homonym at the given entry index</returns>
    public virtual IList<string> GetMorphologicalValues(string key)
    {
        if (Asserts.Enabled && !(key.Length == 3 && key.CharAt(2) == ':'))
            throw new InvalidOperationException("A morphological data key should consist of two letters followed by a semicolon, found: " + key);
        string data = GetMorphologicalData();
        if (data.IsEmpty() || !data.Contains(key))
            return Collections.EmptyList<string>();
        return DummyArrays.Stream(data.SplitJava(" ")).Filter(((s) => s.StartsWith(key, StringComparison.Ordinal))).Map(((s) => s.Substring(3))).ToList();
    }

    internal static DictEntry Create(string stem, string flags)
    {
        return new AnonymousDictEntry(stem, flags);
    }

    private sealed class AnonymousDictEntry : DictEntry
    {
        public override string GetFlags()
        {
            return flags;
        }

        public override string GetMorphologicalData()
        {
            return "";
        }

        private readonly string stem;
        private readonly string flags;
        public AnonymousDictEntry(string stem, string flags) : base(stem)
        {
            this.stem = stem;
            this.flags = flags;
        }
    }
}