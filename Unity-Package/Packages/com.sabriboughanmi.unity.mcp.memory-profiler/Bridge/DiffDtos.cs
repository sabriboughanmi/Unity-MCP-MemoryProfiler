using System;
using System.Collections.Generic;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Bridge
{
    [Serializable]
    public struct DiffParams
    {
        public string Search;
        public string ExactKey;
        public int Offset;
        public int Limit;
        /// <summary>Sort field: name, countDelta, sizeDelta. Defaults to sizeDelta.</summary>
        public string SortField;
        /// <summary>asc or desc. Defaults to desc.</summary>
        public string SortDirection;
        public long MinAbsoluteCountDelta;
        public ulong MinAbsoluteSizeDelta;
        /// <summary>Filter to rows where CountDelta &gt; 0 or SizeDelta &gt; 0.</summary>
        public bool PositiveOnly;
        /// <summary>Filter to rows where CountDelta &lt; 0 or SizeDelta &lt; 0.</summary>
        public bool NegativeOnly;
        /// <summary>Optional native memory label name to filter/group by (generic query).</summary>
        public string LabelName;
        /// <summary>Optional native memory label index to filter/group by (generic query).</summary>
        public int LabelIndex;
    }

    [Serializable]
    public struct DiffResultDto
    {
        public int TotalCount;
        public int ReturnedCount;
        public int Offset;
        public List<DiffRowDto> Rows;
    }

    [Serializable]
    public struct DiffRowDto
    {
        public string Key;
        public long BeforeCount;
        public long AfterCount;
        public long CountDelta;
        public ulong BeforeBytes;
        public ulong AfterBytes;
        public long ByteDelta;
        public ulong BeforeCommittedBytes;
        public ulong AfterCommittedBytes;
        public long CommittedDelta;
        public ulong BeforeResidentBytes;
        public ulong AfterResidentBytes;
        public long ResidentDelta;

        // Asset matching fields (Stage 12)
        public string MatchMethod;
        public string MatchConfidence;
        public bool PathChanged;
        public string BeforePath;
        public string AfterPath;
    }
}
