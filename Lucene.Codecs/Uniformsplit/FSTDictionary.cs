using J2N;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Fst;

namespace Lucene.Codecs.Uniformsplit;

public class FSTDictionary : IndexDictionary
{
    protected readonly FST<Long> fst;
    protected FSTDictionary(FST<Long> fst)
    {
        this.fst = fst;
    }

    public virtual void Write(Lucene.Store.DataOutput output, BlockEncoder blockEncoder)
    {
        if (blockEncoder == null)
        {
            fst.Save(output, output);
        }
        else
        {
            ByteBuffersDataOutput bytesDataOutput = ByteBuffersDataOutput.NewResettableInstance();
            fst.Save(bytesDataOutput, bytesDataOutput);
            WritableBytes encodedBytes = blockEncoder(bytesDataOutput.ToDataInput(), bytesDataOutput.Size());
            output.WriteVLong(encodedBytes.Size());
            encodedBytes.WriteTo(output);
        }
    }

    /// <summary>
    /// Reads a {@link FSTDictionary} from the provided input.
    /// </summary>
    /// <param name = "blockDecoder">The {@link BlockDecoder} to use for specific decoding; or null if none.</param>
    internal static FSTDictionary Read(Lucene.Store.DataInput input, BlockDecoder blockDecoder, bool isFSTOnHeap)
    {
        Lucene.Store.DataInput fstDataInput;
        if (blockDecoder == null)
        {
            fstDataInput = input;
        }
        else
        {
            long numBytes = input.ReadVLong();
            BytesRef decodedBytes = blockDecoder(input, numBytes);
            fstDataInput = new ByteArrayDataInput(decodedBytes.bytes, 0, decodedBytes.length);
            // OffHeapFSTStore.init() requires a DataInput which is an instance of IndexInput.
            // When the block is decoded we must load the FST on heap.
            isFSTOnHeap = true;
        }

        PositiveIntOutputs fstOutputs = PositiveIntOutputs.GetSingleton();
        FST.FSTMetadata<Long> metadata = FST.ReadMetadata(fstDataInput, fstOutputs);
        FST<Long> fst;
        if (isFSTOnHeap)
        {
            fst = new FST<Long>(metadata, fstDataInput);
        }
        else
        {
            IndexInput indexInput = (IndexInput)(fstDataInput);
            fst = FST.FromFSTReader(metadata, new OffHeapFSTStore<Long>(indexInput, indexInput.GetFilePointer(), metadata));
        }

        return new FSTDictionary(fst);
    }

    public virtual BrowserClass Browser()
    {
        return new BrowserClass(this);
    }

    /// <summary>
    /// Stateful {@link Browser} to seek a term in this {@link FSTDictionary} and get its corresponding
    /// block file pointer in the block file.
    /// </summary>
    public class BrowserClass : IndexDictionary.BrowserInterface
    {
        protected readonly BytesRefFSTEnum<Long> fstEnum;
        public virtual long SeekBlock(BytesRef term)
        {
            BytesRefFSTEnum<Long>.InputOutput<Long> seekFloor = fstEnum.SeekFloor(term);
            return seekFloor == null ? -1 : seekFloor.output;
        }

        private readonly FSTDictionary pclass;
        public BrowserClass(FSTDictionary pclass)
        {
            this.pclass = pclass;
            fstEnum = new BytesRefFSTEnum<Long>(this.pclass.fst);
        }
    }

    /// <summary>
    /// Provides stateful {@link Browser} to seek in the {@link FSTDictionary}.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public class BrowserSupplier/* : IndexDictionary.BrowserSupplier*/
    {
        protected readonly IndexInput dictionaryInput;
        protected readonly BlockDecoder blockDecoder;
        protected readonly bool isFSTOnHeap;
        /// <summary>
        /// Lazy loaded immutable index dictionary FST. The FST is either kept off-heap, or hold in RAM
        /// on-heap.
        /// </summary>
        protected IndexDictionary dictionary;
        public BrowserSupplier(IndexInput dictionaryInput, long dictionaryStartFP, BlockDecoder blockDecoder, bool isFSTOnHeap)
        {
            this.dictionaryInput = dictionaryInput.Clone();
            this.dictionaryInput.Seek(dictionaryStartFP);
            this.blockDecoder = blockDecoder;
            this.isFSTOnHeap = isFSTOnHeap;
        }

        public virtual IndexDictionary.BrowserInterface Get()
        {
            // This double-check idiom does not require the dictionary to be volatile
            // because it is immutable. See section "Double-Checked Locking Immutable Objects"
            // of https://www.cs.umd.edu/~pugh/java/memoryModel/DoubleCheckedLocking.html.
            if (dictionary == null)
            {
                lock (this)
                {
                    if (dictionary == null)
                    {
                        dictionary = Read(dictionaryInput, blockDecoder, isFSTOnHeap);
                    }
                }
            }

            return dictionary.Browser();
        }
    }

    /// <summary>
    /// Builds an immutable {@link FSTDictionary}.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public class Builder : IndexDictionary.Builder
    {
        protected readonly FSTCompiler<Long> fstCompiler;
        protected readonly IntsRefBuilder scratchInts;
        public Builder()
        {
            PositiveIntOutputs outputs = PositiveIntOutputs.GetSingleton();
            fstCompiler = new FSTCompiler.Builder<Long>(FST.INPUT_TYPE.BYTE1, outputs).Build();
            scratchInts = new IntsRefBuilder();
        }

        public virtual void Add(BytesRef blockKey, long blockFilePointer)
        {
            fstCompiler.Add(Util.Fst.Util.ToIntsRef(blockKey, scratchInts), blockFilePointer);
        }

        public virtual FSTDictionary Build()
        {
            return new FSTDictionary(FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader()));
        }

        Lucene.Codecs.Uniformsplit.IndexDictionary Lucene.Codecs.Uniformsplit.IndexDictionary.Builder.Build()
        {
            return Build();
        }
    }

    Lucene.Codecs.Uniformsplit.IndexDictionary.BrowserInterface Lucene.Codecs.Uniformsplit.IndexDictionary.Browser()
    {
        return Browser();
    }
}
