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
using static System.RandomizedTest;

namespace Lucene.Document;
public class TestPerFieldConsistency : LuceneTestCase
{
    private static Lucene.Document.Field RandomIndexedField(Random random, string fieldName)
    {
        FieldType fieldType = new FieldType();
        IndexOptions indexOptions = RandomPicks.RandomFrom(random, Enum.GetValues<IndexOptions>());
        while (indexOptions == IndexOptions.NONE)
        {
            indexOptions = RandomPicks.RandomFrom(random, Enum.GetValues<IndexOptions>());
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
        return new Lucene.Document.Field(fieldName, "randomValue", fieldType);
    }

    private static Lucene.Document.Field RandomPointField(Random random, string fieldName)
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

    private static Lucene.Document.Field RandomDocValuesField(Random random, string fieldName)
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

    private static Lucene.Document.Field RandomKnnVectorField(Random random, string fieldName)
    {
        VectorSimilarityFunction similarityFunction = RandomPicks.RandomFrom(random, Enum.GetValues<VectorSimilarityFunction>());
        float[] values = new float[RandomIntBetween(1, 10)];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = RandomFloat();
        }

        return new KnnFloatVectorField(fieldName, values, similarityFunction);
    }

    private static Lucene.Document.Field[] RandomFieldsWithTheSameName(string fieldName)
    {
        Lucene.Document.Field textField = RandomIndexedField(Random(), fieldName);
        Lucene.Document.Field docValuesField = RandomDocValuesField(Random(), fieldName);
        Lucene.Document.Field pointField = RandomPointField(Random(), fieldName);
        Lucene.Document.Field vectorField = RandomKnnVectorField(Random(), fieldName);
        return new Lucene.Document.Field[]
        {
            textField,
            docValuesField,
            pointField,
            vectorField
        };
    }

    private static void DoTestDocWithMissingSchemaOptionsThrowsError(Lucene.Document.Field[] fields, int missing, Lucene.Index.IndexWriter writer, string errorMsg)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        for (int i = 0; i < fields.Length; i++)
        {
            if (i != missing)
            {
                doc.Add(fields[i]);
            }
        }

        ArgumentException exception = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => writer.AddDocument(doc)));
        AssertTrue("'" + errorMsg + "' not found in '" + exception.GetMessage() + "'", exception.GetMessage().Contains(errorMsg));
    }

    private static void DoTestDocWithExtraSchemaOptionsThrowsError(Lucene.Document.Field existing, Lucene.Document.Field extra, Lucene.Index.IndexWriter writer, string errorMsg)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(existing);
        doc.Add(extra);
        ArgumentException exception = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => writer.AddDocument(doc)));
        AssertTrue("'" + errorMsg + "' not found in '" + exception.GetMessage() + "'", exception.GetMessage().Contains(errorMsg));
    }

    public virtual void TestDocWithMissingSchemaOptionsThrowsError()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE)))
        {
            Lucene.Document.Field[] fields = RandomFieldsWithTheSameName("myfield");
            Lucene.Document.Document doc0 = new Lucene.Document.Document();
            foreach (Lucene.Document.Field field in fields)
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
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE)))
        {
            Lucene.Document.Field[] fields = RandomFieldsWithTheSameName("myfield");
            Lucene.Document.Document doc0 = new Lucene.Document.Document();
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