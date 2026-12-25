using Lucene.Codecs;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Analysis.Morph;

/// <summary>
/// Character category data.
/// </summary>
public abstract class CharacterDefinition
{
    public static readonly string FilenameSuffix = ".dat";
    protected readonly byte[] characterCategoryMap = new byte[0x10000];
    private readonly bool[] invokeMap;
    private readonly bool[] groupMap;
    protected CharacterDefinition(IOSupplier<Stream> charDefResource, string charDefCodecHeader, int charDefCodecVersion, int classCount)
    {
        using (Stream @is = charDefResource())
        {
            DataInput @in = new InputStreamDataInput(@is);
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
    public interface ILookupCharacterClass
    {
        /// <summary>
        /// looks up character class for given class name
        /// </summary>
        byte LookupCharacterClass(string characterClassName);
    }
}
