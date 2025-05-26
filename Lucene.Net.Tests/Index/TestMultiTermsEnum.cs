using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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
public class TestMultiTermsEnum : LuceneTestCase
{
    // LUCENE-6826
    public virtual void TestNoTermsInField()
    {
        Org.Apache.Lucene.Store.Directory directory = new ByteBuffersDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(directory, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        document.Add(new StringField("deleted", "0", Field.Store.YES));
        writer.AddDocument(document);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        Org.Apache.Lucene.Store.Directory directory2 = new ByteBuffersDirectory();
        writer = new Org.Apache.Lucene.Index.IndexWriter(directory2, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        IList<LeafReaderContext> leaves = reader.Leaves();
        CodecReader[] codecReaders = new CodecReader[leaves.Count];
        for (int i = 0; i < leaves.Count; i++)
        {
            codecReaders[i] = new MigratingCodecReader((CodecReader)(leaves[i].Reader()));
        }

        // <- bang
        writer.AddIndexes(codecReaders);
        IOUtils.Dispose(writer, reader, directory);
    }

    private class MigratingCodecReader : FilterCodecReader
    {
        internal MigratingCodecReader(CodecReader @in) : base(@in)
        {
        }

        public override FieldsProducer GetPostingsReader()
        {
            return new MigratingFieldsProducer(base.GetPostingsReader(), GetFieldInfos());
        }

        private class MigratingFieldsProducer : BaseMigratingFieldsProducer
        {
            internal MigratingFieldsProducer(FieldsProducer @delegate, FieldInfos newFieldInfo) : base(@delegate, newFieldInfo)
            {
            }

            public override Terms Terms(string field)
            {
                if ("deleted".Equals(field))
                {
                    Terms deletedTerms = base.Terms("deleted");
                    if (deletedTerms != null)
                    {
                        return new ValueFilteredTerms(deletedTerms, new BytesRef("1"));
                    }

                    return null;
                }
                else
                {
                    return base.Terms(field);
                }
            }

            protected override FieldsProducer Create(FieldsProducer @delegate, FieldInfos newFieldInfo)
            {
                return new MigratingFieldsProducer(@delegate, newFieldInfo);
            }

            private class ValueFilteredTerms : Terms
            {
                private readonly Terms @delegate;
                private readonly BytesRef value;
                public ValueFilteredTerms(Terms @delegate, BytesRef value)
                {
                    this.@delegate = @delegate;
                    this.value = value;
                }

                public override Org.Apache.Lucene.Index.TermsEnum GetEnumerator()
                {
                    return new AnonymousFilteredTermsEnum(@delegate.GetEnumerator(), this);
                }

                private sealed class AnonymousFilteredTermsEnum : FilteredTermsEnum
                {
                    protected override AcceptStatus Accept(BytesRef term)
                    {
                        int comparison = term.CompareTo(this.pclass.value);
                        if (comparison < 0)
                        {
                            // I don't think it will actually get here because they are supposed to call
                            // nextSeekTerm
                            // to get the initial term to seek to.
                            return AcceptStatus.NO_AND_SEEK;
                        }
                        else if (comparison > 0)
                        {
                            return AcceptStatus.END;
                        }
                        else
                        {
                            // comparison == 0
                            return AcceptStatus.YES;
                        }
                    }

                    protected override BytesRef NextSeekTerm(BytesRef currentTerm)
                    {
                        if (currentTerm == null || currentTerm.CompareTo(this.pclass.value) < 0)
                        {
                            return this.pclass.value;
                        }

                        return null;
                    }

                    private readonly Org.Apache.Lucene.Index.TermsEnum tenum;
                    private readonly ValueFilteredTerms pclass;
                    public AnonymousFilteredTermsEnum(Org.Apache.Lucene.Index.TermsEnum tenum, ValueFilteredTerms pclass) : base(tenum)
                    {
                        this.pclass = pclass;
                    }
                }

                public override long Size()
                {
                    throw new NotSupportedException();
                }

                public override long GetSumTotalTermFreq()
                {
                    throw new NotSupportedException();
                }

                public override long GetSumDocFreq()
                {
                    throw new NotSupportedException();
                }

                public override int GetDocCount()
                {
                    throw new NotSupportedException();
                }

                public override bool HasFreqs()
                {
                    return @delegate.HasFreqs();
                }

                public override bool HasOffsets()
                {
                    return @delegate.HasOffsets();
                }

                public override bool HasPositions()
                {
                    return @delegate.HasPositions();
                }

                public override bool HasPayloads()
                {
                    return @delegate.HasPayloads();
                }
            }
        }

        private class BaseMigratingFieldsProducer : FieldsProducer
        {
            private readonly FieldsProducer @delegate;
            private readonly FieldInfos newFieldInfo;
            public BaseMigratingFieldsProducer(FieldsProducer @delegate, FieldInfos newFieldInfo)
            {
                this.@delegate = @delegate;
                this.newFieldInfo = newFieldInfo;
            }

            public override IEnumerator<string> GetEnumerator()
            {
                IEnumerator<FieldInfo> fieldInfoIterator = newFieldInfo.GetEnumerator();
                return new AnonymousIEnumerator(fieldInfoIterator);
            }

            private sealed class AnonymousIEnumerator : IEnumerator<string>
            {
                public bool HasNext()
                {
                    return fieldInfoIterator.HasNext();
                }

                public void Remove()
                {
                    throw new NotSupportedException();
                }

                public string Next()
                {
                    return fieldInfoIterator.Next().name;
                }

                string System.Collections.Generic.IEnumerator<string>.Current
                {
                    get
                    {
                        throw new NotImplementedException();
                    }
                }

                public bool MoveNext()
                {
                    throw new NotImplementedException();
                }

                public void Reset()
                {
                    throw new NotImplementedException();
                }

                object System.Collections.IEnumerator.Current
                {
                    get
                    {
                        throw new NotImplementedException();
                    }
                }

                public void Dispose()
                {
                    throw new NotImplementedException();
                }

                private readonly IEnumerator<FieldInfo> fieldInfoIterator;
                public AnonymousIEnumerator(IEnumerator<FieldInfo> fieldInfoIterator)
                {
                    this.fieldInfoIterator = fieldInfoIterator;
                }
            }

            public override int Size()
            {
                return newFieldInfo.Count();
            }

            public override Terms Terms(string field)
            {
                return @delegate.Terms(field);
            }

            public override FieldsProducer GetMergeInstance()
            {
                return Create(@delegate.GetMergeInstance(), newFieldInfo);
            }

            protected virtual FieldsProducer Create(FieldsProducer @delegate, FieldInfos newFieldInfo)
            {
                return new BaseMigratingFieldsProducer(@delegate, newFieldInfo);
            }

            public override void CheckIntegrity()
            {
                @delegate.CheckIntegrity();
            }

            public override void Dispose()
            {
                @delegate.Dispose();
            }
        }

        public override CacheHelper GetCoreCacheHelper()
        {
            return null;
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return null;
        }
    }
}
