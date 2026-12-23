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
public class GraphvizFormatter<T>
    where T : MorphData
{
    private static readonly string BOS_LABEL = "BOS";
    private static readonly string EOS_LABEL = "EOS";
    private static readonly string FONT_NAME = "Helvetica";
    private readonly ConnectionCosts costs;
    private readonly Dictionary<string, string> bestPathMap;
    private readonly StringBuilder sb = new StringBuilder();
    public GraphvizFormatter(ConnectionCosts costs)
    {
        this.costs = costs;
        this.bestPathMap = new Dictionary<string, string>();
        sb.Append(FormatHeader());
        sb.Append("  init [style=invis]\n");
        sb.Append("  init -> 0.0 [label=\"" + BOS_LABEL + "\"]\n");
    }

    public virtual string Finish()
    {
        sb.Append(FormatTrailer());
        return sb.ToString();
    }

    // Backtraces another incremental fragment:
    public virtual void OnBacktrace(DictionaryProvider<T> dictProvider, Viterbi.WrappedPositionArray<Viterbi.Position> positions, int lastBackTracePos, Viterbi.Position endPosData, int fromIDX, char[] fragment, bool isEnd)
    {
        SetBestPathMap(positions, lastBackTracePos, endPosData, fromIDX);
        sb.Append(FormatNodes(dictProvider, positions, lastBackTracePos, endPosData, fragment));
        if (isEnd)
        {
            sb.Append("  fini [style=invis]\n");
            sb.Append("  ");
            sb.Append(GetNodeID(endPosData.GetPos(), fromIDX));
            sb.Append(" -> fini [label=\"" + EOS_LABEL + "\"]");
        }
    }

    // Records which arcs make up the best bath:
    private void SetBestPathMap(Viterbi.WrappedPositionArray<Viterbi.Position> positions, int startPos, Viterbi.Position endPosData, int fromIDX)
    {
        bestPathMap.Clear();
        int pos = endPosData.GetPos();
        int bestIDX = fromIDX;
        while (pos > startPos)
        {
            Viterbi.Position posData = positions[pos];
            int backPos = posData.GetBackPos(bestIDX);
            int backIDX = posData.GetBackIndex(bestIDX);
            string toNodeID = GetNodeID(pos, bestIDX);
            string fromNodeID = GetNodeID(backPos, backIDX);
            if (Asserts.Enabled && !(!bestPathMap.ContainsKey(fromNodeID)))
                throw new InvalidOperationException("!bestPathMap.ContainsKey(fromNodeID)");
            if (Asserts.Enabled && !(!bestPathMap.ContainsValue(toNodeID)))
                throw new InvalidOperationException("!bestPathMap.ContainsValue(toNodeID)");
            bestPathMap.Put(fromNodeID, toNodeID);
            pos = backPos;
            bestIDX = backIDX;
        }
    }

    private string FormatNodes(DictionaryProvider<T> dictProvider, Viterbi.WrappedPositionArray<Viterbi.Position> positions, int startPos, Viterbi.Position endPosData, char[] fragment)
    {
        StringBuilder sb = new StringBuilder();
        // Output nodes
        for (int pos = startPos + 1; pos <= endPosData.GetPos(); pos++)
        {
            Viterbi.Position posData = positions[pos];
            for (int idx = 0; idx < posData.GetCount(); idx++)
            {
                sb.Append("  ");
                sb.Append(GetNodeID(pos, idx));
                sb.Append(" [label=\"");
                sb.Append(pos);
                sb.Append(": ");
                sb.Append(posData.GetLastRightID(idx));
                sb.Append("\"]\n");
            }
        }

        // Output arcs
        for (int pos = endPosData.GetPos(); pos > startPos; pos--)
        {
            Viterbi.Position posData = positions[pos];
            for (int idx = 0; idx < posData.GetCount(); idx++)
            {
                Viterbi.Position backPosData = positions[posData.GetBackPos(idx)];
                string toNodeID = GetNodeID(pos, idx);
                string fromNodeID = GetNodeID(posData.GetBackPos(idx), posData.GetBackIndex(idx));
                sb.Append("  ");
                sb.Append(fromNodeID);
                sb.Append(" -> ");
                sb.Append(toNodeID);
                string attrs;
                if (toNodeID.Equals(bestPathMap[fromNodeID]))
                {
                    // This arc is on best path
                    attrs = " color=\"#40e050\" fontcolor=\"#40a050\" penwidth=3 fontsize=20";
                }
                else
                {
                    attrs = "";
                }

                Dictionary<T> dict = dictProvider[posData.GetBackType(idx)];
                int wordCost = dict.GetWordCost(posData.GetBackID(idx));
                int bgCost = costs.Get(backPosData.GetLastRightID(posData.GetBackIndex(idx)), dict.GetLeftId(posData.GetBackID(idx)));
                string surfaceForm = new string (fragment, posData.GetBackPos(idx) - startPos, pos - posData.GetBackPos(idx));
                sb.Append(" [label=\"");
                sb.Append(surfaceForm);
                sb.Append(' ');
                sb.Append(wordCost);
                if (bgCost >= 0)
                {
                    sb.Append('+');
                }

                sb.Append(bgCost);
                sb.Append("\"");
                sb.Append(attrs);
                sb.Append("]\n");
            }
        }

        return sb.ToString();
    }

    private string FormatHeader()
    {
        return "digraph viterbi {\n" + "  graph [ fontsize=30 labelloc=\"t\" label=\"\" splines=true overlap=false rankdir = \"LR\"];\n" + "  edge [ fontname=\"" + FONT_NAME + "\" fontcolor=\"red\" color=\"#606060\" ]\n" + "  node [ style=\"filled\" fillcolor=\"#e8e8f0\" shape=\"Mrecord\" fontname=\"" + FONT_NAME + "\" ]\n";
    }

    private string FormatTrailer()
    {
        return "}";
    }

    private string GetNodeID(int pos, int idx)
    {
        return pos + "." + idx;
    }

    /// <summary>
    /// {@link Dictionary} provider
    /// </summary>
    public interface DictionaryProvider<T>
        where T : MorphData
    {
        Dictionary<T> Get(TokenType type);
        Dictionary<T> this[TokenType type] { get;}
    }
}