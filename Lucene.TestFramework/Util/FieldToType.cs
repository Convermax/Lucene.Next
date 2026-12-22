using Lucene.Document;
using Lucene.Index;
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

namespace Lucene.Tests.Util;
internal class FieldToType : BeforeAfterCallback
{
    private readonly Dictionary<string, FieldType> fieldToType = new Dictionary<string, FieldType>();
    public virtual void After()
    {
        Reset();
    }

    internal virtual void Reset()
    {
        lock (this)
        {
            fieldToType.Clear();
        }
    }

    private static Lucene.Document.Field CreateField(string name, object value, FieldType fieldType)
    {
        if (value is string)
        {
            return new Lucene.Document.Field(name, (string)(value), fieldType);
        }
        else if (value is BytesRef)
        {
            return new Lucene.Document.Field(name, (BytesRef)(value), fieldType);
        }
        else
        {
            throw new ArgumentException("value must be String or BytesRef");
        }
    }

    public virtual Lucene.Document.Field NewField(Random random, string name, object value, FieldType type)
    {
        lock (this)
        {
            fieldToType.TryGetValue(name, out FieldType prevType);
            if (prevType != null)
            {
                // always use the same fieldType for the same field name
                return CreateField(name, value, prevType);
            }

            FieldType newType = new FieldType(type);
            if (!newType.IsStored && random.NextBoolean())
            {
                // randomly store it
                newType.SetStored(true);
            }

            if (newType.IndexOptions != IndexOptions.NONE && newType.IndexOptions != IndexOptions.DOCS_AND_CUSTOM_FREQS)
            {
                if (!newType.StoreTermVectors && random.NextBoolean())
                {
                    newType.SetStoreTermVectors(true);
                    if (!newType.StoreTermVectorPositions)
                    {
                        newType.SetStoreTermVectorPositions(random.NextBoolean());
                        if (newType.StoreTermVectorPositions)
                        {
                            if (!newType.StoreTermVectorPayloads())
                            {
                                newType.SetStoreTermVectorPayloads(random.NextBoolean());
                            }
                        }
                    }

                    // Check for strings as offsets are disallowed on binary fields
                    if (value is string && !newType.StoreTermVectorOffsets())
                    {
                        newType.SetStoreTermVectorOffsets(random.NextBoolean());
                    }

                    if (LuceneTestCaseParent.VERBOSE)
                    {
                        DummySystem.@out.Println("NOTE: LuceneTestCase: upgrade name=" + name + " type=" + newType);
                    }
                }
            }

            newType.Freeze();
            fieldToType.Put(name, newType);
            return CreateField(name, value, newType);
        }
    }
}