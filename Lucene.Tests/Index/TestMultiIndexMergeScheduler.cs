using System.Collections.Concurrent;
using Lucene.Documents;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestMultiIndexMergeScheduler : LuceneTestCase
{
    public virtual void TestCloseSingle()
    {
        Directory directory = NewDirectory();
        HashSet<Directory> directoriesToBeClosed = new HashSet<Directory>();
        directoriesToBeClosed.Add(directory);
        MultiIndexMergeScheduler scheduler = new MultiIndexMergeScheduler(directory, new AnonymousCombinedMergeScheduler(directoriesToBeClosed));
        scheduler.GetCombinedMergeScheduler().SetDefaultMaxMergesAndThreads(false);
        IndexWriterConfig iwc = new IndexWriterConfig();
        iwc.SetMergeScheduler(scheduler);
        iwc.SetMaxBufferedDocs(2);
        IndexWriter writer = new IndexWriter(directory, iwc);
        for (int i = 0; i < 5; i++)
        {
            Document doc = new Document();
            Field idField = NewStringField("id", "", Field.Store.YES);
            doc.Add(idField);
            writer.AddDocument(doc);
        }

        writer.Commit();
        writer.ForceMerge(1);
        writer.Dispose();
        directory.Dispose();
        AssertTrue(directoriesToBeClosed.IsEmpty());
    }

    private sealed class AnonymousCombinedMergeScheduler : MultiIndexMergeScheduler.CombinedMergeScheduler
    {
        private readonly HashSet<Directory> directoriesToBeClosed;

        public AnonymousCombinedMergeScheduler(HashSet<Directory> directoriesToBeClosed)
        {
            this.directoriesToBeClosed = directoriesToBeClosed;
        }

        public override void Sync(Directory directory)
        {
            base.Sync(directory);
            AssertTrue(directoriesToBeClosed.Remove(directory));
        }
    }

    //[Timeout(millis: 1000 * 60 * 2)]
    public virtual void TestCloseMultiple()
    {
        // Write to many indexes and do merges on them.
        // The unit test is randomized but reproducible.
        int DIRECTORY_COUNT = 10;
        int DOCUMENT_COUNT = 50;
        // Create a new Directory for each index.
        ISet<Directory> directories = Collections.NewSetFromMap(new ConcurrentDictionary<Directory, object>());
        List<Directory> directoriesToBeClosed = new List<Directory>();
        for (int i = 0; i < DIRECTORY_COUNT; i++)
        {
            Directory directory = NewDirectory();
            directories.Add(directory);
            directoriesToBeClosed.Add(directory);
        }

        // This CombinedMergeScheduler setup code is only for unit testing.
        // Normally, the MultiIndexMergeScheduler would handle this setup automatically and silently.
        var combinedScheduler = new AnonymousCombinedMergeScheduler1(directories);
        // Create a MultiIndexMergeScheduler and an IndexWriter for each Directory.
        List<MultiIndexMergeScheduler> schedulers = new List<MultiIndexMergeScheduler>();
        List<IndexWriter> writers = new List<IndexWriter>();
        int[] documentCounts = new int[DIRECTORY_COUNT];
        int directoryIndex = 0;
        foreach (Directory directory in directoriesToBeClosed)
        {
            var scheduler = new MultiIndexMergeScheduler(directory, combinedScheduler);
            schedulers.Add(scheduler);
            IndexWriterConfig iwc = new IndexWriterConfig();
            iwc.SetMergeScheduler(scheduler);
            iwc.SetMaxBufferedDocs(2);
            IndexWriter writer = new IndexWriter(scheduler.GetDirectory(), iwc);
            writers.Add(writer);
            documentCounts[directoryIndex] = 0;
            ++directoryIndex;
        }

        AssertTrue(schedulers.Count == DIRECTORY_COUNT);
        AssertTrue(writers.Count == DIRECTORY_COUNT);
        // More unit test setup.
        schedulers[0].GetCombinedMergeScheduler().SetDefaultMaxMergesAndThreads(false);
        // Randomly spread the documents across the indexes.
        // The merge ordering is calculated beforehand to make this unit test be reproducible.
        // TODO: why is this a concurrent linked queue if all accesses are under synchronized(lock)?!
        ConcurrentQueue<int> nextDirectoryToWrite = new ConcurrentQueue<int>();
        for (int i = 0; i < DOCUMENT_COUNT; ++i)
        {
            int r = Random().NextInt(DIRECTORY_COUNT);
            nextDirectoryToWrite.Enqueue(r);
            ++documentCounts[r];
        }

        // Ensure all threads have at least one document to work with.
        for (int i = 0; i < documentCounts.Length; i++)
        {
            documentCounts[i] = Math.Max(1, documentCounts[i]);
        }

        // Write documents to each index and force some merges.
        AtomicBoolean stop = new AtomicBoolean();
        List<ThreadWrapper> threads = new List<ThreadWrapper>();
        object @lock = new object();
        for (int schedulerIndex = 0; schedulerIndex < schedulers.Count; schedulerIndex++)
        {
            int threadID = schedulerIndex;
            ThreadWrapper thread = new AnonymousThreadWrapper(writers, threadID, stop, @lock, nextDirectoryToWrite, documentCounts);
            thread.SetName("TestMultiIndexMergeScheduler thread-" + threadID);
            thread.Start();
            threads.Add(thread);
        }

        // Wait for the workers to finish.
        foreach (ThreadWrapper thread in threads)
        {
            thread.Join();
        }

        // Confirm that each IndexWriter wrote the expected number of documents and was closed.
        foreach (IndexWriter writer in writers)
            AssertTrue(writer == null);
        // Confirm that each MultiIndexMergeScheduler was closed by its IndexWriter,
        // and also that the CombinedMergeScheduler waited for that IndexWriter's merges to finish.
        AssertTrue(directories.IsEmpty());
        // Clean up the Directory objects.
        foreach (Directory directory in directoriesToBeClosed)
        {
            directory.Dispose();
        }
    }

    private sealed class AnonymousCombinedMergeScheduler1 : MultiIndexMergeScheduler.CombinedMergeScheduler
    {
        public override void Sync(Directory directory)
        {
            // Blocks and waits for one MultiIndexMergeScheduler's merges to finish.
            base.Sync(directory);
            // Record success for this Directory for the unit test.
            AssertTrue(directories.Remove(directory));
        }

        private readonly ISet<Directory> directories;
        public AnonymousCombinedMergeScheduler1(ISet<Directory> directories)
        {
            this.directories = directories;
        }
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public override void Run()
        {
            try
            {
                IndexWriter writer = writers[threadID];
                while (stop.Get() == false)
                {
                    lock (@lock)
                    {
                        if (nextDirectoryToWrite.TryPeek(out int next) && next != threadID)
                        {
                            // sleep
                            while (nextDirectoryToWrite.TryPeek(out next) && next != threadID)
                            {
                                try
                                {
                                    @lock.Wait();
                                }
                                catch (ThreadInterruptedException e)
                                {
                                    stop.Set(true);
                                    throw new Exception("subthread interrupted?", e);
                                }
                            }

                            // awaken
                            continue;
                        }

                        if (documentCounts[threadID] == 0)
                        {
                            break;
                        }

                        // write a doc
                        Document doc = new Document();
                        Field idField = NewStringField("id", "", Field.Store.NO);
                        doc.Add(idField);
                        writer.AddDocument(doc);
                        --documentCounts[threadID];
                        if (documentCounts[threadID] == 0)
                        {
                            // force a merge
                            writer.Commit();
                            writer.ForceMerge(1, true);
                            writer.Commit();
                            writer.Dispose();
                            writers[threadID] = null;
                        }

                        nextDirectoryToWrite.Poll();
                        @lock.NotifyAll();
                    }
                }
            }
            catch (Exception e)
            {
                throw new Exception(e.Message, e);
            }
        }

        private readonly List<IndexWriter> writers;
        private readonly int threadID;
        private readonly // Write documents to each index and force some merges.
        AtomicBoolean stop;
        private readonly object @lock;
        private readonly // Randomly spread the documents across the indexes.
        // The merge ordering is calculated beforehand to make this unit test be reproducible.
        // TODO: why is this a concurrent linked queue if all accesses are under synchronized(lock)?!
        ConcurrentQueue<int> nextDirectoryToWrite;
        private readonly int[] documentCounts;
        public AnonymousThreadWrapper(List<IndexWriter> writers, int threadID, // Write documents to each index and force some merges.
        AtomicBoolean stop, object @lock, // Randomly spread the documents across the indexes.
        // The merge ordering is calculated beforehand to make this unit test be reproducible.
        // TODO: why is this a concurrent linked queue if all accesses are under synchronized(lock)?!
        ConcurrentQueue<int> nextDirectoryToWrite, int[] documentCounts)
        {
            this.writers = writers;
            this.threadID = threadID;
            this.stop = stop;
            this.@lock = @lock;
            this.nextDirectoryToWrite = nextDirectoryToWrite;
            this.documentCounts = documentCounts;
        }
    }

    public virtual void TestReferenceCounting()
    {
        // 0
        AssertTrue(MultiIndexMergeScheduler.CombinedMergeScheduler.PeekSingleton() == null);
        Directory directory1 = NewDirectory();
        MultiIndexMergeScheduler mims1 = new MultiIndexMergeScheduler(directory1);
        // 1
        AssertTrue(MultiIndexMergeScheduler.CombinedMergeScheduler.PeekSingleton() != null);
        Directory directory2 = NewDirectory();
        MultiIndexMergeScheduler mims2 = new MultiIndexMergeScheduler(directory2);
        // 2
        AssertTrue(MultiIndexMergeScheduler.CombinedMergeScheduler.PeekSingleton() != null);
        mims1.Dispose();
        directory1.Dispose();
        // 1
        AssertTrue(MultiIndexMergeScheduler.CombinedMergeScheduler.PeekSingleton() != null);
        mims2.Dispose();
        directory2.Dispose();
        // 0
        AssertTrue(MultiIndexMergeScheduler.CombinedMergeScheduler.PeekSingleton() == null);
        Directory directory3 = NewDirectory();
        MultiIndexMergeScheduler mims3 = new MultiIndexMergeScheduler(directory3);
        // 1
        AssertTrue(MultiIndexMergeScheduler.CombinedMergeScheduler.PeekSingleton() != null);
        mims3.Dispose();
        directory3.Dispose();
        // 0
        AssertTrue(MultiIndexMergeScheduler.CombinedMergeScheduler.PeekSingleton() == null);
    }
}
