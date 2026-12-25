using Lucene.Index;

namespace Lucene.Codecs.SimpleText;

/// <summary>
/// <para>
/// plain-text norms format.
/// </para>
/// <para>
/// <b>FOR RECREATIONAL USE ONLY</b>
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class SimpleTextNormsFormat : NormsFormat
{
    private static readonly string NormsSegExtension = "len";
    public override NormsConsumer GetNormsConsumer(SegmentWriteState state)
    {
        return new SimpleTextNormsConsumer(state);
    }

    public override NormsProducer GetNormsProducer(SegmentReadState state)
    {
        return new SimpleTextNormsProducer(state);
    }

    /// <summary>
    /// <para>
    /// Reads plain-text norms.
    /// </para>
    /// <para>
    /// <b>FOR RECREATIONAL USE ONLY</b>
    /// </para>
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public class SimpleTextNormsProducer : NormsProducer
    {
        private readonly SimpleTextDocValuesReader impl;
        public SimpleTextNormsProducer(SegmentReadState state)
        {
            // All we do is change the extension from .dat -> .len;
            // otherwise this is a normal simple doc values file:
            impl = new SimpleTextDocValuesReader(state, NormsSegExtension);
        }

        public override NumericDocValues GetNorms(FieldInfo field)
        {
            return impl.GetNumeric(field);
        }

        public override void Dispose()
        {
            impl.Dispose();
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            impl.CheckIntegrity(merge);
        }

        public override string ToString()
        {
            return GetType().GetSimpleName() + "(" + impl + ")";
        }
    }

    /// <summary>
    /// <para>
    /// Writes plain-text norms.
    /// </para>
    /// <para>
    /// <b>FOR RECREATIONAL USE ONLY</b>
    /// </para>
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public class SimpleTextNormsConsumer : NormsConsumer
    {
        private readonly SimpleTextDocValuesWriter impl;
        public SimpleTextNormsConsumer(SegmentWriteState state)
        {
            // All we do is change the extension from .dat -> .len;
            // otherwise this is a normal simple doc values file:
            impl = new SimpleTextDocValuesWriter(state, NormsSegExtension);
        }

        public override void AddNormsField(FieldInfo field, NormsProducer normsProducer)
        {
            impl.AddNumericField(field, new AnonymousEmptyDocValuesProducer(normsProducer));
        }

        private sealed class AnonymousEmptyDocValuesProducer : EmptyDocValuesProducer
        {
            private NormsProducer normsProducer;

            public AnonymousEmptyDocValuesProducer(NormsProducer normsProducer)
            {
                this.normsProducer = normsProducer;
            }

            public override NumericDocValues GetNumeric(FieldInfo field)
            {
                return normsProducer.GetNorms(field);
            }
        }

        public override void Dispose()
        {
            impl.Dispose();
        }
    }
}
