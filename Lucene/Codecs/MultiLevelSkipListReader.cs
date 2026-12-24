using Lucene.Store;
using Lucene.Util;

namespace Lucene.Codecs;

/// <summary>
/// <para>
/// This abstract class reads skip lists with multiple levels.
/// </para>
/// <para>
/// See <see cref="MultiLevelSkipListWriter"/> for the information about the encoding of the multi level
/// skip lists.
/// </para>
/// <para>
/// Subclasses must implement the abstract method <c>ReadSkipData(int, IndexInput)</c> which
/// defines the actual format of the skip data.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class MultiLevelSkipListReader : IDisposable
{
    /// <summary>
    /// the maximum number of skip levels possible for this index
    /// </summary>
    protected int maxNumberOfSkipLevels;
    /// <summary>
    /// number of levels in this skip list
    /// </summary>
    protected int numberOfSkipLevels;
    private int docCount;
    /// <summary>
    /// skipStream for each level.
    /// </summary>
    private IndexInput[] skipStream;
    /// <summary>
    /// The start pointer of each skip level.
    /// </summary>
    private long[] skipPointer;
    /// <summary>
    /// skipInterval of each level.
    /// </summary>
    private int[] skipInterval;
    /// <summary>
    /// Number of docs skipped per level. It's possible for some values to overflow a signed int, but
    /// this has been accounted for.
    /// </summary>
    private int[] numSkipped;
    /// <summary>
    /// Doc id of current skip entry per level.
    /// </summary>
    protected int[] skipDoc;
    /// <summary>
    /// Doc id of last read skip entry with docId &lt;= target.
    /// </summary>
    private int lastDoc;
    /// <summary>
    /// Child pointer of current skip entry per level.
    /// </summary>
    private long[] childPointer;
    /// <summary>
    /// childPointer of last read skip entry with docId &lt;= target.
    /// </summary>
    private long lastChildPointer;
    private readonly int skipMultiplier;
    /// <summary>
    /// Creates a <c>MultiLevelSkipListReader</c>.
    /// </summary>
    protected MultiLevelSkipListReader(IndexInput skipStream, int maxSkipLevels, int skipInterval, int skipMultiplier)
    {
        this.skipStream = new IndexInput[maxSkipLevels];
        this.skipPointer = new long[maxSkipLevels];
        this.childPointer = new long[maxSkipLevels];
        this.numSkipped = new int[maxSkipLevels];
        this.maxNumberOfSkipLevels = maxSkipLevels;
        this.skipInterval = new int[maxSkipLevels];
        this.skipMultiplier = skipMultiplier;
        this.skipStream[0] = skipStream;
        this.skipInterval[0] = skipInterval;
        for (int i = 1; i < maxSkipLevels; i++)
        {
            // cache skip intervals
            this.skipInterval[i] = this.skipInterval[i - 1] * skipMultiplier;
        }

        skipDoc = new int[maxSkipLevels];
    }

    /// <summary>
    /// Creates a <c>MultiLevelSkipListReader</c>, where <c>skipInterval</c> and <c>skipMultiplier</c> are the same.
    /// </summary>
    protected MultiLevelSkipListReader(IndexInput skipStream, int maxSkipLevels, int skipInterval) : this(skipStream, maxSkipLevels, skipInterval, skipInterval)
    {
    }

    /// <summary>
    /// Returns the id of the doc to which the last call of <see cref="SkipTo(int)"/> has skipped.
    /// </summary>
    public virtual int GetDoc()
    {
        return lastDoc;
    }

    /// <summary>
    /// Skips entries to the first beyond the current whose document number is greater than or equal to
    /// <i>target</i>. Returns the current doc count.
    /// </summary>
    public virtual int SkipTo(int target)
    {
        // walk up the levels until highest level is found that has a skip
        // for this target
        int level = 0;
        while (level < numberOfSkipLevels - 1 && target > skipDoc[level + 1])
        {
            level++;
        }

        while (level >= 0)
        {
            if (target > skipDoc[level])
            {
                if (!LoadNextSkip(level))
                {
                    continue;
                }
            }
            else
            {
                // no more skips on this level, go down one level
                if (level > 0 && lastChildPointer > skipStream[level - 1].GetFilePointer())
                {
                    SeekChild(level - 1);
                }

                level--;
            }
        }

        return numSkipped[0] - skipInterval[0] - 1;
    }

    private bool LoadNextSkip(int level)
    {
        // we have to skip, the target document is greater than the current
        // skip list entry
        SetLastSkipData(level);
        numSkipped[level] += skipInterval[level];
        // numSkipped may overflow a signed int, so compare as unsigned.
        if (Integer.CompareUnsigned(numSkipped[level], docCount) > 0)
        {
            // this skip list is exhausted
            skipDoc[level] = int.MaxValue;
            if (numberOfSkipLevels > level)
                numberOfSkipLevels = level;
            return false;
        }

        // read next skip entry
        skipDoc[level] += ReadSkipData(level, skipStream[level]);
        if (level != 0)
        {
            // read the child pointer if we are not on the leaf level
            childPointer[level] = ReadChildPointer(skipStream[level]) + skipPointer[level - 1];
        }

        return true;
    }

    /// <summary>
    /// Seeks the skip entry on the given level
    /// </summary>
    protected virtual void SeekChild(int level)
    {
        skipStream[level].Seek(lastChildPointer);
        numSkipped[level] = numSkipped[level + 1] - skipInterval[level + 1];
        skipDoc[level] = lastDoc;
        if (level > 0)
        {
            childPointer[level] = ReadChildPointer(skipStream[level]) + skipPointer[level - 1];
        }
    }

    public virtual void Dispose()
    {
        for (int i = 1; i < skipStream.Length; i++)
        {
            if (skipStream[i] != null)
            {
                skipStream[i].Dispose();
            }
        }
    }

    /// <summary>
    /// Initializes the reader, for reuse on a new term.
    /// </summary>
    public virtual void Init(long skipPointer, int df)
    {
        this.skipPointer[0] = skipPointer;
        this.docCount = df;
        if (Asserts.Enabled && !(skipPointer >= 0 && skipPointer <= skipStream[0].Length()))
            throw new InvalidOperationException("invalid skip pointer: " + skipPointer + ", length=" + skipStream[0].Length());
        Arrays.Fill(skipDoc, 0);
        Arrays.Fill(numSkipped, 0);
        Arrays.Fill(childPointer, 0);
        for (int i = 1; i < numberOfSkipLevels; i++)
        {
            skipStream[i] = null;
        }

        LoadSkipLevels();
    }

    /// <summary>
    /// Loads the skip levels
    /// </summary>
    private void LoadSkipLevels()
    {
        if (docCount <= skipInterval[0])
        {
            numberOfSkipLevels = 1;
        }
        else
        {
            numberOfSkipLevels = 1 + MathUtil.Log(docCount / skipInterval[0], skipMultiplier);
        }

        if (numberOfSkipLevels > maxNumberOfSkipLevels)
        {
            numberOfSkipLevels = maxNumberOfSkipLevels;
        }

        skipStream[0].Seek(skipPointer[0]);
        for (int i = numberOfSkipLevels - 1; i > 0; i--)
        {
            // the length of the current level
            long length = ReadLevelLength(skipStream[0]);
            // the start pointer of the current level
            skipPointer[i] = skipStream[0].GetFilePointer();
            // clone this stream, it is already at the start of the current level
            skipStream[i] = skipStream[0].Clone();
            // move base stream beyond the current level
            skipStream[0].Seek(skipStream[0].GetFilePointer() + length);
        }

        // use base stream for the lowest level
        skipPointer[0] = skipStream[0].GetFilePointer();
    }

    /// <summary>
    /// Subclasses must implement the actual skip data encoding in this method.
    /// </summary>
    /// <param name = "level">the level skip data shall be read from</param>
    /// <param name = "skipStream">the skip stream to read from</param>
    protected abstract int ReadSkipData(int level, IndexInput skipStream);
    /// <summary>
    /// read the length of the current level written via <see cref="MultiLevelSkipListWriter.WriteLevelLength(long, IndexOutput)"/>.
    /// </summary>
    /// <param name="skipStream">the IndexInput the length shall be read from</param>
    /// <returns>level length</returns>
    protected virtual long ReadLevelLength(IndexInput skipStream)
    {
        return skipStream.ReadVLong();
    }

    /// <summary>
    /// read the child pointer written via <see cref="MultiLevelSkipListWriter.WriteChildPointer(long, DataOutput)"/>.
    /// </summary>
    /// <param name="skipStream">the IndexInput the child pointer shall be read from</param>
    /// <returns>child pointer</returns>
    protected virtual long ReadChildPointer(IndexInput skipStream)
    {
        return skipStream.ReadVLong();
    }

    /// <summary>
    /// Copies the values of the last read skip entry on this level
    /// </summary>
    protected virtual void SetLastSkipData(int level)
    {
        lastDoc = skipDoc[level];
        lastChildPointer = childPointer[level];
    }
}
