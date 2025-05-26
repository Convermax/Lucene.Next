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

namespace Org.Apache.Lucene.Index;
public enum IndexOptions
{
    // NOTE: order is important here; enum ordinals can be used to compare options.
    /// <summary>
    /// Not indexed
    /// </summary>
    NONE,
    /// <summary>
    /// Only documents are indexed: term frequencies and positions are omitted. Phrase and other
    /// positional queries on the field will throw an exception, and scoring will behave as if any term
    /// in the document appears only once.
    /// </summary>
    DOCS,
    /// <summary>
    /// Only documents and term frequencies are indexed: positions are omitted. This enables normal
    /// scoring, except Phrase and other positional queries will throw an exception.
    /// </summary>
    DOCS_AND_FREQS,
    /// <summary>
    /// Indexes documents, frequencies and positions. This is a typical default for full-text search:
    /// full scoring is enabled and positional queries are supported.
    /// </summary>
    DOCS_AND_FREQS_AND_POSITIONS,
    /// <summary>
    /// Indexes documents, frequencies, positions and offsets. Character offsets are encoded alongside
    /// the positions.
    /// </summary>
    DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS
}