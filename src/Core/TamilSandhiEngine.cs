using System;
using System.Collections.Generic;

namespace TamilDivineName.Paratext95
{
    /// <summary>
    /// Deterministic QA/suggestion engine.
    /// It does not publish suggestions. Human approval remains mandatory.
    /// </summary>
    public static class TamilSandhiEngine
    {
        public static string SuggestLeftJoin(
            string previousGrammarTag,
            string selectedNameSurface,
            bool punctuationBoundary,
            bool projectAllowsAccusativeBeforeProperName)
        {
            if (punctuationBoundary) return "";

            if (string.Equals(previousGrammarTag, "ACC", StringComparison.OrdinalIgnoreCase))
            {
                string join = TextUtil.JoinForInitial(selectedNameSurface);
                if (!string.IsNullOrEmpty(join) && projectAllowsAccusativeBeforeProperName)
                    return join;
            }

            return "";
        }

        public static string SuggestRightJoin(
            string divineNameGrammarTag,
            string nextWord,
            bool punctuationBoundary)
        {
            if (punctuationBoundary) return "";

            if (string.Equals(divineNameGrammarTag, "ACC", StringComparison.OrdinalIgnoreCase))
                return TextUtil.JoinForInitial(nextWord);

            // Other rules (e.g. project-approved DAT behavior) intentionally
            // remain manual in this version.
            return "";
        }

        public static List<QaFinding> Check(OccurrenceRecord o, string profileName)
        {
            List<QaFinding> findings = new List<QaFinding>();

            if (o.Orphan)
            {
                findings.Add(Finding(o, "INFO", "No longer present in Scripture; not exported. Use Remove Orphans to delete it."));
                return findings;
            }

            if (o.Skip)
                return findings;

            ProfileRendering p = o.GetProfile(profileName);

            if (o.Stale)
                findings.Add(Finding(o, "ERROR", "Scripture context changed; review and approve this occurrence again."));

            if (string.IsNullOrWhiteSpace(p.Surface))
            {
                findings.Add(Finding(o, "ERROR", profileName + ": name form is missing."));
                return findings;
            }

            if (p.Surface.IndexOf('\\') >= 0)
                findings.Add(Finding(o, "ERROR", profileName + ": name form must not contain USFM markers."));

            if (!p.Approved)
                findings.Add(Finding(o, "ERROR", profileName + ": rendering is not editor-approved."));

            if (!string.IsNullOrEmpty(p.LeftJoin) && (o.LeftBlocked || string.IsNullOrEmpty(o.PreviousWord)))
                findings.Add(Finding(o, "ERROR", profileName + ": left join '" + p.LeftJoin +
                    "' cannot be applied; no previous word directly precedes the name."));

            string suggestedRight = SuggestRightJoin(o.GrammarTag, o.NextWord, o.RightBlocked);
            if (!string.IsNullOrEmpty(suggestedRight) &&
                !string.Equals(suggestedRight, p.RightJoin ?? "", StringComparison.Ordinal))
            {
                findings.Add(Finding(o, "WARN", profileName + ": right-boundary suggestion is '" +
                    suggestedRight + "', current value is '" + (p.RightJoin ?? "") + "'."));
            }

            return findings;
        }

        /// <summary>
        /// Checks every occurrence in the registry for one profile, in
        /// canonical book order.
        /// </summary>
        public static QaReport CheckAll(DivineNameRegistry registry, string profileName)
        {
            List<OccurrenceRecord> sorted = new List<OccurrenceRecord>(registry.Occurrences);
            sorted.Sort(BookOrder.Compare);

            QaReport report = new QaReport(profileName);
            foreach (OccurrenceRecord o in sorted)
                report.Findings.AddRange(Check(o, profileName));
            return report;
        }

        /// <summary>True when a finding must stop publication.</summary>
        public static bool IsBlocking(QaFinding finding)
        {
            return string.Equals(finding.Severity, "ERROR", StringComparison.Ordinal);
        }

        private static QaFinding Finding(OccurrenceRecord o, string severity, string message)
        {
            QaFinding f = new QaFinding();
            f.Key = o.Key;
            f.Severity = severity;
            f.Message = message;
            return f;
        }
    }

    /// <summary>The QA findings of a whole registry for one profile.</summary>
    public sealed class QaReport
    {
        public string Profile { get; private set; }
        public List<QaFinding> Findings { get; private set; }

        /// <summary>How many of the findings stop publication.</summary>
        public int BlockingCount
        {
            get
            {
                int count = 0;
                foreach (QaFinding f in Findings)
                {
                    if (TamilSandhiEngine.IsBlocking(f)) count++;
                }
                return count;
            }
        }

        public int OtherCount { get { return Findings.Count - BlockingCount; } }

        public QaReport(string profile)
        {
            Profile = profile;
            Findings = new List<QaFinding>();
        }

        /// <summary>A summary line followed by one line per finding.</summary>
        public List<string> ToLines()
        {
            List<string> lines = new List<string>(Findings.Count + 1);
            if (Findings.Count == 0)
            {
                lines.Add("PASS: no QA findings for " + Profile + ".");
                return lines;
            }

            lines.Add(BlockingCount + " blocking finding(s), " + OtherCount + " other, for " + Profile + ".");
            foreach (QaFinding f in Findings)
                lines.Add(f.ToString());
            return lines;
        }
    }
}
