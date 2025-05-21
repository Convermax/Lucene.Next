using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Index.FrozenBufferedUpdates;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Util;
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
public class TestFrozenBufferedUpdates : LuceneTestCase
{
    public virtual void TestTermDocsIterator()
    {
        for (int j = 0; j < 5; j++)
        {
            using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
            using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                bool duplicates = Random().NextBoolean();
                bool nonMatches = Random().NextBoolean();
                BytesRefArray array = new BytesRefArray(Counter.NewCounter());
                int numDocs = 10 + Random().NextInt(1000);
                HashSet<BytesRef> randomIds = new HashSet();
                for (int i = 0; i < numDocs; i++)
                {
                    BytesRef id;
                    do
                    {
                        id = new BytesRef(TestUtil.RandomRealisticUnicodeString(Random()));
                    }
                    while (randomIds.Add(id) == false);
                }

                IList<BytesRef> asList = new List(randomIds);
                foreach (BytesRef @ref in randomIds)
                {
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(new StringField("field", @ref, Field.Store.NO));
                    array.Append(@ref);
                    if (duplicates && Rarely())
                    {
                        array.Append(RandomPicks.RandomFrom(Random(), asList));
                    }

                    if (nonMatches && Rarely())
                    {
                        BytesRef id;
                        do
                        {
                            id = new BytesRef(TestUtil.RandomRealisticUnicodeString(Random()));
                        }
                        while (randomIds.Contains(id));
                        array.Append(id);
                    }

                    writer.AddDocument(doc);
                }

                writer.ForceMerge(1);
                writer.Commit();
                using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
                {
                    bool sorted = Random().NextBoolean();
                    BytesRefIterator values = sorted ? array.GetEnumerator(Comparator.NaturalOrder()) : array.GetEnumerator();
                    AssertEquals(1, reader.Leaves().Count);
                    TermDocsIterator iterator = new TermDocsIterator(reader.Leaves()[0].Reader(), sorted);
                    FixedBitSet bitSet = new FixedBitSet(reader.MaxDoc());
                    BytesRef @ref;
                    while ((@ref = values.Next()) != null)
                    {
                        DocIdSetIterator docIdSetIterator = iterator.NextTerm("field", @ref);
                        if (nonMatches == false)
                        {
                            AssertNotNull(docIdSetIterator);
                        }

                        if (docIdSetIterator != null)
                        {
                            int doc;
                            while ((doc = docIdSetIterator.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
                            {
                                if (duplicates == false)
                                {
                                    AssertFalse(bitSet[doc]);
                                }

                                bitSet.Set(doc);
                            }
                        }
                    }

                    AssertEquals(reader.MaxDoc(), bitSet.Cardinality());
                }
            }
        }
    }
}