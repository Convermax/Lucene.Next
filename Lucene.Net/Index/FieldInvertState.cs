using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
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
public sealed class FieldInvertState
{
    internal readonly int indexCreatedVersionMajor;
    internal readonly string name;
    internal readonly IndexOptions indexOptions;
    internal int position;
    internal int length;
    internal int numOverlap;
    internal int offset;
    internal int maxTermFrequency;
    internal int uniqueTermCount;
    // we must track these across field instances (multi-valued case)
    internal int lastStartOffset = 0;
    internal int lastPosition = 0;
    internal AttributeSource attributeSource;
    internal OffsetAttribute offsetAttribute;
    internal PositionIncrementAttribute posIncrAttribute;
    internal PayloadAttribute payloadAttribute;
    internal TermToBytesRefAttribute termAttribute;
    internal TermFrequencyAttribute termFreqAttribute;
    /// <summary>
    /// Creates {code FieldInvertState} for the specified field name.
    /// </summary>
    public FieldInvertState(int indexCreatedVersionMajor, string name, IndexOptions indexOptions)
    {
        this.indexCreatedVersionMajor = indexCreatedVersionMajor;
        this.name = name;
        this.indexOptions = indexOptions;
    }

    /// <summary>
    /// Creates {code FieldInvertState} for the specified field name and values for all fields.
    /// </summary>
    public FieldInvertState(int indexCreatedVersionMajor, string name, IndexOptions indexOptions, int position, int length, int numOverlap, int offset, int maxTermFrequency, int uniqueTermCount) : this(indexCreatedVersionMajor, name, indexOptions)
    {
        this.position = position;
        this.length = length;
        this.numOverlap = numOverlap;
        this.offset = offset;
        this.maxTermFrequency = maxTermFrequency;
        this.uniqueTermCount = uniqueTermCount;
    }

    /// <summary>
    /// Re-initialize the state
    /// </summary>
    internal void Reset()
    {
        position = -1;
        length = 0;
        numOverlap = 0;
        offset = 0;
        maxTermFrequency = 0;
        uniqueTermCount = 0;
        lastStartOffset = 0;
        lastPosition = 0;
    }

    // TODO: better name?
    /// <summary>
    /// Sets attributeSource to a new instance.
    /// </summary>
    internal void SetAttributeSource(AttributeSource attributeSource)
    {
        if (this.attributeSource != attributeSource)
        {
            this.attributeSource = attributeSource;
            if (attributeSource == null)
            {
                termAttribute = null;
                termFreqAttribute = null;
                posIncrAttribute = null;
                offsetAttribute = null;
                payloadAttribute = null;
            }
            else
            {
                termAttribute = attributeSource.GetAttribute<TermToBytesRefAttribute>(typeof(TermToBytesRefAttribute));
                termFreqAttribute = attributeSource.AddAttribute<TermFrequencyAttribute>(typeof(TermFrequencyAttribute));
                posIncrAttribute = attributeSource.AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
                offsetAttribute = attributeSource.AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
                payloadAttribute = attributeSource.GetAttribute<PayloadAttribute>(typeof(PayloadAttribute));
            }
        }
    }

    /// <summary>
    /// Get the last processed term position.
    /// </summary>
    /// <returns>the position</returns>
    public int GetPosition()
    {
        return position;
    }

    /// <summary>
    /// Get total number of terms in this field.
    /// </summary>
    /// <returns>the length</returns>
    public int GetLength()
    {
        return length;
    }

    /// <summary>
    /// Set length value.
    /// </summary>
    public void SetLength(int length)
    {
        this.length = length;
    }

    /// <summary>
    /// Get the number of terms with <code>positionIncrement == 0</code>.
    /// </summary>
    /// <returns>the numOverlap</returns>
    public int GetNumOverlap()
    {
        return numOverlap;
    }

    /// <summary>
    /// Set number of terms with {@code positionIncrement == 0}.
    /// </summary>
    public void SetNumOverlap(int numOverlap)
    {
        this.numOverlap = numOverlap;
    }

    /// <summary>
    /// Get end offset of the last processed term.
    /// </summary>
    /// <returns>the offset</returns>
    public int GetOffset()
    {
        return offset;
    }

    /// <summary>
    /// Get the maximum term-frequency encountered for any term in the field. A field containing "the
    /// quick brown fox jumps over the lazy dog" would have a value of 2, because "the" appears twice.
    /// </summary>
    public int GetMaxTermFrequency()
    {
        return maxTermFrequency;
    }

    /// <summary>
    /// Return the number of unique terms encountered in this field.
    /// </summary>
    public int GetUniqueTermCount()
    {
        return uniqueTermCount;
    }

    /// <summary>
    /// Returns the {@link AttributeSource} from the {@link TokenStream} that provided the indexed
    /// tokens for this field.
    /// </summary>
    public AttributeSource GetAttributeSource()
    {
        return attributeSource;
    }

    /// <summary>
    /// Return the field's name
    /// </summary>
    public string GetName()
    {
        return name;
    }

    /// <summary>
    /// Return the version that was used to create the index, or 6 if it was created before 7.0.
    /// </summary>
    public int GetIndexCreatedVersionMajor()
    {
        return indexCreatedVersionMajor;
    }

    /// <summary>
    /// Get the index options for this field
    /// </summary>
    public IndexOptions GetIndexOptions()
    {
        return indexOptions;
    }
}