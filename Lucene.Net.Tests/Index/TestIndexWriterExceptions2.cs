using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Codecs.Asserting;
using Org.Apache.Lucene.Tests.Codecs.Cranky;
using Org.Apache.Lucene.Tests.Store;
using Org.Apache.Lucene.Tests.Util;
using static Org.Apache.Lucene.Tests.Util.LuceneTestCase;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Index;
[SuppressCodecs("SimpleText")]
public class TestIndexWriterExceptions2 : LuceneTestCase
{
    // just one thread, serial merge policy, hopefully debuggable
    public virtual void TestBasics()
    {
        // disable slow things: we don't rely upon sleeps here.
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        if (dir is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)(dir)).SetThrottling(MockDirectoryWrapper.Throttling.NEVER);
            ((MockDirectoryWrapper)(dir)).SetUseSlowOpenClosers(false);
        }

        // log all exceptions we hit, in case we fail (for debugging)
        System.IO.MemoryStream exceptionLog = new System.IO.MemoryStream();
        System.IO.Stream exceptionStream = new System.IO.Stream(exceptionLog, true, UTF_8);
        // PrintStream exceptionStream = System.out;
        // create lots of non-aborting exceptions with a broken analyzer
        long analyzerSeed = Random().NextLong();
        Analyzer analyzer = new AnonymousAnalyzer(analyzerSeed);
        // create lots of aborting exceptions with a broken codec
        // we don't need a random codec, as we aren't trying to find bugs in the codec here.
        Codec inner = RANDOM_MULTIPLIER > 1 ? Codec.GetDefault() : new AssertingCodec();
        Codec codec = new CrankyCodec(inner, new Random(Random().NextLong()));
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        // just for now, try to keep this test reproducible
        conf.SetMergeScheduler(new SerialMergeScheduler());
        conf.SetCodec(codec);
        int numDocs = AtLeast(100);
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        try
        {
            bool allowAlreadyClosed = false;
            for (int i = 0; i < numDocs; i++)
            {
                // TODO: add crankyDocValuesFields, etc
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(NewStringField("id", Convert.ToString(i), Field.Store.NO));
                doc.Add(new NumericDocValuesField("dv", i));
                doc.Add(new BinaryDocValuesField("dv2", new BytesRef(Convert.ToString(i))));
                doc.Add(new SortedDocValuesField("dv3", new BytesRef(Convert.ToString(i))));
                doc.Add(new SortedSetDocValuesField("dv4", new BytesRef(Convert.ToString(i))));
                doc.Add(new SortedSetDocValuesField("dv4", new BytesRef(Convert.ToString(i - 1))));
                doc.Add(new SortedNumericDocValuesField("dv5", i));
                doc.Add(new SortedNumericDocValuesField("dv5", i - 1));
                doc.Add(NewTextField("text1", TestUtil.RandomAnalysisString(Random(), 20, true), Field.Store.NO));
                // ensure we store something
                doc.Add(new StoredField("stored1", "foo"));
                doc.Add(new StoredField("stored1", "bar"));
                // ensure we get some payloads
                doc.Add(NewTextField("text_payloads", TestUtil.RandomAnalysisString(Random(), 6, true), Field.Store.NO));
                // ensure we get some vectors
                FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
                ft.SetStoreTermVectors(true);
                doc.Add(NewField("text_vectors", TestUtil.RandomAnalysisString(Random(), 6, true), ft));
                doc.Add(new IntPoint("point", Random().NextInt()));
                doc.Add(new IntPoint("point2d", Random().NextInt(), Random().NextInt()));
                if (Random().NextInt(10) > 0)
                {
                    // single doc
                    try
                    {
                        iw.AddDocument(doc);
                        // we made it, sometimes delete our doc, or update a dv
                        int thingToDo = Random().NextInt(4);
                        if (thingToDo == 0)
                        {
                            iw.DeleteDocuments(new Term("id", Convert.ToString(i)));
                        }
                        else if (thingToDo == 1)
                        {
                            iw.UpdateNumericDocValue(new Term("id", Convert.ToString(i)), "dv", i + 1L);
                        }
                        else if (thingToDo == 2)
                        {
                            iw.UpdateBinaryDocValue(new Term("id", Convert.ToString(i)), "dv2", new BytesRef(Convert.ToString(i + 1)));
                        }
                    }
                    catch (ObjectDisposedException ace)
                    {
                        // OK: writer was closed by abort; we just reopen now:
                        AssertTrue(iw.IsDeleterClosed());
                        AssertTrue(allowAlreadyClosed);
                        allowAlreadyClosed = false;
                        conf = NewIndexWriterConfig(analyzer);
                        // just for now, try to keep this test reproducible
                        conf.SetMergeScheduler(new SerialMergeScheduler());
                        conf.SetCodec(codec);
                        iw = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
                    }
                    catch (Exception e)
                    {
                        if (e.GetMessage() != null && e.GetMessage().StartsWith("Fake IOException"))
                        {
                            exceptionStream.Println("\nTEST: got expected fake exc:" + e.GetMessage());
                            e.PrintStackTrace(exceptionStream);
                            allowAlreadyClosed = true;
                        }
                        else
                        {
                            Rethrow.Rethrow(e);
                        }
                    }
                }
                else
                {
                    // block docs
                    Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
                    doc2.Add(NewStringField("id", Convert.ToString(-i), Field.Store.NO));
                    doc2.Add(NewTextField("text1", TestUtil.RandomAnalysisString(Random(), 20, true), Field.Store.NO));
                    doc2.Add(new StoredField("stored1", "foo"));
                    doc2.Add(new StoredField("stored1", "bar"));
                    doc2.Add(NewField("text_vectors", TestUtil.RandomAnalysisString(Random(), 6, true), ft));
                    try
                    {
                        iw.AddDocuments(Arrays.AsList(doc, doc2));
                        // we made it, sometimes delete our docs
                        if (Random().NextBoolean())
                        {
                            iw.DeleteDocuments(new Term("id", Convert.ToString(i)), new Term("id", Convert.ToString(-i)));
                        }
                    }
                    catch (ObjectDisposedException ace)
                    {
                        // OK: writer was closed by abort; we just reopen now:
                        AssertTrue(iw.IsDeleterClosed());
                        AssertTrue(allowAlreadyClosed);
                        allowAlreadyClosed = false;
                        conf = NewIndexWriterConfig(analyzer);
                        // just for now, try to keep this test reproducible
                        conf.SetMergeScheduler(new SerialMergeScheduler());
                        conf.SetCodec(codec);
                        iw = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
                    }
                    catch (Exception e)
                    {
                        if (e.GetMessage() != null && e.GetMessage().StartsWith("Fake IOException"))
                        {
                            exceptionStream.Println("\nTEST: got expected fake exc:" + e.GetMessage());
                            e.PrintStackTrace(exceptionStream);
                            allowAlreadyClosed = true;
                        }
                        else
                        {
                            Rethrow.Rethrow(e);
                        }
                    }
                }

                if (Random().NextInt(10) == 0)
                {
                    // trigger flush:
                    try
                    {
                        if (Random().NextBoolean())
                        {
                            Org.Apache.Lucene.Index.DirectoryReader ir = null;
                            try
                            {
                                ir = DirectoryReader.Open(iw, Random().NextBoolean(), false);
                                TestUtil.CheckReader(ir);
                            }
                            finally
                            {
                                IOUtils.CloseWhileHandlingException(ir);
                            }
                        }
                        else
                        {
                            iw.Commit();
                        }

                        if (DirectoryReader.IndexExists(dir))
                        {
                            TestUtil.CheckIndex(dir);
                        }
                    }
                    catch (ObjectDisposedException ace)
                    {
                        // OK: writer was closed by abort; we just reopen now:
                        AssertTrue(iw.IsDeleterClosed());
                        AssertTrue(allowAlreadyClosed);
                        allowAlreadyClosed = false;
                        conf = NewIndexWriterConfig(analyzer);
                        // just for now, try to keep this test reproducible
                        conf.SetMergeScheduler(new SerialMergeScheduler());
                        conf.SetCodec(codec);
                        iw = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
                    }
                    catch (Exception e)
                    {
                        if (e.GetMessage() != null && e.GetMessage().StartsWith("Fake IOException"))
                        {
                            exceptionStream.Println("\nTEST: got expected fake exc:" + e.GetMessage());
                            e.PrintStackTrace(exceptionStream);
                            allowAlreadyClosed = true;
                        }
                        else
                        {
                            Rethrow.Rethrow(e);
                        }
                    }
                }
            }

            try
            {
                iw.Dispose();
            }
            catch (Exception e)
            {
                if (e.GetMessage() != null && e.GetMessage().StartsWith("Fake IOException"))
                {
                    exceptionStream.Println("\nTEST: got expected fake exc:" + e.GetMessage());
                    e.PrintStackTrace(exceptionStream);
                    try
                    {
                        iw.Rollback();
                    }
                    catch (Exception t)
                    {
                    }
                }
                else
                {
                    Rethrow.Rethrow(e);
                }
            }

            dir.Dispose();
        }
        catch (Exception t)
        {
            System.@out.Println("Unexpected exception: dumping fake-exception-log:...");
            exceptionStream.Flush();
            System.@out.Println(exceptionLog.ToString(UTF_8));
            System.@out.Flush();
            Rethrow.Rethrow(t);
        }

        if (VERBOSE)
        {
            System.@out.Println("TEST PASSED: dumping fake-exception-log:...");
            System.@out.Println(exceptionLog.ToString(UTF_8));
        }
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.SIMPLE, false);
            tokenizer.SetEnableChecks(false); // TODO: can we turn this on? our filter is probably too evil
            TokenStream stream = tokenizer;
            // emit some payloads
            if (fieldName.Contains("payloads"))
            {
                stream = new MockVariableLengthPayloadFilter(new Random(analyzerSeed), stream);
            }

            stream = new CrankyTokenFilter(stream, new Random(analyzerSeed));
            return new TokenStreamComponents(tokenizer, stream);
        }

        private readonly // PrintStream exceptionStream = System.out;
        // create lots of non-aborting exceptions with a broken analyzer
        long analyzerSeed;
        public AnonymousAnalyzer(// PrintStream exceptionStream = System.out;
        // create lots of non-aborting exceptions with a broken analyzer
        long analyzerSeed)
        {
            this.analyzerSeed = analyzerSeed;
        }
    }
}