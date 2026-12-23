using Lucene.Index;
using Lucene.Search;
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

namespace Lucene.Codecs;
public abstract class KnnVectorsFormat : NamedSPILoader<KnnVectorsFormat>.NamedSPI
{
    /// <summary>
    /// The maximum number of vector dimensions
    /// </summary>
    public static readonly int DEFAULT_MAX_DIMENSIONS = 1024;
    /// <summary>
    /// This static holder class prevents classloading deadlock by delaying init of doc values formats
    /// until needed.
    /// </summary>
    private sealed class Holder
    {
        private static readonly NamedSPILoader<KnnVectorsFormat> LOADER = new NamedSPILoader<KnnVectorsFormat>(typeof(KnnVectorsFormat));
        private Holder()
        {
        }

        internal static NamedSPILoader<KnnVectorsFormat> GetLoader()
        {
            if (LOADER == null)
            {
                throw new InvalidOperationException("You tried to lookup a KnnVectorsFormat name before all formats could be initialized. " + "This likely happens if you call KnnVectorsFormat#forName from a KnnVectorsFormat's ctor.");
            }

            return LOADER;
        }
    }

    private readonly string name;
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected KnnVectorsFormat(string name)
    {
        NamedSPILoader<KnnVectorsFormat>.CheckServiceName(name);
        this.name = name;
    }

    public virtual string GetName()
    {
        return name;
    }

    /// <summary>
    /// Reloads the KnnVectorsFormat list from the given {@link ClassLoader}.
    /// 
    /// <p><b>NOTE:</b> Only new KnnVectorsFormat are added, existing ones are never removed or
    /// replaced.
    /// 
    /// <p><em>This method is expensive and should only be called for discovery of new KnnVectorsFormat
    /// on the given classpath/classloader!</em>
    /// </summary>
    public static void ReloadKnnVectorsFormat(ClassLoader classloader)
    {
        Holder.GetLoader().Reload(classloader);
    }

    /// <summary>
    /// looks up a format by name
    /// </summary>
    public static KnnVectorsFormat ForName(string name)
    {
        return Holder.GetLoader().Lookup(name);
    }

    /// <summary>
    /// returns a list of all available format names
    /// </summary>
    public static ISet<string> AvailableKnnVectorsFormats()
    {
        return Holder.GetLoader().AvailableServices();
    }

    /// <summary>
    /// Returns a {@link KnnVectorsWriter} to write the vectors to the index.
    /// </summary>
    public abstract KnnVectorsWriter FieldsWriter(SegmentWriteState state);
    /// <summary>
    /// Returns a {@link KnnVectorsReader} to read the vectors from the index.
    /// </summary>
    public abstract KnnVectorsReader FieldsReader(SegmentReadState state);
    /// <summary>
    /// Returns the maximum number of vector dimensions supported by this codec for the given field
    /// name
    /// 
    /// <p>Codecs implement this method to specify the maximum number of dimensions they support.
    /// </summary>
    /// <param name = "fieldName">the field name</param>
    /// <returns>the maximum number of vector dimensions.</returns>
    public abstract int GetMaxDimensions(string fieldName);
    /// <summary>
    /// EMPTY throws an exception when written. It acts as a sentinel indicating a Codec that does not
    /// support vectors.
    /// </summary>
    public static readonly KnnVectorsFormat EMPTY = new AnonymousKnnVectorsFormat("EMPTY");
    private sealed class AnonymousKnnVectorsReader : KnnVectorsReader
    {
        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
        }

        public override FloatVectorValues GetFloatVectorValues(string field)
        {
            throw new NotSupportedException();
        }

        public override ByteVectorValues GetByteVectorValues(string field)
        {
            throw new NotSupportedException();
        }

        public override Float16VectorValues GetFloat16VectorValues(string field)
        {
            throw new NotSupportedException();
        }

        public override void Search(string field, float[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            throw new NotSupportedException();
        }

        public override void Search(string field, byte[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            throw new NotSupportedException();
        }

        public override void Search(string field, short[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            throw new NotSupportedException();
        }

        public override Dictionary<string, long> GetOffHeapByteSize(FieldInfo fieldInfo)
        {
            return Map.Of<string, long>();
        }

        public override int GetVectorCount(FieldInfo fieldInfo)
        {
            throw new NotSupportedException();
        }

        public override void Dispose()
        {
        }
    }

    private sealed class AnonymousKnnVectorsFormat : KnnVectorsFormat
    {
        public AnonymousKnnVectorsFormat(string arg) : base(arg)
        {

        }
        public override KnnVectorsWriter FieldsWriter(SegmentWriteState state)
        {
            throw new NotSupportedException("Attempt to write EMPTY vector values");
        }

        public override KnnVectorsReader FieldsReader(SegmentReadState state)
        {
            return new AnonymousKnnVectorsReader();
        }

        public override int GetMaxDimensions(string fieldName)
        {
            return 0;
        }
    }
}