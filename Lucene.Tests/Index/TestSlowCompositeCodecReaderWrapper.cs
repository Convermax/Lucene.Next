using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
using Lucene.Util;
using Lucene.Search;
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

namespace Lucene.Index;
public class TestSlowCompositeCodecReaderWrapper : LuceneTestCase
{
    /// <summary>
    /// Copying merged vector values must work when some of the segments have no vectors.
    /// </summary>
    public virtual void TestCopyVectorValuesWithSegmentsMissingTheField()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE);
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                w.AddDocument(VectorDoc(1));
                w.Commit();
                // a segment that has neither of the vector fields
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new StringField("id", "no-vectors", Field.Store.NO));
                w.AddDocument(doc);
                w.Commit();
                w.AddDocument(VectorDoc(2));
                w.Commit();
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                AssertEquals(3, reader.Leaves().Count);
                IList<CodecReader> codecReaders = new List<CodecReader>();
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    codecReaders.Add((CodecReader)ctx.Reader());
                }

                CodecReader composite = SlowCompositeCodecReaderWrapper.Wrap(codecReaders);

                FloatVectorValues floats = composite.GetFloatVectorValues("float").Copy();
                AssertEquals(2, floats.Size());
                KnnVectorValues.DocIndexIterator it = floats.GetEnumerator();
                AssertEquals(0, it.NextDoc());
                AssertArrayEquals(new float[] { 1, 0, 0, 0 }, floats.VectorValue(it.Index()), 0F);
                AssertEquals(2, it.NextDoc());
                AssertArrayEquals(new float[] { 2, 0, 0, 0 }, floats.VectorValue(it.Index()), 0F);
                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it.NextDoc());

                ByteVectorValues bytes = composite.GetByteVectorValues("byte").Copy();
                AssertEquals(2, bytes.Size());
                it = bytes.GetEnumerator();
                AssertEquals(0, it.NextDoc());
                AssertArrayEquals(new byte[] { 1, 0, 0, 0 }, bytes.VectorValue(it.Index()));
                AssertEquals(2, it.NextDoc());
                AssertArrayEquals(new byte[] { 2, 0, 0, 0 }, bytes.VectorValue(it.Index()));
                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it.NextDoc());
            }
        }
    }

    private static Lucene.Document.Document VectorDoc(int value)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new KnnFloatVectorField("float", new float[] { value, 0, 0, 0 }, VectorSimilarityFunction.EUCLIDEAN));
        doc.Add(new KnnByteVectorField("byte", new byte[] { (byte)value, 0, 0, 0 }, VectorSimilarityFunction.EUCLIDEAN));
        return doc;
    }
}
