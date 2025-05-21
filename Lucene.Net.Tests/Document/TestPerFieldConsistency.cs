using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Document;
public class TestPerFieldConsistency : LuceneTestCase
{
    private static Org.Apache.Lucene.Document.Field RandomIndexedField(Random random, string fieldName)
    {
        FieldType fieldType = new FieldType();
        IndexOptions indexOptions = RandomPicks.RandomFrom(random, IndexOptions.Values());
        while (indexOptions == IndexOptions.NONE)
        {
            indexOptions = RandomPicks.RandomFrom(random, IndexOptions.Values());
        }

        fieldType.SetIndexOptions(indexOptions);
        fieldType.SetStoreTermVectors(random.NextBoolean());
        if (fieldType.StoreTermVectors())
        {
            fieldType.SetStoreTermVectorPositions(random.NextBoolean());
            if (fieldType.StoreTermVectorPositions())
            {
                fieldType.SetStoreTermVectorPayloads(random.NextBoolean());
                fieldType.SetStoreTermVectorOffsets(random.NextBoolean());
            }
        }

        fieldType.SetOmitNorms(random.NextBoolean());
        fieldType.SetStored(random.NextBoolean());
        fieldType.Freeze();
        return new Org.Apache.Lucene.Document.Field(fieldName, "randomValue", fieldType);
    }

    private static Org.Apache.Lucene.Document.Field RandomPointField(Random random, string fieldName)
    {
        switch (random.NextInt(4))
        {
            case 0:
                return new LongPoint(fieldName, RandomLong());
            case 1:
                return new IntPoint(fieldName, RandomInt());
            case 2:
                return new DoublePoint(fieldName, RandomDouble());
            default:
                return new FloatPoint(fieldName, RandomFloat());
                break;
        }
    }

    private static Org.Apache.Lucene.Document.Field RandomDocValuesField(Random random, string fieldName)
    {
        switch (random.NextInt(4))
        {
            case 0:
                return new BinaryDocValuesField(fieldName, new BytesRef("randomValue"));
            case 1:
                return new NumericDocValuesField(fieldName, RandomLong());
            case 2:
                return new DoubleDocValuesField(fieldName, RandomDouble());
            default:
                return new SortedSetDocValuesField(fieldName, new BytesRef("randomValue"));
                break;
        }
    }

    private static Org.Apache.Lucene.Document.Field RandomKnnVectorField(Random random, string fieldName)
    {
        VectorSimilarityFunction similarityFunction = RandomPicks.RandomFrom(random, VectorSimilarityFunction.Values());
        float[] values = new float[RandomIntBetween(1, 10)];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = RandomFloat();
        }

        return new KnnFloatVectorField(fieldName, values, similarityFunction);
    }

    private static Org.Apache.Lucene.Document.Field[] RandomFieldsWithTheSameName(string fieldName)
    {
        Org.Apache.Lucene.Document.Field textField = RandomIndexedField(Random(), fieldName);
        Org.Apache.Lucene.Document.Field docValuesField = RandomDocValuesField(Random(), fieldName);
        Org.Apache.Lucene.Document.Field pointField = RandomPointField(Random(), fieldName);
        Org.Apache.Lucene.Document.Field vectorField = RandomKnnVectorField(Random(), fieldName);
        return new Org.Apache.Lucene.Document.Field[]
        {
            textField,
            docValuesField,
            pointField,
            vectorField
        };
    }

    private static void DoTestDocWithMissingSchemaOptionsThrowsError(Org.Apache.Lucene.Document.Field[] fields, int missing, Org.Apache.Lucene.Index.IndexWriter writer, string errorMsg)
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        for (int i = 0; i < fields.Length; i++)
        {
            if (i != missing)
            {
                doc.Add(fields[i]);
            }
        }

        ArgumentException exception = ExpectThrows(typeof(ArgumentException), (() => writer.AddDocument(doc)));
        AssertTrue("'" + errorMsg + "' not found in '" + exception.GetMessage() + "'", exception.GetMessage().Contains(errorMsg));
    }

    private static void DoTestDocWithExtraSchemaOptionsThrowsError(Org.Apache.Lucene.Document.Field existing, Org.Apache.Lucene.Document.Field extra, Org.Apache.Lucene.Index.IndexWriter writer, string errorMsg)
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(existing);
        doc.Add(extra);
        ArgumentException exception = ExpectThrows(typeof(ArgumentException), (() => writer.AddDocument(doc)));
        AssertTrue("'" + errorMsg + "' not found in '" + exception.GetMessage() + "'", exception.GetMessage().Contains(errorMsg));
    }

    public virtual void TestDocWithMissingSchemaOptionsThrowsError()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE)))
        {
            Org.Apache.Lucene.Document.Field[] fields = RandomFieldsWithTheSameName("myfield");
            Org.Apache.Lucene.Document.Document doc0 = new Org.Apache.Lucene.Document.Document();
            foreach (Org.Apache.Lucene.Document.Field field in fields)
            {
                doc0.Add(field);
            }

            writer.AddDocument(doc0);
            // the same segment: indexing a doc with a missing field throws error
            int numNotIndexedDocs = 0;
            for (int missingFieldIdx = 0; missingFieldIdx < fields.Length; missingFieldIdx++)
            {
                numNotIndexedDocs++;
                DoTestDocWithMissingSchemaOptionsThrowsError(fields, missingFieldIdx, writer, "Inconsistency of field data structures across documents for field [myfield] of doc [" + numNotIndexedDocs + "].");
            }

            writer.Flush();
            using (IndexReader reader = DirectoryReader.Open(writer))
            {
                AssertEquals(1, reader.Leaves().Count);
                AssertEquals(1, reader.Leaves()[0].Reader().NumDocs());
                AssertEquals(numNotIndexedDocs, reader.Leaves()[0].Reader().NumDeletedDocs());
            }

            // diff segment, same index: indexing a doc with a missing field throws error
            numNotIndexedDocs = 0;
            for (int missingFieldIdx = 0; missingFieldIdx < fields.Length; missingFieldIdx++)
            {
                numNotIndexedDocs++;
                DoTestDocWithMissingSchemaOptionsThrowsError(fields, missingFieldIdx, writer, "cannot change field \"myfield\" from ");
            }

            // add document with correct data structures
            writer.AddDocument(doc0);
            writer.Flush();
            using (IndexReader reader = DirectoryReader.Open(writer))
            {
                AssertEquals(2, reader.Leaves().Count);
                AssertEquals(1, reader.Leaves()[1].Reader().NumDocs());
                AssertEquals(numNotIndexedDocs, reader.Leaves()[1].Reader().NumDeletedDocs());
            }
        }
    }

    public virtual void TestDocWithExtraSchemaOptionsThrowsError()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE)))
        {
            Org.Apache.Lucene.Document.Field[] fields = RandomFieldsWithTheSameName("myfield");
            Org.Apache.Lucene.Document.Document doc0 = new Org.Apache.Lucene.Document.Document();
            int existingFieldIdx = RandomIntBetween(0, fields.Length - 1);
            doc0.Add(fields[existingFieldIdx]);
            writer.AddDocument(doc0);
            // the same segment: indexing a field with extra field indexing options returns error
            int numNotIndexedDocs = 0;
            for (int extraFieldIndex = 0; extraFieldIndex < fields.Length; extraFieldIndex++)
            {
                if (extraFieldIndex == existingFieldIdx)
                    continue;
                numNotIndexedDocs++;
                DoTestDocWithExtraSchemaOptionsThrowsError(fields[existingFieldIdx], fields[extraFieldIndex], writer, "Inconsistency of field data structures across documents for field [myfield] of doc [" + numNotIndexedDocs + "].");
            }

            writer.Flush();
            using (IndexReader reader = DirectoryReader.Open(writer))
            {
                AssertEquals(1, reader.Leaves().Count);
                AssertEquals(1, reader.Leaves()[0].Reader().NumDocs());
                AssertEquals(numNotIndexedDocs, reader.Leaves()[0].Reader().NumDeletedDocs());
            }

            // diff segment, same index: indexing a field with extra field indexing options returns error
            numNotIndexedDocs = 0;
            for (int extraFieldIndex = 0; extraFieldIndex < fields.Length; extraFieldIndex++)
            {
                if (extraFieldIndex == existingFieldIdx)
                    continue;
                numNotIndexedDocs++;
                DoTestDocWithExtraSchemaOptionsThrowsError(fields[existingFieldIdx], fields[extraFieldIndex], writer, "cannot change field \"myfield\" from ");
            }

            // add document with correct data structures
            writer.AddDocument(doc0);
            writer.Flush();
            using (IndexReader reader = DirectoryReader.Open(writer))
            {
                AssertEquals(2, reader.Leaves().Count);
                AssertEquals(1, reader.Leaves()[1].Reader().NumDocs());
                AssertEquals(numNotIndexedDocs, reader.Leaves()[1].Reader().NumDeletedDocs());
            }
        }
    }
}