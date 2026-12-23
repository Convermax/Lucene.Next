using Lucene.Codecs;
using Lucene.Codecs.Uniformsplit;
using Lucene.Index;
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

namespace Lucene.Codecs.Uniformsplit.Sharedterms;
public class STBlockLine : BlockLine
{
    /// <summary>
    /// List of the fields ond their TermStates for this block line. Only used for writing.
    /// </summary>
    protected readonly IList<FieldMetadataTermState> termStates;
    public STBlockLine(TermBytes termBytes, IList<FieldMetadataTermState> termStates) : base(termBytes, null)
    {
        if (Asserts.Enabled && !(!termStates.IsEmpty()))
            throw new InvalidOperationException("!termStates.IsEmpty()");
        this.termStates = new List<FieldMetadataTermState>(termStates);
    }

    /// <summary>
    /// Collects the {@link FieldMetadata} of all fields listed in this line.
    /// </summary>
    /// <param name = "collector">Receives the collected {@link FieldMetadata}.</param>
    public virtual void CollectFields(ICollection<FieldMetadata> collector)
    {
        foreach (FieldMetadataTermState fieldTermState in termStates)
        {
            collector.Add(fieldTermState.fieldMetadata);
        }
    }

    /// <summary>
    /// Reads block lines encoded incrementally, with all fields corresponding to the term of the line.
    /// 
    /// <p>This class extends {@link lucene.codecs.uniformsplit.BlockLine.Serializer}, so it
    /// keeps a state of the previous term read to decode the next term.
    /// </summary>
    public class Serializer : BlockLine.Serializer
    {
        /// <summary>
        /// Writes all the {@link BlockTermState} of the provided {@link STBlockLine} to the given
        /// output.
        /// </summary>
        public virtual void WriteLineTermStates(Lucene.Store.DataOutput termStatesOutput, STBlockLine line, DeltaBaseTermStateSerializer encoder)
        {
            FieldMetadataTermState fieldMetadataTermState;
            int size = line.termStates.Count;
            if (Asserts.Enabled && !(size > 0))
                throw new InvalidOperationException("not valid block line with :" + size + " lines.");
            if (size == 1)
            {
                // When there is only 1 field, write its id as negative, followed by the field TermState.
                int fieldID = line.termStates[0].fieldMetadata.GetFieldInfo().number;
                termStatesOutput.WriteZInt(-fieldID);
                fieldMetadataTermState = line.termStates[0];
                encoder.WriteTermState(termStatesOutput, fieldMetadataTermState.fieldMetadata.GetFieldInfo(), fieldMetadataTermState.state);
                return;
            }

            termStatesOutput.WriteZInt(size);
            // First iteration writes the fields ids.
            for (int i = 0; i < size; i++)
            {
                fieldMetadataTermState = line.termStates[i];
                termStatesOutput.WriteVInt(fieldMetadataTermState.fieldMetadata.GetFieldInfo().number);
            }

            // Second iteration writes the corresponding field TermStates.
            for (int i = 0; i < size; i++)
            {
                fieldMetadataTermState = line.termStates[i];
                encoder.WriteTermState(termStatesOutput, fieldMetadataTermState.fieldMetadata.GetFieldInfo(), fieldMetadataTermState.state);
            }
        }

        /// <summary>
        /// Reads a single {@link BlockTermState} for the provided field in the current block line of the
        /// provided input.
        /// </summary>
        /// <param name = "termStatesInput">Data input to read the {@link BlockTermState} from.</param>
        /// <param name = "blockHeader">Current block header.</param>
        /// <param name = "reuse">A previous {@link BlockTermState} to reuse; or null to create a new one.</param>
        /// <returns>The {@link BlockTermState} corresponding to the provided field id; or null if the
        ///     field does not occur in the line.</returns>
        public virtual BlockTermState ReadTermStateForField(int fieldId, Lucene.Store.DataInput termStatesInput, DeltaBaseTermStateSerializer termStateSerializer, BlockHeader blockHeader, FieldInfos fieldInfos, BlockTermState reuse)
        {
            if (Asserts.Enabled && !(fieldId >= 0))
                throw new InvalidOperationException("fieldId>=0");
            int numFields = termStatesInput.ReadZInt();
            if (numFields <= 0)
            {
                int readFieldId = -numFields;
                if (fieldId == readFieldId)
                {
                    return termStateSerializer.ReadTermState(blockHeader.GetBaseDocsFP(), blockHeader.GetBasePositionsFP(), blockHeader.GetBasePayloadsFP(), termStatesInput, fieldInfos.FieldInfo(readFieldId), reuse);
                }

                return null;
            }

            bool isFieldInList = false;
            int[] readFieldIds = new int[numFields];
            for (int i = 0; i < numFields; i++)
            {
                int readFieldId = termStatesInput.ReadVInt();
                if (!isFieldInList && readFieldId > fieldId)
                {
                    // As the list of fieldIds is sorted we can return early if we find fieldId greater than
                    // the seek()ed one.
                    // But if we found the seek()ed one, we have to read all the list to get to the term state
                    // part afterward (there is no jump offset).
                    return null;
                }

                isFieldInList |= readFieldId == fieldId;
                readFieldIds[i] = readFieldId;
            }

            if (isFieldInList)
            {
                foreach (int readFieldId in readFieldIds)
                {
                    BlockTermState termState = termStateSerializer.ReadTermState(blockHeader.GetBaseDocsFP(), blockHeader.GetBasePositionsFP(), blockHeader.GetBasePayloadsFP(), termStatesInput, fieldInfos.FieldInfo(readFieldId), reuse);
                    if (fieldId == readFieldId)
                    {
                        return termState;
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Reads all the {@link BlockTermState} of all the field in the current block line of the
        /// provided input.
        /// </summary>
        /// <param name = "fieldTermStatesMap">Map filled with the term states for each field. It is cleared
        ///     first.</param>
        /// <remarks>@see#readTermStateForField</remarks>
        public virtual void ReadFieldTermStatesMap(Lucene.Store.DataInput termStatesInput, DeltaBaseTermStateSerializer termStateSerializer, BlockHeader blockHeader, FieldInfos fieldInfos, Dictionary<string, BlockTermState> fieldTermStatesMap)
        {
            fieldTermStatesMap.Clear();
            int numFields = termStatesInput.ReadZInt();
            if (numFields <= 0)
            {
                int fieldId = -numFields;
                fieldTermStatesMap.Put(fieldInfos.FieldInfo(fieldId).name, termStateSerializer.ReadTermState(blockHeader.GetBaseDocsFP(), blockHeader.GetBasePositionsFP(), blockHeader.GetBasePayloadsFP(), termStatesInput, fieldInfos.FieldInfo(fieldId), null));
                return;
            }

            foreach (int fieldId in ReadFieldIds(termStatesInput, numFields))
            {
                fieldTermStatesMap.Put(fieldInfos.FieldInfo(fieldId).name, termStateSerializer.ReadTermState(blockHeader.GetBaseDocsFP(), blockHeader.GetBasePositionsFP(), blockHeader.GetBasePayloadsFP(), termStatesInput, fieldInfos.FieldInfo(fieldId), null));
            }
        }

        /// <summary>
        /// Reads all the field ids in the current block line of the provided input.
        /// </summary>
        public virtual int[] ReadFieldIds(Lucene.Store.DataInput termStatesInput, int numFields)
        {
            int[] fieldIds = new int[numFields];
            for (int i = 0; i < numFields; i++)
            {
                fieldIds[i] = termStatesInput.ReadVInt();
            }

            return fieldIds;
        }
    }
}