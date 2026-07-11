using System;
using System.Collections.Generic;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Bridge
{
    [Serializable]
    public struct QueryParams
    {
        /// <summary>Case-insensitive substring filter.</summary>
        public string Search;
        /// <summary>Case-insensitive exact name match filter (overrides Search when set).</summary>
        public string ExactName;
        public int Offset;
        public int Limit;
        /// <summary>Sort field name: name, size, count, address. Defaults to name.</summary>
        public string SortField;
        /// <summary>asc or desc. Defaults to asc.</summary>
        public string SortDirection;
        public ulong MinBytes;
        public ulong MaxBytes;
        /// <summary>When true, only return rows with Size &gt; 0.</summary>
        public bool PositiveOnly;
        /// <summary>Optional native memory label name to filter/group by (generic query).</summary>
        public string LabelName;
        /// <summary>Optional native memory label index to filter/group by (generic query).</summary>
        public int LabelIndex;
    }

    [Serializable]
    public struct QueryResultDto
    {
        public int TotalCount;
        public int ReturnedCount;
        public int Offset;
        public List<QueryRowDto> Rows;
    }

    [Serializable]
    public struct QueryRowDto
    {
        /// <summary>
        /// Session-scoped memory node identity ("Kind:Index").
        /// Populated only for unityObjects and managedObjects domains.
        /// Null for aggregated/structural domains.
        /// </summary>
        public string NodeId;
        public string Name;
        public ulong Size;
        public long Count;
        public string Address;
        public string Assembly;
        public string Extra;
    }
}
