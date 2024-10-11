using Lucene.Store;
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

namespace Lucene.Codecs.Uniformsplit;
public interface IndexDictionary
{
    /// <summary>
    /// Writes this dictionary to the provided output.
    /// </summary>
    /// <param name = "blockEncoder">The {@link BlockEncoder} for specific encoding of this index dictionary; or
    ///     null if none.</param>
    void Write(Lucene.Store.DataOutput output, BlockEncoder blockEncoder);
    /// <summary>
    /// Creates a new {@link IndexDictionary.Browser}.
    /// </summary>
    BrowserInterface Browser();
    /// <summary>
    /// Builds an immutable {@link IndexDictionary}.
    /// </summary>
    public interface Builder
    {
        /// <summary>
        /// Adds a [block key - block file pointer] entry to the dictionary.
        /// 
        /// <p>The Uniform Split technique adds block keys in the dictionary. See {@link BlockReader} and
        /// {@link TermBytes} for more info about block key and minimal distinguishing prefix (MDP).
        /// 
        /// <p>All block keys are added in strictly increasing order of the block file pointers, this
        /// allows long encoding optimizations such as with {@link
        /// org.apache.lucene.util.fst.PositiveIntOutputs} for {@link org.apache.lucene.util.fst.FST}.
        /// </summary>
        /// <param name = "blockKey">The block key which is the minimal distinguishing prefix (MDP) of the first
        ///     term of a block.</param>
        /// <param name = "blockFilePointer">Non-negative file pointer to the start of the block in the block
        ///     file.</param>
        void Add(BytesRef blockKey, long blockFilePointer);
        /// <summary>
        /// Builds the immutable {@link IndexDictionary} for the added entries.
        /// </summary>
        IndexDictionary Build();
    }

    /// <summary>
    /// Stateful {@link IndexDictionary.Browser} to seek a term in this {@link IndexDictionary} and get
    /// its corresponding block file pointer in the block file.
    /// </summary>
    public interface BrowserInterface
    {
        /// <summary>
        /// Seeks the given term in the {@link IndexDictionary} and returns its corresponding block file
        /// pointer.
        /// </summary>
        /// <returns>The block file pointer corresponding to the term if it matches exactly a block key in
        ///     the dictionary. Otherwise the floor block key, which is the greatest block key present in
        ///     the dictionary that is alphabetically preceding the searched term. Otherwise {@code -1}
        ///     if there is no floor block key because the searched term precedes alphabetically the
        ///     first block key of the dictionary.</returns>
        long SeekBlock(BytesRef term);
    }

    /// <summary>
    /// Supplier for a new stateful {@link Browser} created on the immutable {@link IndexDictionary}.
    /// 
    /// <p>The immutable {@link IndexDictionary} is lazy loaded thread safely. This lazy loading allows
    /// us to load it only when {@link org.apache.lucene.index.TermsEnum#seekCeil} or {@link
    /// org.apache.lucene.index.TermsEnum#seekExact} are called (it is not loaded for a direct
    /// all-terms enumeration).
    /// </summary>
    public delegate BrowserInterface BrowserSupplier();
    //public interface BrowserSupplier : IOSupplier<BrowserInterface>
    //{
    //}
}