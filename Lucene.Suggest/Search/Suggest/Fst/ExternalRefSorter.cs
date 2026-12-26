using Lucene.Codecs;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Search.Suggest.Fst;

/// <summary>
/// An implementation of a <see cref="IBytesRefSorter"/> that allows appending <see cref="BytesRef"/>s to an
/// <see cref="OfflineSorter"/> and returns a <see cref="IDisposable"/> <see cref="ByteSequenceIterator"/> that iterates
/// over sequences stored on disk.
/// </summary>
/// <remarks>
/// <para>This API is experimental and might change in incompatible ways in the next release.</para>
/// <para>This API is for internal purposes only and might change in incompatible ways in the next release.</para>
/// </remarks>
public class ExternalRefSorter : IBytesRefSorter, IDisposable
{
    private readonly OfflineSorter sorter;
    private OfflineSorter.ByteSequencesWriter writer;
    private IndexOutput tempOutput;
    private string sortedOutput;

    /// <summary>
    /// Will buffer all sequences to a temporary file and then sort (all on-disk).
    /// </summary>
    public ExternalRefSorter(OfflineSorter sorter)
    {
        this.sorter = sorter;
        this.tempOutput = sorter.Directory.CreateTempOutput(sorter.TempFileNamePrefix, "RefSorterRaw", IOContext.Default);
        this.writer = new OfflineSorter.ByteSequencesWriter(this.tempOutput);
    }

    public virtual void Add(BytesRef utf8)
    {
        if (writer == null)
        {
            throw new InvalidOperationException("Can't append after iterator() has been called and all the input sorted.");
        }

        writer.Write(utf8);
    }

    /// <returns>Returns a <see cref="ByteSequenceIterator"/> that implements <see cref="IBytesRefIterator"/> but is
    ///     also <see cref="IDisposable"/>, ensuring any temporary resources are cleaned up if the iterator is
    ///     either exhausted or closed.</returns>
    public virtual ByteSequenceIterator GetIterator()
    {
        if (sortedOutput == null)
        {
            if (tempOutput == null)
            {
                throw new IOException("The sorter has been closed.");
            }

            CloseWriter();

            // delete temp file after this
            try
            {
                sortedOutput = sorter.Sort(tempOutput.Name);
            }
            finally
            {
                sorter.Directory.DeleteFile(tempOutput.Name);
            }
            tempOutput = null;
        }

        return new ByteSequenceIterator(new OfflineSorter.ByteSequencesReader(sorter.Directory.OpenChecksumInput(sortedOutput), sortedOutput));
    }

    IBytesRefIterator IBytesRefSorter.GetIterator() => GetIterator();

    /// <summary>
    /// Close the writer but leave any sorted output for iteration.
    /// </summary>
    private void CloseWriter()
    {
        if (writer != null)
        {
            CodecUtil.WriteFooter(tempOutput);
            writer.Dispose();
            writer = null;
        }
    }

    /// <summary>
    /// Close the writer and remove any temporary files.
    /// </summary>
    public virtual void Dispose()
    {
        try
        {
            CloseWriter();
        }
        finally
        {
            IOUtils.DeleteFilesIgnoringExceptions(sorter.Directory, tempOutput == null ? null : tempOutput.Name, sortedOutput);
        }
    }

    /// <summary>
    /// Iterates over <see cref="BytesRef"/>s in a file, closes the reader when the iterator is exhausted.
    /// </summary>
    public class ByteSequenceIterator : IBytesRefIterator, IDisposable
    {
        private readonly OfflineSorter.ByteSequencesReader reader;

        internal ByteSequenceIterator(OfflineSorter.ByteSequencesReader reader)
        {
            this.reader = reader;
        }

        public virtual BytesRef Next()
        {
            try
            {
                BytesRef scratch = reader.Next();
                if (scratch == null)
                {
                    Dispose();
                }

                return scratch;
            }
            catch (Exception t)
            {
                IOUtils.CloseWhileSuppressingExceptions(t, reader);
                throw;
            }
        }

        public virtual void Dispose()
        {
            reader.Dispose();
        }
    }

    /// <returns>Return the <see cref="IComparer{T}"/> of the <see cref="OfflineSorter"/> used to sort byte sequences.</returns>
    public virtual IComparer<BytesRef> Comparator => sorter.Comparator;
}
