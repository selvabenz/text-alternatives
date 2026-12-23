using System;
using System.Collections.Generic;

namespace TamilDivineName.Paratext95
{
    public sealed class ScanSummary
    {
        public int Occurrences;
        public int Added;
        public int Changed;
        public int Orphaned;

        public void Add(ScanSummary other)
        {
            Occurrences += other.Occurrences;
            Added += other.Added;
            Changed += other.Changed;
            Orphaned += other.Orphaned;
        }

        public override string ToString()
        {
            return Occurrences + " occurrence(s): " + Added + " new, " + Changed +
                   " changed (re-review needed), " + Orphaned + " no longer in Scripture.";
        }
    }

    /// <summary>The editable values of one grid row.</summary>
    public sealed class RecordEdit
    {
        public string GrammarTag;
        public bool Skip;
        public ProfileRendering Karthar = new ProfileRendering();
        public ProfileRendering Yahweh = new ProfileRendering();
        public ProfileRendering Jehovah = new ProfileRendering();
    }

    /// <summary>All changes to registry content: merging scans, applying edits, pruning.</summary>
    public static class RegistryUpdater
    {
        /// <summary>
        /// Merge a fresh scan of one book into the registry.
        /// <paramref name="chapter"/> limits the merge to one chapter; pass a
        /// negative number when the whole book was scanned.
        /// Records in scope that the scan did not find are flagged as orphans,
        /// never deleted: they may hold approved editorial work.
        /// </summary>
        public static ScanSummary MergeBookScan(
            DivineNameRegistry registry,
            string bookCode,
            int chapter,
            IEnumerable<OccurrenceRecord> scanned)
        {
            ScanSummary summary = new ScanSummary();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            List<OccurrenceRecord> inScope = new List<OccurrenceRecord>();

            foreach (OccurrenceRecord incoming in scanned)
            {
                if (chapter >= 0 && incoming.Chapter != chapter) continue;
                inScope.Add(incoming);
                seen.Add(incoming.Key);
            }

            foreach (OccurrenceRecord incoming in inScope)
            {
                summary.Occurrences++;

                OccurrenceRecord existing = registry.Find(incoming.Key);
                if (existing == null)
                    existing = AdoptLegacyLexicalRecord(registry, incoming, seen);

                if (existing == null)
                {
                    registry.Add(incoming);
                    summary.Added++;
                    continue;
                }

                // Derived from the text on every scan; never part of an approval.
                existing.Kind = incoming.Kind;
                existing.Orphan = false;
                existing.SourceLeftJoin = incoming.SourceLeftJoin;
                existing.SourceRightJoin = incoming.SourceRightJoin;
                existing.LeftBlocked = incoming.LeftBlocked;
                existing.RightBlocked = incoming.RightBlocked;

                if (!string.Equals(existing.ContextHash, incoming.ContextHash, StringComparison.Ordinal))
                {
                    existing.PreviousWord = incoming.PreviousWord;
                    existing.SourceName = incoming.SourceName;
                    existing.NextWord = incoming.NextWord;
                    existing.ContextHash = incoming.ContextHash;
                    Invalidate(existing);
                    summary.Changed++;
                }
            }

            foreach (OccurrenceRecord record in registry.Occurrences)
            {
                if (record.Orphan) continue;
                if (!string.Equals(record.BookCode, bookCode, StringComparison.Ordinal)) continue;
                if (chapter >= 0 && record.Chapter != chapter) continue;
                if (seen.Contains(record.Key)) continue;

                record.Orphan = true;
                summary.Orphaned++;
            }

            return summary;
        }

        /// <summary>
        /// Schema 0.1.0 stored lexical-fallback matches under the same "YHWH" keys
        /// as marked names. When such a record still describes the same text, move
        /// it to its new key so the editor's work on it is kept.
        /// </summary>
        private static OccurrenceRecord AdoptLegacyLexicalRecord(
            DivineNameRegistry registry, OccurrenceRecord incoming, HashSet<string> seen)
        {
            if (incoming.Kind != OccurrenceKind.Lexical) return null;

            string legacyKey = incoming.Key.Replace(".LEX.", ".YHWH.");
            if (seen.Contains(legacyKey)) return null;

            OccurrenceRecord legacy = registry.Find(legacyKey);
            if (legacy == null || legacy.Kind != OccurrenceKind.Marked) return null;
            if (!string.Equals(legacy.ContextHash, incoming.ContextHash, StringComparison.Ordinal)) return null;

            registry.Rekey(legacy, incoming.Key);
            return legacy;
        }

        /// <summary>Flag every record of a book that the project no longer contains.</summary>
        public static int OrphanBooksNotIn(DivineNameRegistry registry, ICollection<string> availableBookCodes)
        {
            int count = 0;
            foreach (OccurrenceRecord record in registry.Occurrences)
            {
                if (record.Orphan || availableBookCodes.Contains(record.BookCode)) continue;
                record.Orphan = true;
                count++;
            }
            return count;
        }

        public static int RemoveOrphans(DivineNameRegistry registry)
        {
            return registry.RemoveWhere(delegate(OccurrenceRecord o) { return o.Orphan; });
        }

        public static int CountOrphans(DivineNameRegistry registry)
        {
            int count = 0;
            foreach (OccurrenceRecord o in registry.Occurrences)
                if (o.Orphan) count++;
            return count;
        }

        /// <summary>
        /// Apply an editor's changes. Approving a profile on a record whose
        /// context had changed is the re-review, so it clears the stale flag.
        /// </summary>
        public static void ApplyEdit(OccurrenceRecord record, RecordEdit edit)
        {
            string grammar = (edit.GrammarTag ?? "").Trim().ToUpperInvariant();
            record.GrammarTag = grammar.Length == 0 ? "OTHER" : grammar;
            record.Skip = edit.Skip;

            Copy(edit.Karthar, record.Karthar);
            Copy(edit.Yahweh, record.Yahweh);
            Copy(edit.Jehovah, record.Jehovah);

            if (record.Stale && (record.AnyApproved || record.Skip))
                record.Stale = false;
        }

        /// <summary>Bring a registry loaded from disk up to the current schema.</summary>
        public static void Upgrade(DivineNameRegistry registry)
        {
            if (registry.Occurrences == null)
                registry.Occurrences = new List<OccurrenceRecord>();

            registry.Occurrences.RemoveAll(delegate(OccurrenceRecord o) { return o == null || string.IsNullOrEmpty(o.Key); });

            foreach (OccurrenceRecord o in registry.Occurrences)
            {
                if (string.IsNullOrEmpty(o.Kind)) o.Kind = OccurrenceKind.Marked;
                if (string.IsNullOrEmpty(o.GrammarTag)) o.GrammarTag = "OTHER";
                if (o.Karthar == null) o.Karthar = new ProfileRendering();
                if (o.Yahweh == null) o.Yahweh = new ProfileRendering();
                if (o.Jehovah == null) o.Jehovah = new ProfileRendering();

                // Schema 0.1.0 never cleared the stale flag. Approvals were always
                // reset when it was set, so an approved stale record was re-reviewed.
                if (o.Stale && o.AnyApproved) o.Stale = false;
            }

            registry.SchemaVersion = DivineNameRegistry.CurrentSchemaVersion;
        }

        private static void Invalidate(OccurrenceRecord record)
        {
            record.Stale = true;
            record.Skip = false;
            record.Karthar.Approved = false;
            record.Yahweh.Approved = false;
            record.Jehovah.Approved = false;
        }

        private static void Copy(ProfileRendering from, ProfileRendering to)
        {
            to.Surface = (from.Surface ?? "").Trim();
            to.LeftJoin = (from.LeftJoin ?? "").Trim();
            to.RightJoin = (from.RightJoin ?? "").Trim();
            to.Approved = from.Approved;
        }
    }
}
