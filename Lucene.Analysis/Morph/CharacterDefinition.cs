using Lucene.Codecs;
using Lucene.Store;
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

namespace Lucene.Analysis.Morph;
public abstract class CharacterDefinition
{
    public static readonly string FILENAME_SUFFIX = ".dat";
    protected readonly byte[] characterCategoryMap = new byte[0x10000];
    private readonly bool[] invokeMap;
    private readonly bool[] groupMap;
    protected CharacterDefinition(IOSupplier<System.IO.Stream> charDefResource, string charDefCodecHeader, int charDefCodecVersion, int classCount)
    {
        using (System.IO.Stream @is = charDefResource.Get())
        {
            Lucene.Store.DataInput @in = new InputStreamDataInput(@is);
            CodecUtil.CheckHeader(@in, charDefCodecHeader, charDefCodecVersion, charDefCodecVersion);
            @in.ReadBytes(characterCategoryMap, 0, characterCategoryMap.Length);
            this.invokeMap = new bool[classCount];
            this.groupMap = new bool[classCount];
            for (int i = 0; i < classCount; i++)
            {
                byte b = @in.ReadByte();
                invokeMap[i] = (b & 0x01) != 0;
                groupMap[i] = (b & 0x02) != 0;
            }
        }
    }

    public virtual byte GetCharacterClass(char c)
    {
        return characterCategoryMap[c];
    }

    public virtual bool IsInvoke(char c)
    {
        return invokeMap[characterCategoryMap[c]];
    }

    public virtual bool IsGroup(char c)
    {
        return groupMap[characterCategoryMap[c]];
    }

    /// <summary>
    /// Functional interface to lookup character class
    /// </summary>
    public interface LookupCharacterClass
    {
        /// <summary>
        /// looks up character class for given class name
        /// </summary>
        byte LookupCharacterClass(string characterClassName);
    }
}