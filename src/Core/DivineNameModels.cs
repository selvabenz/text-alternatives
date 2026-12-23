using System;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace TamilDivineName.Paratext95
{
    public static class OccurrenceKind
    {
        /// <summary>A \nd ...\nd* (or nested \+nd ...\+nd*) span.</summary>
        public const string Marked = "ND";

        /// <summary>An unmarked divine-name form found by the lexical fallback.</summary>
        public const string Lexical = "LEX";
    }

    public sealed class DivineNameRegistry
    {
        public const string CurrentSchemaVersion = "0.2.0";

        private Dictionary<string, OccurrenceRecord> _index;
        private int _indexedCount = -1;

        public string SchemaVersion { get; set; }
        public string ProjectShortName { get; set; }
        public DateTime UpdatedUtc { get; set; }

        /// <summary>
        /// Whether unmarked divine-name forms are detected. Stored with the
        /// registry so that scan and export always use the same setting.
        /// </summary>
        public bool LexicalFallback { get; set; }

        public List<OccurrenceRecord> Occurrences { get; set; }

        public DivineNameRegistry()
        {
            SchemaVersion = CurrentSchemaVersion;
            Occurrences = new List<OccurrenceRecord>();
        }

        public OccurrenceRecord Find(string key)
        {
            if (key == null) return null;
            EnsureIndex();
            OccurrenceRecord found;
            return _index.TryGetValue(key, out found) ? found : null;
        }

        public void Add(OccurrenceRecord record)
        {
            EnsureIndex();
            Occurrences.Add(record);
            if (record.Key != null && !_index.ContainsKey(record.Key))
                _index.Add(record.Key, record);
            _indexedCount = Occurrences.Count;
        }

        /// <summary>Give a record a new key, keeping everything else.</summary>
        public void Rekey(OccurrenceRecord record, string newKey)
        {
            record.Key = newKey;
            _index = null;
        }

        public int RemoveWhere(Predicate<OccurrenceRecord> match)
        {
            int removed = Occurrences.RemoveAll(match);
            _index = null;
            return removed;
        }

        private void EnsureIndex()
        {
            // Occurrences is a public list (the serializer needs it), so the
            // index is rebuilt whenever the list was changed behind our back.
            if (_index != null && _indexedCount == Occurrences.Count) return;

            _index = new Dictionary<string, OccurrenceRecord>(StringComparer.Ordinal);
            foreach (OccurrenceRecord o in Occurrences)
            {
                if (o != null && o.Key != null && !_index.ContainsKey(o.Key))
                    _index.Add(o.Key, o);
            }
            _indexedCount = Occurrences.Count;
        }
    }

    public sealed class OccurrenceRecord
    {
        public string Key { get; set; }
        public string Kind { get; set; }
        public string BookCode { get; set; }
        public int Chapter { get; set; }
        public string Verse { get; set; }
        public int Ordinal { get; set; }

        public string PreviousWord { get; set; }
        public string SourceName { get; set; }
        public string NextWord { get; set; }

        public string GrammarTag { get; set; }
        public string SourceLeftJoin { get; set; }
        public string SourceRightJoin { get; set; }

        /// <summary>True when punctuation or a non-flow marker separates the previous word from the name.</summary>
        public bool LeftBlocked { get; set; }

        /// <summary>True when punctuation or a non-flow marker separates the name from the next word.</summary>
        public bool RightBlocked { get; set; }

        public string ContextHash { get; set; }

        /// <summary>The Scripture context changed after review; cleared when a profile is approved again.</summary>
        public bool Stale { get; set; }

        /// <summary>The occurrence is no longer present in Scripture.</summary>
        public bool Orphan { get; set; }

        /// <summary>The editor decided this occurrence must be published unchanged.</summary>
        public bool Skip { get; set; }

        public string Notes { get; set; }

        public ProfileRendering Karthar { get; set; }
        public ProfileRendering Yahweh { get; set; }
        public ProfileRendering Jehovah { get; set; }

        public OccurrenceRecord()
        {
            Kind = OccurrenceKind.Marked;
            GrammarTag = "OTHER";
            Karthar = new ProfileRendering();
            Yahweh = new ProfileRendering();
            Jehovah = new ProfileRendering();
        }

        public ProfileRendering GetProfile(string profile)
        {
            if (string.Equals(profile, Profiles.Karthar, StringComparison.OrdinalIgnoreCase)) return Karthar;
            if (string.Equals(profile, Profiles.Yahweh, StringComparison.OrdinalIgnoreCase)) return Yahweh;
            if (string.Equals(profile, Profiles.Jehovah, StringComparison.OrdinalIgnoreCase)) return Jehovah;
            throw new ArgumentException("Unknown profile: " + profile);
        }

        [ScriptIgnore]
        public bool AnyApproved
        {
            get { return Karthar.Approved || Yahweh.Approved || Jehovah.Approved; }
        }
    }

    public static class Profiles
    {
        public const string Karthar = "karthar";
        public const string Yahweh = "yahweh";
        public const string Jehovah = "jehovah";

        public static readonly string[] All = { Karthar, Yahweh, Jehovah };
    }

    public sealed class ProfileRendering
    {
        public string Surface { get; set; }
        public string LeftJoin { get; set; }
        public string RightJoin { get; set; }
        public bool Approved { get; set; }

        public ProfileRendering()
        {
            Surface = "";
            LeftJoin = "";
            RightJoin = "";
            Approved = false;
        }
    }

    public sealed class QaFinding
    {
        public string Key { get; set; }
        public string Severity { get; set; }
        public string Message { get; set; }

        public override string ToString()
        {
            return Severity + " | " + Key + " | " + Message;
        }
    }
}
