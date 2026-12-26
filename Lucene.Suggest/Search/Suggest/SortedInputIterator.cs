using System.Globalization;
using Lucene.Codecs;
using Lucene.Store;
using Lucene.Util;
using ByteSequencesReader = Lucene.Util.OfflineSorter.ByteSequencesReader;
using ByteSequencesWriter = Lucene.Util.OfflineSorter.ByteSequencesWriter;

namespace Lucene.Search.Suggest;

/// <summary>
/// This wrapper buffers incoming elements and makes sure they are sorted based on given comparator.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class SortedInputIterator : IInputIterator
{
    private readonly IInputIterator source;
    private IndexOutput tempInput;
    private string tempSortedFileName;
    private readonly ByteSequencesReader reader;
    private readonly IComparer<BytesRef> comparator;
    private readonly bool hasPayloads;
    private readonly bool hasContexts;
    private readonly Directory tempDir;
    private readonly string tempFileNamePrefix;
    private bool done = false;

    private long weight;
    private BytesRef payload = new BytesRef();
    private HashSet<BytesRef> contexts = null;

    /// <summary>
    /// Creates a new sorted wrapper, using <see cref="Lucene.Support.Comparator.NaturalOrder{T}">natural order</see> for
    /// sorting.
    /// </summary>
    public SortedInputIterator(Directory tempDir, string tempFileNamePrefix, IInputIterator source) : this(tempDir, tempFileNamePrefix, source, Comparer<BytesRef>.Default)
    {
    }

    /// <summary>
    /// Creates a new sorted wrapper, sorting by BytesRef (ascending) then cost (ascending).
    /// </summary>
    public SortedInputIterator(Directory tempDir, string tempFileNamePrefix, IInputIterator source, IComparer<BytesRef> comparator)
    {
        this.hasPayloads = source.HasPayloads();
        this.hasContexts = source.HasContexts();
        this.source = source;
        this.comparator = comparator;
        this.tempDir = tempDir;
        this.tempFileNamePrefix = tempFileNamePrefix;
        this.tieBreakByCostComparator = new AnonymousComparator(this);
        this.reader = Sort();
    }

    public virtual BytesRef Next()
    {
        if (done)
        {
            return null;
        }

        try
        {
            ByteArrayDataInput input = new ByteArrayDataInput();
            BytesRef bytes = reader.Next();
            if (bytes != null)
            {
                weight = Decode(bytes, input);
                if (hasPayloads)
                {
                    payload = DecodePayload(bytes, input);
                }

                if (hasContexts)
                {
                    contexts = DecodeContexts(bytes, input);
                }

                return bytes;
            }
        }
        catch (Exception t)
        {
            done = true;
            try
            {
                Dispose();
            }
            catch (Exception suppressed)
            {
                t.AddSuppressed(suppressed);
            }
            throw;
        }

        done = true;
        Dispose();
        return null;
    }

    public virtual long Weight()
    {
        return weight;
    }

    public virtual BytesRef Payload()
    {
        if (hasPayloads)
        {
            return payload;
        }

        return null;
    }

    public virtual bool HasPayloads()
    {
        return hasPayloads;
    }

    public virtual HashSet<BytesRef> Contexts()
    {
        return contexts;
    }

    public virtual bool HasContexts()
    {
        return hasContexts;
    }

    /// <summary>
    /// Sortes by BytesRef (ascending) then cost (ascending).
    /// </summary>
    private readonly IComparer<BytesRef> tieBreakByCostComparator;

    private sealed class AnonymousComparator(SortedInputIterator pclass) : IComparer<BytesRef>
    {
        private readonly BytesRef leftScratch = new BytesRef();
        private readonly BytesRef rightScratch = new BytesRef();
        private readonly ByteArrayDataInput input = new ByteArrayDataInput();

        public int Compare(BytesRef left, BytesRef right)
        {
            // Make shallow copy in case decode changes the BytesRef:
            if (Asserts.Enabled && !(left != right))
                throw new InvalidOperationException("left!=right");
            leftScratch.Bytes = left.Bytes;
            leftScratch.Offset = left.Offset;
            leftScratch.Length = left.Length;
            rightScratch.Bytes = right.Bytes;
            rightScratch.Offset = right.Offset;
            rightScratch.Length = right.Length;
            long leftCost = pclass.Decode(leftScratch, input);
            long rightCost = pclass.Decode(rightScratch, input);
            if (pclass.hasPayloads)
            {
                pclass.DecodePayload(leftScratch, input);
                pclass.DecodePayload(rightScratch, input);
            }

            if (pclass.hasContexts)
            {
                pclass.DecodeContexts(leftScratch, input);
                pclass.DecodeContexts(rightScratch, input);
            }

            int cmp = pclass.comparator.Compare(leftScratch, rightScratch);
            if (cmp != 0)
            {
                return cmp;
            }

            return leftCost.CompareTo(rightCost);
        }
    }

    private ByteSequencesReader Sort()
    {
        OfflineSorter sorter = new OfflineSorter(tempDir, tempFileNamePrefix, tieBreakByCostComparator);
        tempInput = tempDir.CreateTempOutput(tempFileNamePrefix, "input", IOContext.Default);

        using (OfflineSorter.ByteSequencesWriter writer = new OfflineSorter.ByteSequencesWriter(tempInput))
        {
            BytesRef spare;
            byte[] buffer = new byte[0];
            ByteArrayDataOutput output = new ByteArrayDataOutput(buffer);

            while ((spare = source.Next()) != null)
            {
                Encode(writer, output, buffer, spare, source.Payload(), source.Contexts(), source.Weight());
            }

            CodecUtil.WriteFooter(tempInput);
        }

        tempSortedFileName = sorter.Sort(tempInput.Name);
        return new OfflineSorter.ByteSequencesReader(tempDir.OpenChecksumInput(tempSortedFileName), tempSortedFileName);
    }

    private void Dispose()
    {
        try
        {
            IOUtils.Dispose(reader);
        }
        finally
        {
            IOUtils.DeleteFilesIgnoringExceptions(tempDir, tempInput == null ? null : tempInput.Name, tempSortedFileName);
        }
    }

    /// <summary>
    /// encodes an entry (bytes+(contexts)+(payload)+weight) to the provided writer
    /// </summary>
    protected virtual void Encode(ByteSequencesWriter writer, ByteArrayDataOutput output, byte[] buffer, BytesRef spare, BytesRef payload, HashSet<BytesRef> contexts, long weight)
    {
        int requiredLength = spare.Length + 8 + ((hasPayloads) ? 2 + payload.Length : 0);
        if (hasContexts)
        {
            foreach (BytesRef ctx in contexts)
            {
                requiredLength += 2 + ctx.Length;
            }

            requiredLength += 2; // for length of contexts
        }

        if (requiredLength >= buffer.Length)
        {
            buffer = ArrayUtil.Grow(buffer, requiredLength);
        }

        output.Reset(buffer);
        output.WriteBytes(spare.Bytes, spare.Offset, spare.Length);
        if (hasContexts)
        {
            foreach (BytesRef ctx in contexts)
            {
                output.WriteBytes(ctx.Bytes, ctx.Offset, ctx.Length);
                output.WriteShort((short)ctx.Length);
            }

            output.WriteShort((short)contexts.Count);
        }

        if (hasPayloads)
        {
            output.WriteBytes(payload.Bytes, payload.Offset, payload.Length);
            output.WriteShort((short)payload.Length);
        }

        output.WriteLong(weight);
        writer.Write(buffer, 0, output.Position);
    }

    /// <summary>
    /// decodes the weight at the current position
    /// </summary>
    protected virtual long Decode(BytesRef scratch, ByteArrayDataInput tmpInput)
    {
        tmpInput.Reset(scratch.Bytes, scratch.Offset, scratch.Length);
        tmpInput.SkipBytes(scratch.Length - 8); // suggestion
        scratch.Length -= sizeof(long); // long
        return tmpInput.ReadLong();
    }

    /// <summary>
    /// decodes the contexts at the current position
    /// </summary>
    protected virtual HashSet<BytesRef> DecodeContexts(BytesRef scratch, ByteArrayDataInput tmpInput)
    {
        tmpInput.Reset(scratch.Bytes, scratch.Offset, scratch.Length);
        tmpInput.SkipBytes(scratch.Length - 2); // skip to context set size
        short ctxSetSize = tmpInput.ReadShort();
        scratch.Length -= 2;
        HashSet<BytesRef> contextSet = new HashSet<BytesRef>();
        for (short i = 0; i < ctxSetSize; i++)
        {
            tmpInput.Position = scratch.Offset + scratch.Length - 2;
            short curContextLength = tmpInput.ReadShort();
            scratch.Length -= 2;
            tmpInput.Position = scratch.Offset + scratch.Length - curContextLength;
            BytesRef contextSpare = new BytesRef(curContextLength);
            tmpInput.ReadBytes(contextSpare.Bytes, 0, curContextLength);
            contextSpare.Length = curContextLength;
            contextSet.Add(contextSpare);
            scratch.Length -= curContextLength;
        }

        return contextSet;
    }

    /// <summary>
    /// decodes the payload at the current position
    /// </summary>
    protected virtual BytesRef DecodePayload(BytesRef scratch, ByteArrayDataInput tmpInput)
    {
        tmpInput.Reset(scratch.Bytes, scratch.Offset, scratch.Length);
        tmpInput.SkipBytes(scratch.Length - 2); // skip to payload size
        short payloadLength = tmpInput.ReadShort(); // read payload size
        if (Asserts.Enabled && !(payloadLength >= 0))
            throw new InvalidOperationException(payloadLength.ToString(CultureInfo.InvariantCulture));
        tmpInput.Position = scratch.Offset + scratch.Length - 2 - payloadLength; // setPosition to start of payload
        BytesRef payloadScratch = new BytesRef(payloadLength);
        tmpInput.ReadBytes(payloadScratch.Bytes, 0, payloadLength); // read payload
        payloadScratch.Length = payloadLength;
        scratch.Length -= 2; // payload length info (short)
        scratch.Length -= payloadLength; // payload
        return payloadScratch;
    }
}
