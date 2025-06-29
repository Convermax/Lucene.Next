using Lucene.Codecs;
using Lucene.Store;
using Lucene.Util;
using static Lucene.Util.OfflineSorter;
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

namespace Lucene.Analysis.Hunspell;
public abstract class SortingStrategy
{
    internal abstract EntryAccumulator Start();
    public interface EntryAccumulator
    {
        void AddEntry(string entry);
        EntrySupplier FinishAndSort();
    }

    public interface EntrySupplier : IDisposable
    {
        int WordCount();
        /// <summary>
        /// The next line or {@code null} if the end is reached
        /// </summary>
        string Next();
    }

    /// <summary>
    /// An "offline" strategy that creates temporary files in the given directory and uses them for
    /// sorting with {@link OfflineSorter}. It's slower than {@link #inMemory()}, but doesn't need to
    /// load the entire dictionary into memory.
    /// </summary>
    public static SortingStrategy Offline(Lucene.Store.Directory tempDir, string tempFileNamePrefix)
    {
        return new AnonymousSortingStrategy(this, tempDir, tempFileNamePrefix);
    }

    private sealed class AnonymousEntrySupplier : EntrySupplier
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
        private readonly Lucene.Util.OfflineSorter.ByteSequencesReader reader;
        private readonly string sortedFile;
        private readonly Store.Directory tempDir;

        public AnonymousEntrySupplier(AnonymousEntryAccumulator aclass, Lucene.Util.OfflineSorter.ByteSequencesReader reader, string sortedFile, Store.Directory tempDir)
        {
            this.aclass = aclass;
            this.reader = reader;
            this.sortedFile = sortedFile;
            this.tempDir = tempDir;
        }
    }

    private sealed class AnonymousEntryAccumulator : EntryAccumulator
    {
        internal int wordCount = 0;
        public void AddEntry(string entry)
        {
            wordCount++;
            writer.Write(entry.GetBytes(Encoding.UTF8));
        }

        public EntrySupplier FinishAndSort()
        {
            CodecUtil.WriteFooter(output);
            writer.Dispose();
            string sortedFile = SortWordsOffline();
            Lucene.Util.OfflineSorter.ByteSequencesReader reader = new Lucene.Util.OfflineSorter.ByteSequencesReader(tempDir.OpenChecksumInput(sortedFile), sortedFile);
            return new AnonymousEntrySupplier(this, reader, sortedFile, tempDir);
        }

        private string SortWordsOffline()
        {
            var sorter = new OfflineSorter(tempDir, tempFileNamePrefix, BytesRefComparator.NATURAL);
            string sorted;
            try
            {
                sorted = sorter.Sort(output.GetName());
            }
            catch (Exception t)
            {
                IOUtils.DeleteFilesSuppressingExceptions(t, tempDir, output.GetName());
                throw t;
            }

            tempDir.DeleteFile(output.GetName());
            return sorted;
        }

        private readonly ByteSequencesWriter writer;
        private readonly Lucene.Store.IndexOutput output;
        private readonly Store.Directory tempDir;
        private readonly string tempFileNamePrefix;

        public AnonymousEntryAccumulator(ByteSequencesWriter writer, Lucene.Store.IndexOutput output, Store.Directory tempDir, string tempFileNamePrefix)
        {
            this.writer = writer;
            this.output = output;
            this.tempDir = tempDir;
            this.tempFileNamePrefix = tempFileNamePrefix;
        }
    }

    private sealed class AnonymousSortingStrategy : SortingStrategy
    {
        internal override EntryAccumulator Start()
        {
            Lucene.Store.IndexOutput output = tempDir.CreateTempOutput(tempFileNamePrefix, "dat", this.pclass.IOContext.DEFAULT);
            ByteSequencesWriter writer = new ByteSequencesWriter(output);
            return new AnonymousEntryAccumulator(writer, output, tempDir, tempFileNamePrefix);
        }

        private readonly SortingStrategy pclass;
        private readonly Lucene.Store.Directory tempDir;
        private readonly string tempFileNamePrefix;
        public AnonymousSortingStrategy(SortingStrategy pclass, Lucene.Store.Directory tempDir, string tempFileNamePrefix)
        {
            this.pclass = pclass;
            this.tempDir = tempDir;
            this.tempFileNamePrefix = tempFileNamePrefix;
        }
    }

    /// <summary>
    /// The strategy that loads all entries as {@link String} objects and sorts them in memory. The
    /// entries are then stored in a more compressed way, and the strings are gc-ed, but the loading
    /// itself needs {@code O(dictionary_size)} memory.
    /// </summary>
    public static SortingStrategy InMemory()
    {
        return new AnonymousSortingStrategy1();
    }

    private sealed class AnonymousEntrySupplier1 : EntrySupplier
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

    private sealed class AnonymousEntryAccumulator1 : EntryAccumulator
    {
        public void AddEntry(string entry)
        {
            entries.Add(entry);
        }

        public EntrySupplier FinishAndSort()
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
        internal override EntryAccumulator Start()
        {
            IList<string> entries = new List<string>();
            return new AnonymousEntryAccumulator1(entries);
        }
    }
}