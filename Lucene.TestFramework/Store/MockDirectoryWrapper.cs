using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Util;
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

namespace Lucene.Tests.Store;
public class MockDirectoryWrapper : BaseDirectoryWrapper
{
    internal long maxSize;
    // Max actual bytes used. This is set by MockRAMOutputStream:
    internal long maxUsedSize;
    internal double randomIOExceptionRate;
    internal double randomIOExceptionRateOnOpen;
    internal Random randomState;
    internal bool assertNoDeleteOpenFile = false;
    internal bool trackDiskUsage = false;
    internal bool useSlowOpenClosers = LuceneTestCase.TEST_NIGHTLY;
    internal bool allowRandomFileNotFoundException = true;
    internal bool allowReadingFilesStillOpenForWrite = false;
    private HashSet<string> unSyncedFiles;
    private HashSet<string> createdFiles;
    private HashSet<string> openFilesForWrite = new HashSet<string>();
    internal ConcurrentDictionary<string, Exception> openLocks = new ConcurrentDictionary<string, Exception>();
    internal volatile bool crashed;
    private ThrottledIndexOutput throttledOutput;
    private Lucene.Tests.Store.MockDirectoryWrapper.Throttling throttling = LuceneTestCase.TEST_NIGHTLY ? Throttling.SOMETIMES : Throttling.NEVER;
    // for testing
    internal bool alwaysCorrupt;
    internal readonly AtomicInt32 inputCloneCount = new AtomicInt32();
    // use this for tracking files for crash.
    // additionally: provides debugging information in case you leave one open
    private IDictionary<IDisposable, Exception> openFileHandles = Collections.SynchronizedMap(new IdentityHashMap<IDisposable, Exception>());
    // NOTE: we cannot initialize the Map here due to the
    // order in which our constructor actually does this
    // member initialization vs when it calls super.  It seems
    // like super is called, then our members are initialized:
    private Dictionary<string, int> openFiles;
    // Only tracked if noDeleteOpenFile is true: if an attempt
    // is made to delete an open file, we enroll it here.
    private HashSet<string> openFilesDeleted;
    private void Init()
    {
        lock (this)
        {
            if (openFiles == null)
            {
                openFiles = new Dictionary<string, int>();
                openFilesDeleted = new HashSet<string>();
            }

            if (createdFiles == null)
                createdFiles = new HashSet<string>();
            if (unSyncedFiles == null)
                unSyncedFiles = new HashSet<string>();
        }
    }

    public MockDirectoryWrapper(Random random, Lucene.Store.Directory @delegate) : base(@delegate)
    {
        // must make a private random since our methods are
        // called from different threads; else test failures may
        // not be reproducible from the original seed
        this.randomState = new Random(random.NextInt());
        this.throttledOutput = new ThrottledIndexOutput(ThrottledIndexOutput.MBitsToBytes(40 + randomState.NextInt(10)), 1 + randomState.NextInt(5), null);
        Init();
    }

    public virtual int GetInputCloneCount()
    {
        return inputCloneCount.Get();
    }

    internal bool verboseClone;
    /// <summary>
    /// If set to true, we print a fake exception with filename and stacktrace on every indexinput
    /// clone()
    /// </summary>
    public virtual void SetVerboseClone(bool v)
    {
        verboseClone = v;
    }

    public virtual void SetTrackDiskUsage(bool v)
    {
        trackDiskUsage = v;
    }

    /// <summary>
    /// If set to true (the default), when we throw random IOException on openInput or createOutput, we
    /// may sometimes throw FileNotFoundException or NoSuchFileException.
    /// </summary>
    public virtual void SetAllowRandomFileNotFoundException(bool value)
    {
        allowRandomFileNotFoundException = value;
    }

    /// <summary>
    /// If set to true, you can open an inputstream on a file that is still open for writes.
    /// </summary>
    public virtual void SetAllowReadingFilesStillOpenForWrite(bool value)
    {
        allowReadingFilesStillOpenForWrite = value;
    }

    /// <summary>
    /// Enum for controlling hard disk throttling. Set via {@link MockDirectoryWrapper
    /// #setThrottling(Throttling)}
    /// 
    /// <p>WARNING: can make tests very slow.
    /// </summary>
    public enum Throttling
    {
        /// <summary>
        /// always emulate a slow hard disk. could be very slow!
        /// </summary>
        ALWAYS,
        /// <summary>
        /// sometimes (0.5% of the time) emulate a slow hard disk.
        /// </summary>
        SOMETIMES,
        /// <summary>
        /// never throttle output
        /// </summary>
        NEVER
    }

    public virtual void SetThrottling(Lucene.Tests.Store.MockDirectoryWrapper.Throttling throttling)
    {
        this.throttling = throttling;
    }

    /// <summary>
    /// Add a rare small sleep to catch race conditions in open/close
    /// 
    /// <p>You can enable this if you need it.
    /// </summary>
    public virtual void SetUseSlowOpenClosers(bool v)
    {
        useSlowOpenClosers = v;
    }

    public override void Sync(ICollection<string> names)
    {
        lock (this)
        {
            MaybeYield();
            MaybeThrowDeterministicException();
            if (crashed)
            {
                throw new System.IO.IOException("cannot sync after crash");
            }

            // always pass thru fsync, directories rely on this.
            // 90% of time, we use DisableFsyncFS which omits the real calls.
            foreach (string name in names)
            {
                // randomly fail with IOE on any file
                MaybeThrowIOException(name);
                @in.Sync(Collections.Singleton(name));
                unSyncedFiles.Remove(name);
            }
        }
    }

    public override void Rename(string source, string dest)
    {
        lock (this)
        {
            MaybeYield();
            MaybeThrowDeterministicException();
            if (crashed)
            {
                throw new System.IO.IOException("cannot rename after crash");
            }

            if (openFiles.ContainsKey(source) && assertNoDeleteOpenFile)
            {
                throw FillOpenTrace(new InvalidOperationException("MockDirectoryWrapper: source file \"" + source + "\" is still open: cannot rename"), source, true);
            }

            if (openFiles.ContainsKey(dest) && assertNoDeleteOpenFile)
            {
                throw FillOpenTrace(new InvalidOperationException("MockDirectoryWrapper: dest file \"" + dest + "\" is still open: cannot rename"), dest, true);
            }

            bool success = false;
            try
            {
                @in.Rename(source, dest);
                success = true;
            }
            finally
            {
                if (success)
                {
                    // we don't do this stuff with lucene's commit, but it's just for completeness
                    if (unSyncedFiles.Contains(source))
                    {
                        unSyncedFiles.Remove(source);
                        unSyncedFiles.Add(dest);
                    }

                    openFilesDeleted.Remove(source);
                    createdFiles.Remove(source);
                    createdFiles.Add(dest);
                }
            }
        }
    }

    public override void SyncMetaData()
    {
        lock (this)
        {
            MaybeYield();
            MaybeThrowDeterministicException();
            if (crashed)
            {
                throw new System.IO.IOException("cannot sync metadata after crash");
            }

            @in.SyncMetaData();
        }
    }

    public long SizeInBytes()
    {
        lock (this)
        {
            long size = 0;
            foreach (string file in @in.ListAll())
            {
                // hack 2: see TODO in ExtrasFS (ideally it would always return 0 byte
                // size for extras it creates, even though the size of non-regular files is not defined)
                if (!file.StartsWith("extra", StringComparison.Ordinal))
                {
                    size += @in.FileLength(file);
                }
            }

            return size;
        }
    }

    public virtual void CorruptUnknownFiles()
    {
        lock (this)
        {
            if (LuceneTestCase.VERBOSE)
            {
                DummySystem.@out.Println("MDW: corrupt unknown files");
            }

            HashSet<string> knownFiles = new HashSet<string>();
            foreach (string fileName in ListAll())
            {
                if (fileName.StartsWith(IndexFileNames.SEGMENTS, StringComparison.Ordinal))
                {
                    if (LuceneTestCase.VERBOSE)
                    {
                        DummySystem.@out.Println("MDW: read " + fileName + " to gather files it references");
                    }

                    SegmentInfos infos;
                    try
                    {
                        infos = SegmentInfos.ReadCommit(this, fileName);
                    }
                    catch (System.IO.IOException ioe)
                    {
                        if (LuceneTestCase.VERBOSE)
                        {
                            DummySystem.@out.Println("MDW: exception reading segment infos " + fileName + "; files: " + DummyArrays.ToString(ListAll()));
                        }

                        throw;
                    }

                    knownFiles.AddAll(infos.Files(true));
                }
            }

            HashSet<string> toCorrupt = new HashSet<string>();
            Matcher m = IndexFileNames.CODEC_FILE_PATTERN.Matcher("");
            foreach (string fileName in ListAll())
            {
                m.Reset(fileName);
                if (knownFiles.Contains(fileName) == false && fileName.EndsWith("write.lock", StringComparison.Ordinal) == false && (m.Matches() || fileName.StartsWith(IndexFileNames.PENDING_SEGMENTS, StringComparison.Ordinal)))
                {
                    toCorrupt.Add(fileName);
                }
            }

            CorruptFiles(toCorrupt);
        }
    }

    public virtual void CorruptFiles(ICollection<string> files)
    {
        lock (this)
        {
            bool disabled = TestUtil.DisableVirusChecker(@in);
            try
            {
                _corruptFiles(files);
            }
            finally
            {
                if (disabled)
                {
                    TestUtil.EnableVirusChecker(@in);
                }
            }
        }
    }

    private void _corruptFiles(ICollection<string> files)
    {
        lock (this)
        {
            // TODO: we should also mess with any recent file renames, file deletions, if
            // syncMetaData was not called!!
            // Must make a copy because we change the incoming unsyncedFiles
            // when we create temp files, delete, etc., below:
            IList<string> filesToCorrupt = new List<string>(files);
            // sort the files otherwise we have reproducibility issues
            // across JVMs if the incoming collection is a hashSet etc.
            CollectionUtil.TimSort(filesToCorrupt);
            foreach (string name in filesToCorrupt)
            {
                int damage = randomState.NextInt(6);
                if (alwaysCorrupt && damage == 3)
                {
                    damage = 4;
                }

                string action = null;
                switch (damage)
                {
                    case 0:
                        action = "deleted";
                        DeleteFile(name);
                        break;
                    case 1:
                        action = "zeroed";
                        // Zero out file entirely
                        long length;
                        try
                        {
                            length = FileLength(name);
                        }
                        catch (System.IO.IOException ioe)
                        {
                            throw new Exception("hit unexpected IOException while trying to corrupt file " + name, ioe);
                        }

                        // Delete original and write zeros back:
                        DeleteFile(name);
                        byte[] zeroes = new byte[256];
                        long upto = 0;
                        try
                        {
                            using (Lucene.Store.IndexOutput @out = @in.CreateOutput(name, LuceneTestCase.NewIOContext(randomState)))
                            {
                                while (upto < length)
                                {
                                    int limit = (int)(Math.Min(length - upto, zeroes.Length));
                                    @out.WriteBytes(zeroes, 0, limit);
                                    upto += limit;
                                }
                            }
                        }
                        catch (System.IO.IOException ioe)
                        {
                            throw new Exception("hit unexpected IOException while trying to corrupt file " + name, ioe);
                        }

                        break;
                    case 2:
                    {
                        action = "partially truncated";
                        // Partially Truncate the file:
                        // First, make temp file and copy only half this
                        // file over:
                        string tempFileName = null;
                        try
                        {
                            using (Lucene.Store.IndexOutput tempOut = @in.CreateTempOutput("name", "mdw_corrupt", LuceneTestCase.NewIOContext(randomState)))
                            using (IndexInput ii = @in.OpenInput(name, LuceneTestCase.NewIOContext(randomState)))
                            {
                                tempFileName = tempOut.GetName();
                                tempOut.CopyBytes(ii, ii.Length() / 2);
                            }
                        }
                        catch (System.IO.IOException ioe)
                        {
                            throw new Exception("hit unexpected IOException while trying to corrupt file " + name, ioe);
                        }

                        // Delete original and copy bytes back:
                        DeleteFile(name);
                        try
                        {
                            using (Lucene.Store.IndexOutput @out = @in.CreateOutput(name, LuceneTestCase.NewIOContext(randomState)))
                            using (IndexInput ii = @in.OpenInput(tempFileName, LuceneTestCase.NewIOContext(randomState)))
                            {
                                @out.CopyBytes(ii, ii.Length());
                            }
                        }
                        catch (System.IO.IOException ioe)
                        {
                            throw new Exception("hit unexpected IOException while trying to corrupt file " + name, ioe);
                        }

                        DeleteFile(tempFileName);
                    }

                        break;
                    case 3:
                        // The file survived intact:
                        action = "didn't change";
                        break;
                    case 4:
                    {
                        string tempFileName = null;
                        try
                        {
                            using (Lucene.Store.IndexOutput tempOut = @in.CreateTempOutput("name", "mdw_corrupt", LuceneTestCase.NewIOContext(randomState)))
                            using (IndexInput ii = @in.OpenInput(name, LuceneTestCase.NewIOContext(randomState)))
                            {
                                tempFileName = tempOut.GetName();
                                if (ii.Length() > 0)
                                {
                                    // Copy first part unchanged:
                                    long byteToCorrupt = (long)((randomState.NextDouble() * ii.Length()));
                                    if (byteToCorrupt > 0)
                                    {
                                        tempOut.CopyBytes(ii, byteToCorrupt);
                                    }

                                    // Randomly flip one bit from this byte:
                                    byte b = ii.ReadByte();
                                    int bitToFlip = randomState.NextInt(8);
                                    b = (byte)((b ^ (1 << bitToFlip)));
                                    tempOut.WriteByte(b);
                                    action = "flip bit " + bitToFlip + " of byte " + byteToCorrupt + " out of " + ii.Length() + " bytes";
                                    // Copy last part unchanged:
                                    long bytesLeft = ii.Length() - byteToCorrupt - 1;
                                    if (bytesLeft > 0)
                                    {
                                        tempOut.CopyBytes(ii, bytesLeft);
                                    }
                                }
                                else
                                {
                                    action = "didn't change";
                                }
                            }
                        }
                        catch (System.IO.IOException ioe)
                        {
                            throw new Exception("hit unexpected IOException while trying to corrupt file " + name, ioe);
                        }

                        // Delete original and copy bytes back:
                        DeleteFile(name);
                        try
                        {
                            using (Lucene.Store.IndexOutput @out = @in.CreateOutput(name, LuceneTestCase.NewIOContext(randomState)))
                            using (IndexInput ii = @in.OpenInput(tempFileName, LuceneTestCase.NewIOContext(randomState)))
                            {
                                @out.CopyBytes(ii, ii.Length());
                            }
                        }
                        catch (System.IO.IOException ioe)
                        {
                            throw new Exception("hit unexpected IOException while trying to corrupt file " + name, ioe);
                        }

                        DeleteFile(tempFileName);
                    }

                        break;
                    case 5:
                        action = "fully truncated";
                        // Totally truncate the file to zero bytes
                        DeleteFile(name);
                        try
                        {
                            using (Lucene.Store.IndexOutput @out = @in.CreateOutput(name, LuceneTestCase.NewIOContext(randomState)))
                            {
                                // just fake access to prevent compiler warning
                                @out.GetFilePointer();
                            }
                        }
                        catch (System.IO.IOException ioe)
                        {
                            throw new Exception("hit unexpected IOException while trying to corrupt file " + name, ioe);
                        }

                        break;
                    default:
                        throw new InvalidOperationException();
                        break;
                }

                if (LuceneTestCase.VERBOSE)
                {
                    DummySystem.@out.Println("MockDirectoryWrapper: " + action + " unsynced file: " + name);
                }
            }
        }
    }

    /// <summary>
    /// Simulates a crash of OS or machine by overwriting unsynced files.
    /// </summary>
    public virtual void Crash()
    {
        lock (this)
        {
            openFiles = new Dictionary<string, int>();
            openFilesForWrite = new HashSet<string>();
            openFilesDeleted = new HashSet<string>();
            // first force-close all files, so we can corrupt on windows etc.
            // clone the file map, as these guys want to remove themselves on close.
            Dictionary<IDisposable, Exception> m = new IdentityHashMap<IDisposable, Exception>(openFileHandles);
            foreach (IDisposable f in m.KeySet())
            {
                try
                {
                    f.Dispose();
                }
                catch (Exception _)
                {
                }
            }

            CorruptFiles(unSyncedFiles);
            crashed = true;
            unSyncedFiles = new HashSet<string>();
        }
    }

    public virtual void ClearCrash()
    {
        lock (this)
        {
            crashed = false;
            openLocks.Clear();
        }
    }

    public virtual void SetMaxSizeInBytes(long maxSize)
    {
        this.maxSize = maxSize;
    }

    public virtual long GetMaxSizeInBytes()
    {
        return this.maxSize;
    }

    /// <summary>
    /// Returns the peek actual storage used (bytes) in this directory.
    /// </summary>
    public virtual long GetMaxUsedSizeInBytes()
    {
        return this.maxUsedSize;
    }

    public virtual void ResetMaxUsedSizeInBytes()
    {
        this.maxUsedSize = SizeInBytes();
    }

    /// <summary>
    /// Trip a test assert if there is an attempt to delete an open file.
    /// </summary>
    public virtual void SetAssertNoDeleteOpenFile(bool value)
    {
        this.assertNoDeleteOpenFile = value;
    }

    public virtual bool GetAssertNoDeleteOpenFile()
    {
        return assertNoDeleteOpenFile;
    }

    /// <summary>
    /// If 0.0, no exceptions will be thrown. Else this should be a double 0.0 - 1.0. We will randomly
    /// throw an IOException on the first write to an OutputStream based on this probability.
    /// </summary>
    public virtual void SetRandomIOExceptionRate(double rate)
    {
        randomIOExceptionRate = rate;
    }

    public virtual double GetRandomIOExceptionRate()
    {
        return randomIOExceptionRate;
    }

    /// <summary>
    /// If 0.0, no exceptions will be thrown during openInput and createOutput. Else this should be a
    /// double 0.0 - 1.0 and we will randomly throw an IOException in openInput and createOutput with
    /// this probability.
    /// </summary>
    public virtual void SetRandomIOExceptionRateOnOpen(double rate)
    {
        randomIOExceptionRateOnOpen = rate;
    }

    public virtual double GetRandomIOExceptionRateOnOpen()
    {
        return randomIOExceptionRateOnOpen;
    }

    internal virtual void MaybeThrowIOException(string message)
    {
        if (randomState.NextDouble() < randomIOExceptionRate)
        {
            System.IO.IOException ioe = new System.IO.IOException("a random IOException" + (message == null ? "" : " (" + message + ")"));
            if (LuceneTestCase.VERBOSE)
            {
                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": MockDirectoryWrapper: now throw random exception" + (message == null ? "" : " (" + message + ")"));
                ioe.PrintStackTrace(DummySystem.@out);
            }

            throw ioe;
        }
    }

    internal virtual void MaybeThrowIOExceptionOnOpen(string name)
    {
        if (randomState.NextDouble() < randomIOExceptionRateOnOpen)
        {
            if (LuceneTestCase.VERBOSE)
            {
                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": MockDirectoryWrapper: now throw random exception during open file=" + name);
                new Exception().PrintStackTrace(DummySystem.@out);
            }

            if (allowRandomFileNotFoundException == false || randomState.NextBoolean())
            {
                throw new System.IO.IOException("a random IOException (" + name + ")");
            }
            else
            {
                throw randomState.NextBoolean() ? new FileNotFoundException("a random IOException (" + name + ")") : new System.IO.FileNotFoundException("a random IOException (" + name + ")");
            }
        }
    }

    /// <summary>
    /// returns current open file handle count
    /// </summary>
    public virtual long GetFileHandleCount()
    {
        lock (this)
        {
            return openFileHandles.Count;
        }
    }

    public override void DeleteFile(string name)
    {
        lock (this)
        {
            MaybeYield();
            MaybeThrowDeterministicException();
            if (crashed)
            {
                throw new System.IO.IOException("cannot delete after crash");
            }

            if (openFiles.ContainsKey(name))
            {
                openFilesDeleted.Add(name);
                if (assertNoDeleteOpenFile)
                {
                    throw FillOpenTrace(new System.IO.IOException("MockDirectoryWrapper: file \"" + name + "\" is still open: cannot delete"), name, true);
                }
            }
            else
            {
                openFilesDeleted.Remove(name);
            }

            unSyncedFiles.Remove(name);
            @in.DeleteFile(name);
            createdFiles.Remove(name);
        }
    }

    // sets the cause of the incoming ioe to be the stack
    // trace when the offending file name was opened
    private T FillOpenTrace<T>(T t, string name, bool input)
        where T : Exception
    {
        lock (this)
        {
            foreach (KeyValuePair<IDisposable, Exception> ent in openFileHandles.EntrySet())
            {
                if (input && ent.GetKey() is MockIndexInputWrapper && ((MockIndexInputWrapper)(ent.GetKey())).name.Equals(name))
                {
                    t.InitCause(ent.GetValue());
                    break;
                }
                else if (!input && ent.GetKey() is MockIndexOutputWrapper && ((MockIndexOutputWrapper)(ent.GetKey())).name.Equals(name))
                {
                    t.InitCause(ent.GetValue());
                    break;
                }
            }

            return t;
        }
    }

    private void MaybeYield()
    {
        if (randomState.NextBoolean())
        {
            Thread.Yield();
        }
    }

    public virtual HashSet<string> GetOpenDeletedFiles()
    {
        lock (this)
        {
            return new HashSet<string>(openFilesDeleted);
        }
    }

    private bool failOnCreateOutput = true;
    public virtual void SetFailOnCreateOutput(bool v)
    {
        failOnCreateOutput = v;
    }

    public override Lucene.Store.IndexOutput CreateOutput(string name, Lucene.Store.IOContext context)
    {
        lock (this)
        {
            MaybeThrowDeterministicException();
            MaybeThrowIOExceptionOnOpen(name);
            MaybeYield();
            if (failOnCreateOutput)
            {
                MaybeThrowDeterministicException();
            }

            if (crashed)
            {
                throw new System.IO.IOException("cannot createOutput after crash");
            }

            Init();
            if (createdFiles.Contains(name))
            {
                throw new FileAlreadyExistsException("File \"" + name + "\" was already written to.");
            }

            if (assertNoDeleteOpenFile && openFiles.ContainsKey(name))
            {
                throw new InvalidOperationException("MockDirectoryWrapper: file \"" + name + "\" is still open: cannot overwrite");
            }

            unSyncedFiles.Add(name);
            createdFiles.Add(name);
            // System.out.println(Thread.currentThread().getName() + ": MDW: create " + name);
            Lucene.Store.IndexOutput delegateOutput = @in.CreateOutput(name, LuceneTestCase.NewIOContext(randomState, context));
            Lucene.Store.IndexOutput io = new MockIndexOutputWrapper(this, delegateOutput, name);
            AddFileHandle(io, name, Handle.Output);
            openFilesForWrite.Add(name);
            return MaybeThrottle(name, io);
        }
    }

    private Lucene.Store.IndexOutput MaybeThrottle(string name, Lucene.Store.IndexOutput output)
    {
        // throttling REALLY slows down tests, so don't do it very often for SOMETIMES.
        if (throttling == Throttling.ALWAYS || (throttling == Throttling.SOMETIMES && randomState.NextInt(200) == 0))
        {
            if (LuceneTestCase.VERBOSE)
            {
                DummySystem.@out.Println("MockDirectoryWrapper: throttling indexOutput (" + name + ")");
            }

            return throttledOutput.NewFromDelegate(output);
        }
        else
        {
            return output;
        }
    }

    public override Lucene.Store.IndexOutput CreateTempOutput(string prefix, string suffix, Lucene.Store.IOContext context)
    {
        lock (this)
        {
            MaybeThrowDeterministicException();
            MaybeThrowIOExceptionOnOpen("temp: prefix=" + prefix + " suffix=" + suffix);
            MaybeYield();
            if (failOnCreateOutput)
            {
                MaybeThrowDeterministicException();
            }

            if (crashed)
            {
                throw new System.IO.IOException("cannot createTempOutput after crash");
            }

            Init();
            Lucene.Store.IndexOutput delegateOutput = @in.CreateTempOutput(prefix, suffix, LuceneTestCase.NewIOContext(randomState, context));
            string name = delegateOutput.GetName();
            if (name.ToLowerCase(Locale.ROOT).EndsWith(".tmp", StringComparison.Ordinal) == false)
            {
                throw new InvalidOperationException("wrapped directory failed to use .tmp extension: got: " + name);
            }

            unSyncedFiles.Add(name);
            createdFiles.Add(name);
            Lucene.Store.IndexOutput io = new MockIndexOutputWrapper(this, delegateOutput, name);
            AddFileHandle(io, name, Handle.Output);
            openFilesForWrite.Add(name);
            return MaybeThrottle(name, io);
        }
    }

    internal enum Handle
    {
        Input,
        Output,
        Slice
    }

    internal virtual void AddFileHandle(IDisposable c, string name, Handle handle)
    {
        lock (this)
        {
            int? v = openFiles.GetValueOrDefaultNullable(name);
            if (v != null)
            {
                v = v.IntValue() + 1;
                openFiles.Put(name, v.Value);
            }
            else
            {
                openFiles.Put(name, 1);
            }

            openFileHandles.Put(c, new Exception("unclosed Index" + handle.Name() + ": " + name));
        }
    }

    private bool failOnOpenInput = true;
    public virtual void SetFailOnOpenInput(bool v)
    {
        failOnOpenInput = v;
    }

    public override IndexInput OpenInput(string name, Lucene.Store.IOContext context)
    {
        lock (this)
        {
            MaybeThrowDeterministicException();
            MaybeThrowIOExceptionOnOpen(name);
            MaybeYield();
            if (failOnOpenInput)
            {
                MaybeThrowDeterministicException();
            }

            if (!LuceneTestCase.SlowFileExists(@in, name))
            {
                throw randomState.NextBoolean() ? new FileNotFoundException(name + " in dir=" + @in) : new System.IO.FileNotFoundException(name + " in dir=" + @in);
            }

            // cannot open a file for input if it's still open for output.
            if (!allowReadingFilesStillOpenForWrite && openFilesForWrite.Contains(name))
            {
                throw FillOpenTrace(new AccessDeniedException("MockDirectoryWrapper: file \"" + name + "\" is still open for writing"), name, false);
            }

            context = LuceneTestCase.NewIOContext(randomState, context);
            bool confined = context.Hints().Contains(ReadOnceHint.INSTANCE);
            if (name.StartsWith(IndexFileNames.SEGMENTS, StringComparison.Ordinal) && confined == false)
            {
                throw new Exception("MockDirectoryWrapper: opening segments file [" + name + "] with a non-READONCE context[" + context + "]");
            }

            IndexInput delegateInput = @in.OpenInput(name, context);
            IndexInput ii;
            int randomInt = randomState.NextInt(500);
            if (useSlowOpenClosers && randomInt == 0)
            {
                if (LuceneTestCase.VERBOSE)
                {
                    DummySystem.@out.Println("MockDirectoryWrapper: using SlowClosingMockIndexInputWrapper for file " + name);
                }

                ii = new SlowClosingMockIndexInputWrapper(this, name, delegateInput, confined);
            }
            else if (useSlowOpenClosers && randomInt == 1)
            {
                if (LuceneTestCase.VERBOSE)
                {
                    DummySystem.@out.Println("MockDirectoryWrapper: using SlowOpeningMockIndexInputWrapper for file " + name);
                }

                ii = new SlowOpeningMockIndexInputWrapper(this, name, delegateInput, confined);
            }
            else
            {
                ii = new MockIndexInputWrapper(this, name, delegateInput, null, confined);
            }

            AddFileHandle(ii, name, Handle.Input);
            return ii;
        }
    }

    // NOTE: This is off by default; see LUCENE-5574
    private volatile bool assertNoUnreferencedFilesOnClose;
    public virtual void SetAssertNoUnrefencedFilesOnClose(bool v)
    {
        assertNoUnreferencedFilesOnClose = v;
    }

    public override void Dispose()
    {
        lock (this)
        {
            if (isOpen)
            {
                isOpen = false;
            }
            else
            {
                // but call it again on our wrapped dir
                @in.Dispose();
                return;
            }

            bool success = false;
            try
            {
                // files that we tried to delete, but couldn't because readers were open.
                // all that matters is that we tried! (they will eventually go away)
                //   still open when we tried to delete
                MaybeYield();
                if (openFiles == null)
                {
                    openFiles = new Dictionary<string, int>();
                    openFilesDeleted = new HashSet<string>();
                }

                if (openFiles.Count > 0)
                {
                    // print the first one as it's very verbose otherwise
                    Exception cause = null;
                    IEnumerator<Exception> stacktraces = openFileHandles.Values().GetEnumerator();
                    if (stacktraces.MoveNext())
                    {
                        cause = stacktraces.Current;
                    }

                    // RuntimeException instead of IOException because
                    // super() does not throw IOException currently:
                    throw new Exception("MockDirectoryWrapper: cannot close: there are still " + openFiles.Count + " open files: " + string.Join(",", openFiles.Keys), cause);
                }

                if (openLocks.Count > 0)
                {
                    Exception cause = null;
                    IEnumerator<Exception> stacktraces = openLocks.Values().GetEnumerator();
                    if (stacktraces.MoveNext())
                    {
                        cause = stacktraces.Current;
                    }

                    throw new Exception("MockDirectoryWrapper: cannot close: there are still open locks: " + openLocks, cause);
                }

                randomIOExceptionRate = 0.0;
                randomIOExceptionRateOnOpen = 0.0;
                if ((GetCheckIndexOnClose() || assertNoUnreferencedFilesOnClose) && DirectoryReader.IndexExists(this))
                {
                    if (GetCheckIndexOnClose())
                    {
                        if (LuceneTestCase.VERBOSE)
                        {
                            DummySystem.@out.Println("\nNOTE: MockDirectoryWrapper: now crush");
                        }

                        // corrupt any unsynced-files
                        Crash();
                        if (LuceneTestCase.VERBOSE)
                        {
                            DummySystem.@out.Println("\nNOTE: MockDirectoryWrapper: now run CheckIndex");
                        }

                        // Methods in MockDirectoryWrapper hold locks on this, which will cause deadlock when
                        // TestUtil#checkIndex checks segment concurrently using another thread, but making
                        // call back to synchronized methods such as MockDirectoryWrapper#fileLength.
                        // Hence passing concurrent = false to this method to turn off concurrent checks.
                        TestUtil.CheckIndex(this, GetLevelForCheckOnClose(), true, false, null);
                    }

                    // TODO: factor this out / share w/ TestIW.assertNoUnreferencedFiles
                    if (assertNoUnreferencedFilesOnClose)
                    {
                        if (LuceneTestCase.VERBOSE)
                        {
                            DummySystem.@out.Println("MDW: now assert no unref'd files at close");
                        }

                        // now look for unreferenced files: discount ones that we tried to delete but could not
                        HashSet<string> allFiles = new HashSet<string>(DummyArrays.AsList(ListAll()));
                        string[] startFiles = allFiles.ToArray();
                        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(null);
                        iwc.SetIndexDeletionPolicy(NoDeletionPolicy.INSTANCE);
                        // We must do this before opening writer otherwise writer will be angry if there are
                        // pending deletions:
                        TestUtil.DisableVirusChecker(@in);
                        new Lucene.Index.IndexWriter(@in, iwc).Rollback();
                        string[] endFiles = @in.ListAll();
                        TreeSet<string> startSet = new TreeSet<string>(DummyArrays.AsList(startFiles));
                        TreeSet<string> endSet = new TreeSet<string>(DummyArrays.AsList(endFiles));
                        startFiles = startSet.ToArray();
                        endFiles = endSet.ToArray();
                        if (!DummyArrays.Equals(startFiles, endFiles))
                        {
                            IList<string> removed = new List<string>();
                            foreach (string fileName in startFiles)
                            {
                                if (!endSet.Contains(fileName))
                                {
                                    removed.Add(fileName);
                                }
                            }

                            IList<string> added = new List<string>();
                            foreach (string fileName in endFiles)
                            {
                                if (!startSet.Contains(fileName))
                                {
                                    added.Add(fileName);
                                }
                            }

                            string extras;
                            if (removed.Count != 0)
                            {
                                extras = "\n\nThese files were removed: " + removed;
                            }
                            else
                            {
                                extras = "";
                            }

                            if (added.Count != 0)
                            {
                                extras += "\n\nThese files were added (waaaaaaaaaat!): " + added;
                            }

                            throw new Exception("unreferenced files: before delete:\n    " + DummyArrays.ToString(startFiles) + "\n  after delete:\n    " + DummyArrays.ToString(endFiles) + extras);
                        }

                        Lucene.Index.DirectoryReader ir1 = DirectoryReader.Open(this);
                        int numDocs1 = ir1.NumDocs();
                        ir1.Dispose();
                        // Don't commit on close, so that no merges will be scheduled.
                        new Lucene.Index.IndexWriter(this, new Lucene.Index.IndexWriterConfig(null).SetCommitOnClose(false)).Dispose();
                        Lucene.Index.DirectoryReader ir2 = DirectoryReader.Open(this);
                        int numDocs2 = ir2.NumDocs();
                        ir2.Dispose();
                        if (Asserts.Enabled && !(numDocs1 == numDocs2))
                            throw new InvalidOperationException("numDocs changed after opening/closing IW: before=" + numDocs1 + " after=" + numDocs2);
                    }
                }

                success = true;
            }
            finally
            {
                if (success)
                {
                    IOUtils.Dispose(@in);
                }
                else
                {
                    IOUtils.CloseWhileHandlingException(@in);
                }
            }
        }
    }

    internal virtual void RemoveOpenFile(IDisposable c, string name)
    {
        lock (this)
        {
            int? v = openFiles.GetValueOrDefaultNullable(name);
            // Could be null when crash() was called
            if (v != null)
            {
                if (v.IntValue() == 1)
                {
                    openFiles.Remove(name);
                }
                else
                {
                    v = v.IntValue() - 1;
                    openFiles.Put(name, v.Value);
                }
            }

            openFileHandles.Remove(c);
        }
    }

    public virtual void RemoveIndexOutput(Lucene.Store.IndexOutput @out, string name)
    {
        lock (this)
        {
            openFilesForWrite.Remove(name);
            RemoveOpenFile(@out, name);
        }
    }

    public virtual void RemoveIndexInput(IndexInput @in, string name)
    {
        lock (this)
        {
            RemoveOpenFile(@in, name);
        }
    }

    /// <summary>
    /// Objects that represent fail-able conditions. Objects of a derived class are created and
    /// registered with the mock directory. After register, each object will be invoked once for each
    /// first write of a file, giving the object a chance to throw an IOException.
    /// </summary>
    public class Failure
    {
        /// <summary>
        /// eval is called on the first write of every new file.
        /// </summary>
        public virtual void Eval(MockDirectoryWrapper dir)
        {
        }

        /// <summary>
        /// reset should set the state of the failure to its default (freshly constructed) state. Reset
        /// is convenient for tests that want to create one failure object and then reuse it in multiple
        /// cases. This, combined with the fact that Failure subclasses are often anonymous classes makes
        /// reset difficult to do otherwise.
        /// 
        /// <p>A typical example of use is Failure failure = new Failure() { ... }; ...
        /// mock.failOn(failure.reset())
        /// </summary>
        public virtual Failure Reset()
        {
            return this;
        }

        protected bool doFail;
        public virtual void SetDoFail()
        {
            doFail = true;
        }

        public virtual void ClearDoFail()
        {
            doFail = false;
        }
    }

    internal List<Failure> failures;
    /// <summary>
    /// add a Failure object to the list of objects to be evaluated at every potential failure point
    /// </summary>
    public virtual void FailOn(Failure fail)
    {
        lock (this)
        {
            if (failures == null)
            {
                failures = new List<Failure>();
            }

            failures.Add(fail);
        }
    }

    /// <summary>
    /// Iterate through the failures list, giving each object a chance to throw an IOE
    /// </summary>
    internal virtual void MaybeThrowDeterministicException()
    {
        lock (this)
        {
            if (failures != null)
            {
                for (int i = 0; i < failures.Count; i++)
                {
                    try
                    {
                        failures[i].Eval(this);
                    }
                    catch (Exception t)
                    {
                        if (LuceneTestCase.VERBOSE)
                        {
                            DummySystem.@out.Println("MockDirectoryWrapper: throw exc");
                            t.PrintStackTrace(DummySystem.@out);
                        }

                        throw IOUtils.RethrowAlways(t);
                    }
                }
            }
        }
    }

    public override string[] ListAll()
    {
        lock (this)
        {
            MaybeYield();
            return @in.ListAll();
        }
    }

    public override long FileLength(string name)
    {
        lock (this)
        {
            MaybeYield();
            return @in.FileLength(name);
        }
    }

    public override Lucene.Store.Lock ObtainLock(string name)
    {
        lock (this)
        {
            MaybeYield();
            return base.ObtainLock(name); // TODO: consider mocking locks, but not all the time, can hide bugs
        }
    }

    /// <summary>
    /// Use this when throwing fake {@code IOException}, e.g. from {@link
    /// MockDirectoryWrapper.Failure}.
    /// </summary>
    public class FakeIOException : System.IO.IOException
    {
    }

    public override string ToString()
    {
        if (maxSize != 0)
        {
            return "MockDirectoryWrapper(" + @in + ", current=" + maxUsedSize + ",max=" + maxSize + ")";
        }
        else
        {
            return base.ToString();
        }
    }

    // Pin the FilterDirectory default impls below so subclasses can't accidentally override them;
    // copyFrom routes through createOutput, which is where disk-full simulation happens.

    public override Lucene.Store.ChecksumIndexInput OpenChecksumInput(string name)
    {
        return base.OpenChecksumInput(name);
    }

    public override void CopyFrom(Lucene.Store.Directory from, string src, string dest, Lucene.Store.IOContext context)
    {
        base.CopyFrom(from, src, dest, context);
    }

    public override void EnsureOpen()
    {
        base.EnsureOpen();
    }
}