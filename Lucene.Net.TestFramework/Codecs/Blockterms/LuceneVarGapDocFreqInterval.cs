using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Blockterms;
using Org.Apache.Lucene.Codecs.Lucene912;
using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Tests.Codecs.Blockterms;
public sealed class LuceneVarGapDocFreqInterval : PostingsFormat
{
    internal readonly int termIndexInterval;
    internal readonly int docFreqThreshold;
    public LuceneVarGapDocFreqInterval() : this(1000000, FixedGapTermsIndexWriter.DEFAULT_TERM_INDEX_INTERVAL)
    {
    }

    public LuceneVarGapDocFreqInterval(int docFreqThreshold, int termIndexInterval) : base("LuceneVarGapDocFreqInterval")
    {
        this.termIndexInterval = termIndexInterval;
        this.docFreqThreshold = docFreqThreshold;
    }

    public override FieldsConsumer FieldsConsumer(SegmentWriteState state)
    {
        PostingsWriterBase docs = new Lucene912PostingsWriter(state);
        // TODO: should we make the terms index more easily
        // pluggable?  Ie so that this codec would record which
        // index impl was used, and switch on loading?
        // Or... you must make a new Codec for this?
        TermsIndexWriterBase indexWriter;
        bool success = false;
        try
        {
            indexWriter = new VariableGapTermsIndexWriter(state, new VariableGapTermsIndexWriter.EveryNOrDocFreqTermSelector(docFreqThreshold, termIndexInterval));
            success = true;
        }
        finally
        {
            if (!success)
            {
                docs.Dispose();
            }
        }

        success = false;
        try
        {
            // Must use BlockTermsWriter (not BlockTree) because
            // BlockTree doens't support ords (yet)...
            FieldsConsumer ret = new BlockTermsWriter(indexWriter, state, docs);
            success = true;
            return ret;
        }
        finally
        {
            if (!success)
            {
                try
                {
                    docs.Dispose();
                }
                finally
                {
                    indexWriter.Dispose();
                }
            }
        }
    }

    public override FieldsProducer FieldsProducer(SegmentReadState state)
    {
        PostingsReaderBase postings = new Lucene912PostingsReader(state);
        TermsIndexReaderBase indexReader;
        bool success = false;
        try
        {
            indexReader = new VariableGapTermsIndexReader(state);
            success = true;
        }
        finally
        {
            if (!success)
            {
                postings.Dispose();
            }
        }

        success = false;
        try
        {
            FieldsProducer ret = new BlockTermsReader(indexReader, postings, state);
            success = true;
            return ret;
        }
        finally
        {
            if (!success)
            {
                try
                {
                    postings.Dispose();
                }
                finally
                {
                    indexReader.Dispose();
                }
            }
        }
    }

    /// <summary>
    /// Extension of freq postings file
    /// </summary>
    internal static readonly string FREQ_EXTENSION = "frq";
    /// <summary>
    /// Extension of prox postings file
    /// </summary>
    internal static readonly string PROX_EXTENSION = "prx";
}