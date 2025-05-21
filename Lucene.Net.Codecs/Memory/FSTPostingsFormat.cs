using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Lucene912;
using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Codecs.Memory;
public sealed class FSTPostingsFormat : PostingsFormat
{
    public FSTPostingsFormat() : base("FST50")
    {
    }

    public override string ToString()
    {
        return GetName();
    }

    public override FieldsConsumer FieldsConsumer(SegmentWriteState state)
    {
        PostingsWriterBase postingsWriter = new Lucene912PostingsWriter(state);
        bool success = false;
        try
        {
            FieldsConsumer ret = new FSTTermsWriter(state, postingsWriter);
            success = true;
            return ret;
        }
        finally
        {
            if (!success)
            {
                IOUtils.CloseWhileHandlingException(postingsWriter);
            }
        }
    }

    public override FieldsProducer FieldsProducer(SegmentReadState state)
    {
        PostingsReaderBase postingsReader = new Lucene912PostingsReader(state);
        bool success = false;
        try
        {
            FieldsProducer ret = new FSTTermsReader(state, postingsReader);
            success = true;
            return ret;
        }
        finally
        {
            if (!success)
            {
                IOUtils.CloseWhileHandlingException(postingsReader);
            }
        }
    }
}