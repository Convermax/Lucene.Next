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

namespace Org.Apache.Lucene.Codecs;
public abstract class NormsFormat
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected NormsFormat()
    {
    }

    /// <summary>
    /// Returns a {@link NormsConsumer} to write norms to the index.
    /// </summary>
    public abstract NormsConsumer NormsConsumer(SegmentWriteState state);
    /// <summary>
    /// Returns a {@link NormsProducer} to read norms from the index.
    /// 
    /// <p>NOTE: by the time this call returns, it must hold open any files it will need to use; else,
    /// those files may be deleted. Additionally, required files may be deleted during the execution of
    /// this call before there is a chance to open them. Under these circumstances an IOException
    /// should be thrown by the implementation. IOExceptions are expected and will automatically cause
    /// a retry of the segment opening logic with the newly revised segments.
    /// </summary>
    public abstract NormsProducer NormsProducer(SegmentReadState state);
}