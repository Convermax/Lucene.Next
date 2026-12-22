using Lucene.Document;
using static Lucene.Index.FrozenBufferedUpdates;
using Lucene.Search;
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

namespace Lucene.Index;
public class TestFrozenBufferedUpdates : LuceneTestCase
{
    private class PreferSeekExactLeafReader : FilterLeafReader
    {
        public PreferSeekExactLeafReader(LeafReader @in) : base(@in)
        {
        }

        public override Terms Terms(string field)
        {
            return new AnonymousLuceneIndexFilterLeafReaderFilterTerms(@in.Terms(field));
        }

        private sealed class AnonymousLuceneIndexFilterLeafReaderFilterTermsEnum : Lucene.Index.FilterLeafReader.FilterTermsEnum
        {
            public AnonymousLuceneIndexFilterLeafReaderFilterTermsEnum(Lucene.Index.TermsEnum @in) : base(@in)
            {
            }

            public override bool PreferSeekExact()
            {
                return true;
            }
        }

        private sealed class AnonymousLuceneIndexFilterLeafReaderFilterTerms : Lucene.Index.FilterLeafReader.FilterTerms
        {
            public AnonymousLuceneIndexFilterLeafReaderFilterTerms(Terms @in) : base(@in)
            {
            }

            public override Lucene.Index.TermsEnum GetEnumerator()
            {
                return new AnonymousLuceneIndexFilterLeafReaderFilterTermsEnum(@in.GetEnumerator());
            }
        }

        public override IndexReader.CacheHelper GetCoreCacheHelper()
        {
            return this.@in.GetCoreCacheHelper();
        }

        public override IndexReader.CacheHelper GetReaderCacheHelper()
        {
            return this.@in.GetReaderCacheHelper();
        }
    }

    public virtual void TestTermDocsIterator()
    {
        for (int j = 0; j < 5; j++)
        {
            using (Lucene.Store.Directory dir = NewDirectory())
            using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                bool duplicates = Random().NextBoolean();
                bool nonMatches = Random().NextBoolean();
                BytesRefArray array = new BytesRefArray(Counter.NewCounter());
                int numDocs = 10 + Random().NextInt(1000);
                HashSet<BytesRef> randomIds = new HashSet<BytesRef>();
                for (int i = 0; i < numDocs; i++)
                {
                    BytesRef id;
                    do
                    {
                        id = new BytesRef(TestUtil.RandomRealisticUnicodeString(Random()));
                    }
                    while (randomIds.Add(id) == false);
                }

                IList<BytesRef> asList = new List<BytesRef>(randomIds);
                foreach (BytesRef @ref in randomIds)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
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
                using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
                {
                    bool sorted = Random().NextBoolean();
                    bool preferSeekExact = Random().NextBoolean();
                    BytesRefIterator values = sorted ? array.GetEnumerator(Comparator.NaturalOrder<BytesRef>()) : array.GetEnumerator();
                    AssertEquals(1, reader.Leaves().Count);
                    LeafReader leafReader = reader.Leaves()[0].Reader();
                    if (preferSeekExact)
                    {
                        leafReader = new PreferSeekExactLeafReader(leafReader);
                    }

                    TermDocsIterator iterator = new TermDocsIterator(leafReader, sorted);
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