using Lucene.Codecs;
using Lucene.Store;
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
public sealed class CharacterDefinitionWriter<T>
{
    private readonly Type implClazz;
    private readonly byte[] characterCategoryMap = new byte[0x10000];
    private readonly int classCount;
    private readonly bool[] invokeMap;
    private readonly bool[] groupMap;
    private readonly CharacterDefinition.LookupCharacterClass lookupCharClass;
    /// <summary>
    /// Constructor for building. TODO: remove write access
    /// </summary>
    public CharacterDefinitionWriter(Type implClazz, byte defaultValue, int classCount, CharacterDefinition.LookupCharacterClass lookupCharClass)
    {
        this.implClazz = implClazz;
        DummyArrays.Fill(characterCategoryMap, defaultValue);
        this.invokeMap = new bool[classCount];
        this.groupMap = new bool[classCount];
        this.classCount = classCount;
        this.lookupCharClass = lookupCharClass;
    }

    /// <summary>
    /// Put mapping from unicode code point to character class.
    /// </summary>
    /// <param name = "codePoint">code point</param>
    /// <param name = "characterClassName">character class name</param>
    public void PutCharacterCategory(int codePoint, string characterClassName)
    {
        // use first
        characterClassName = characterClassName.SplitJava(" ")[0];
        // category
        // class
        // Override Nakaguro
        if (codePoint == 0x30FB)
        {
            characterClassName = "SYMBOL";
        }

        characterCategoryMap[codePoint] = lookupCharClass.LookupCharacterClass(characterClassName);
    }

    public void PutInvokeDefinition(string characterClassName, int invoke, int group, int length)
    {
        byte characterClass = lookupCharClass.LookupCharacterClass(characterClassName);
        invokeMap[characterClass] = invoke == 1;
        groupMap[characterClass] = group == 1; // TODO: length def ignored
    }

    private string GetBaseFileName()
    {
        return implClazz.GetName().Replace('.', '/');
    }

    public void Write(System.IO.DirectoryInfo baseDir, string charDefCodecHeader, int charDefCodecVersion)
    {
        System.IO.DirectoryInfo path = (DirectoryInfo)baseDir.Resolve(GetBaseFileName() + CharacterDefinition.FILENAME_SUFFIX);
        Files.CreateDirectories(path.GetParent());
        using (System.IO.Stream os = new System.IO.BufferedStream(Files.NewOutputStream(path)))
        {
            Lucene.Store.DataOutput @out = new OutputStreamDataOutput(os);
            CodecUtil.WriteHeader(@out, charDefCodecHeader, charDefCodecVersion);
            @out.WriteBytes(characterCategoryMap, 0, characterCategoryMap.Length);
            for (int i = 0; i < classCount; i++)
            {
                byte b = (byte)(((invokeMap[i] ? 0x01 : 0x00) | (groupMap[i] ? 0x02 : 0x00)));
                @out.WriteByte(b);
            }
        }
    }
}