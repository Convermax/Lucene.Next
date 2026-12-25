using System.Text;
using Lucene.Codecs;
using Lucene.Store;
using Lucene.Util;
using static Lucene.Util.OfflineSorter;

namespace Lucene.Analysis.Hunspell;

/// <summary>
/// The strategy defining how a Hunspell dictionary should be loaded, with different tradeoffs. The
/// entries should be sorted in a special way, and this can be done either in-memory (faster, but
/// temporarily allocating more memory) or using disk (slower, but not needing much memory).
/// </summary>
/// <remarks>
/// <para>See <c>Offline(Directory, string)</c></para>
/// <para>See <c>InMemory()</c></para>
/// </remarks>
public abstract class SortingStrategy
{
    internal abstract IEntryAccumulator Start { get; }
    internal interface IEntryAccumulator
    {
        void AddEntry(string entry);
        IEntrySupplier FinishAndSort();
    }

    internal interface IEntrySupplier : IDisposable
    {
        int WordCount();
        /// <summary>
        /// The next line or <c>null</c> if the end is reached
        /// </summary>
        string Next();
    }

    /// <summary>
    /// An "offline" strategy that creates temporary files in the given directory and uses them for
    /// sorting with <see cref="OfflineSorter"/>. It's slower than <see cref="InMemory()"/>, but doesn't need to
    /// load the entire dictionary into memory.
    /// </summary>
    public static SortingStrategy Offline(Directory tempDir, string tempFileNamePrefix)
    {
        return new AnonymousSortingStrategy(tempDir, tempFileNamePrefix);
    }

    private sealed class AnonymousEntrySupplier : IEntrySupplier
    {
        public int WordCount()
        {
            return aclass.wordCount;
        }

        public string Next()
        {
            BytesRef scratch = reader.Next();
            if (scratch == null)
            {
                return null;
            }

            return scratch.Utf8ToString();
        }

        public void Dispose()
        {
            reader.Dispose();
            tempDir.DeleteFile(sortedFile);
        }

        private readonly AnonymousEntryAccumulator aclass;
        private readonly OfflineSorter.ByteSequencesReader reader;
        private readonly string sortedFile;
        private readonly Directory tempDir;

        public AnonymousEntrySupplier(AnonymousEntryAccumulator aclass, OfflineSorter.ByteSequencesReader reader, string sortedFile, Directory tempDir)
        {
            this.aclass = aclass;
            this.reader = reader;
            this.sortedFile = sortedFile;
            this.tempDir = tempDir;
        }
    }

    private sealed class AnonymousEntryAccumulator : IEntryAccumulator
    {
        internal int wordCount = 0;
        public void AddEntry(string entry)
        {
            wordCount++;
            writer.Write(entry.GetBytes(Encoding.UTF8));
        }

        public IEntrySupplier FinishAndSort()
        {
            CodecUtil.WriteFooter(output);
            writer.Dispose();
            string sortedFile = SortWordsOffline();
            OfflineSorter.ByteSequencesReader reader = new OfflineSorter.ByteSequencesReader(tempDir.OpenChecksumInput(sortedFile), sortedFile);
            return new AnonymousEntrySupplier(this, reader, sortedFile, tempDir);
        }

        private string SortWordsOffline()
        {
            var sorter = new OfflineSorter(tempDir, tempFileNamePrefix, BytesRefComparator.Natural);
            string sorted;
            try
            {
                sorted = sorter.Sort(output.Name);
            }
            catch (Exception t)
            {
                IOUtils.DeleteFilesSuppressingExceptions(t, tempDir, output.Name);
                throw;
            }

            tempDir.DeleteFile(output.Name);
            return sorted;
        }

        private readonly ByteSequencesWriter writer;
        private readonly IndexOutput output;
        private readonly Directory tempDir;
        private readonly string tempFileNamePrefix;

        public AnonymousEntryAccumulator(ByteSequencesWriter writer, IndexOutput output, Directory tempDir, string tempFileNamePrefix)
        {
            this.writer = writer;
            this.output = output;
            this.tempDir = tempDir;
            this.tempFileNamePrefix = tempFileNamePrefix;
        }
    }

    private sealed class AnonymousSortingStrategy : SortingStrategy
    {
        internal override IEntryAccumulator Start
        {
            get
            {
                IndexOutput output = tempDir.CreateTempOutput(tempFileNamePrefix, "dat", IOContext.Default);
                ByteSequencesWriter writer = new ByteSequencesWriter(output);
                return new AnonymousEntryAccumulator(writer, output, tempDir, tempFileNamePrefix);
            }
        }

        private readonly Directory tempDir;
        private readonly string tempFileNamePrefix;
        public AnonymousSortingStrategy(Directory tempDir, string tempFileNamePrefix)
        {
            this.tempDir = tempDir;
            this.tempFileNamePrefix = tempFileNamePrefix;
        }
    }

    /// <summary>
    /// The strategy that loads all entries as <see cref="string"/> objects and sorts them in memory. The
    /// entries are then stored in a more compressed way, and the strings are gc-ed, but the loading
    /// itself needs <c>O(dictionary_size)</c> memory.
    /// </summary>
    public static SortingStrategy InMemory()
    {
        return new AnonymousSortingStrategy1();
    }

    private sealed class AnonymousEntrySupplier1 : IEntrySupplier
    {
        internal int i = 0;
        private IList<string> entries;

        public AnonymousEntrySupplier1(IList<string> entries)
        {
            this.entries = entries;
        }

        public int WordCount()
        {
            return entries.Count;
        }

        public string Next()
        {
            return i < entries.Count ? entries[i++] : null;
        }

        public void Dispose()
        {
        }
    }

    private sealed class AnonymousEntryAccumulator1 : IEntryAccumulator
    {
        public void AddEntry(string entry)
        {
            entries.Add(entry);
        }

        public IEntrySupplier FinishAndSort()
        {
            entries.Sort(Comparator.NaturalOrder<string>());
            return new AnonymousEntrySupplier1(entries);
        }

        private readonly IList<string> entries;
        public AnonymousEntryAccumulator1(IList<string> entries)
        {
            this.entries = entries;
        }
    }

    private sealed class AnonymousSortingStrategy1 : SortingStrategy
    {
        internal override IEntryAccumulator Start
        {
            get
            {
                IList<string> entries = new List<string>();
                return new AnonymousEntryAccumulator1(entries);
            }
        }
    }
}
