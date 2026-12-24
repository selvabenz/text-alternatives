using System;
using System.Collections.Generic;
using System.IO;
using TamilDivineName.Paratext95;

/// <summary>
/// Self-test for everything that does not need Paratext: locating divine
/// names, the registry, QA, rendering and the whole-project export.
/// Compiled together with src/Core by tests/run-tests.ps1.
/// </summary>
public static class SelfTest
{
    private static int _passes;
    private static int _fails;

    // ------------------------------------------------------------------
    // Tiny assertion helpers
    // ------------------------------------------------------------------

    private static void Equal(string name, string expected, string actual)
    {
        if (expected == actual)
        {
            _passes++;
            return;
        }
        Console.WriteLine("FAIL " + name + "\r\n     expected=[" + Show(expected) + "]\r\n     actual  =[" + Show(actual) + "]");
        _fails++;
    }

    private static void Equal(string name, int expected, int actual)
    {
        Equal(name, expected.ToString(), actual.ToString());
    }

    private static void True(string name, bool condition)
    {
        Equal(name, "True", condition.ToString());
    }

    private static void False(string name, bool condition)
    {
        Equal(name, "False", condition.ToString());
    }

    private static string Show(string s)
    {
        return s == null ? "<null>" : s.Replace("\r", "\\r").Replace("\n", "\\n");
    }

    // ------------------------------------------------------------------
    // Fixtures
    // ------------------------------------------------------------------

    private sealed class MemorySource : IScriptureSource
    {
        private readonly List<BookRef> _books = new List<BookRef>();
        private readonly Dictionary<int, string> _text = new Dictionary<int, string>();

        public string ProjectName { get { return "T"; } }
        public IList<BookRef> Books { get { return _books; } }

        public MemorySource Add(int number, string code, string usfm)
        {
            if (!_text.ContainsKey(number)) _books.Add(new BookRef(number, code));
            _text[number] = usfm;
            return this;
        }

        public void Remove(int number)
        {
            _text.Remove(number);
            _books.RemoveAll(delegate(BookRef b) { return b.Number == number; });
        }

        public string GetBookUsfm(int bookNumber)
        {
            string usfm;
            return _text.TryGetValue(bookNumber, out usfm) ? usfm : "";
        }
    }

    private const string Gen =
        "\\id GEN Test\n\\h ஆதியாகமம்\n\\c 1\n\\p\n\\v 1 நம்மைக் \\nd கர்த்தர்\\nd* காப்பார்.\n" +
        "\\v 2 அவர் நல்லவர்.\n\\c 2\n\\p\n\\v 1 \\nd கர்த்தர்\\nd* பெரியவர்.\n";

    private static DivineNameRegistry NewRegistry()
    {
        DivineNameRegistry registry = new DivineNameRegistry();
        registry.ProjectShortName = "T";
        return registry;
    }

    private static List<LocatedOccurrence> Locate(string usfm, bool lexical)
    {
        return UsfmOccurrenceLocator.LocateBook("GEN", usfm, lexical);
    }

    private static void Scan(DivineNameRegistry registry, string bookCode, string usfm)
    {
        RegistryUpdater.MergeBookScan(
            registry, bookCode, -1,
            UsfmOccurrenceScanner.ScanBook("T", bookCode, usfm, registry.LexicalFallback));
    }

    /// <summary>Approve one profile for every record, the way an editor would in the grid.</summary>
    private static void ApproveAll(DivineNameRegistry registry, string profile, string surface)
    {
        foreach (OccurrenceRecord o in registry.Occurrences)
            Approve(o, profile, surface, "", "");
    }

    private static void Approve(OccurrenceRecord o, string profile, string surface, string leftJoin, string rightJoin)
    {
        RecordEdit edit = EditOf(o);
        ProfileRendering p =
            profile == Profiles.Karthar ? edit.Karthar :
            profile == Profiles.Yahweh ? edit.Yahweh : edit.Jehovah;
        p.Surface = surface;
        p.LeftJoin = leftJoin;
        p.RightJoin = rightJoin;
        p.Approved = true;
        RegistryUpdater.ApplyEdit(o, edit);
    }

    private static RecordEdit EditOf(OccurrenceRecord o)
    {
        RecordEdit edit = new RecordEdit();
        edit.GrammarTag = o.GrammarTag;
        edit.Skip = o.Skip;
        CopyProfile(o.Karthar, edit.Karthar);
        CopyProfile(o.Yahweh, edit.Yahweh);
        CopyProfile(o.Jehovah, edit.Jehovah);
        return edit;
    }

    private static void CopyProfile(ProfileRendering from, ProfileRendering to)
    {
        to.Surface = from.Surface;
        to.LeftJoin = from.LeftJoin;
        to.RightJoin = from.RightJoin;
        to.Approved = from.Approved;
    }

    private static string TempDir()
    {
        string dir = Path.Combine(Path.GetTempPath(), "TamilDivineNameSelfTest-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    // ------------------------------------------------------------------
    // Tests
    // ------------------------------------------------------------------

    private static void SandhiSuggestions()
    {
        Equal("ACC + ப => ப்", "ப்", TamilSandhiEngine.SuggestRightJoin("ACC", "புகழுங்கள்", false));
        Equal("ACC + த => த்", "த்", TamilSandhiEngine.SuggestRightJoin("ACC", "துதியுங்கள்", false));
        Equal("ACC left before கர்த்தர் => க்", "க்", TamilSandhiEngine.SuggestLeftJoin("ACC", "கர்த்தர்", false, true));
        Equal("ACC left before யெகோவா => none", "", TamilSandhiEngine.SuggestLeftJoin("ACC", "யெகோவா", false, true));
        Equal("punctuation blocks right join", "", TamilSandhiEngine.SuggestRightJoin("ACC", "புகழுங்கள்", true));
        Equal("NOM has no right join", "", TamilSandhiEngine.SuggestRightJoin("NOM", "புகழுங்கள்", false));
    }

    private static void LocatorBasics()
    {
        List<LocatedOccurrence> found = Locate(Gen, false);
        Equal("two marked names", 2, found.Count);
        Equal("key 1", "GEN.1.1.YHWH.1", found[0].Key);
        Equal("key 2", "GEN.2.1.YHWH.1", found[1].Key);
        Equal("previous word without join", "நம்மை", found[0].PreviousWord);
        Equal("source left join", "க்", found[0].SourceLeftJoin);
        Equal("base name", "கர்த்தர்", found[0].BaseName);
        Equal("next word", "காப்பார்", found[0].NextWord);
        False("adjacent previous word is not blocked", found[0].LeftBlocked);
        Equal("verse start has no previous word", "", found[1].PreviousWord);

        // The key format and context hash of schema 0.1.0 are preserved.
        OccurrenceRecord record = UsfmOccurrenceScanner.ToRecord("T", found[0]);
        Equal("hash formula unchanged",
            TextUtil.Sha256("T|GEN|1|1|1|நம்மை|கர்த்தர்|காப்பார்"), record.ContextHash);
        Equal("source profile seeded", "கர்த்தர்", record.Karthar.Surface);
        Equal("seeded left join", "க்", record.Karthar.LeftJoin);
        False("seeding is not approval", record.Karthar.Approved);
    }

    private static void LocatorRightJoinAndTwoInVerse()
    {
        string usfm = "\\c 117\n\\v 1 எல்லா நாடுகளே, \\nd கர்த்தரைத்\\nd* துதியுங்கள்; \\nd கர்த்தர்\\nd* நல்லவர்.\n";
        List<LocatedOccurrence> found = UsfmOccurrenceLocator.LocateBook("PSA", usfm, false);
        Equal("two in one verse", 2, found.Count);
        Equal("ordinal 2 key", "PSA.117.1.YHWH.2", found[1].Key);
        Equal("right join split off", "கர்த்தரை", found[0].BaseName);
        Equal("right join", "த்", found[0].SourceRightJoin);
        True("comma blocks the left boundary", found[0].LeftBlocked);
        Equal("blocked previous word is still reported", "நாடுகளே", found[0].PreviousWord);
        False("no punctuation before next word", found[0].RightBlocked);
    }

    private static void LocatorPreVerseAndIntro()
    {
        string usfm =
            "\\id PSA\n\\ip \\nd கர்த்தர்\\nd* பற்றிய பாடல்கள்.\n" +
            "\\c 18\n\\d \\nd கர்த்தருடைய\\nd* தாசனாகிய தாவீது\n\\q1\n\\v 1 என் பெலனே.\n";
        List<LocatedOccurrence> found = UsfmOccurrenceLocator.LocateBook("PSA", usfm, false);
        Equal("intro and title are found", 2, found.Count);
        Equal("book introduction key", "PSA.0.0.YHWH.1", found[0].Key);
        Equal("psalm title key", "PSA.18.0.YHWH.1", found[1].Key);
        Equal("a name in a title has neighbours inside the title", "தாசனாகிய", found[1].NextWord);
        Equal("a name in a title has no previous word outside it", "", found[1].PreviousWord);
    }

    private static void LocatorPoetryAndFootnotes()
    {
        string poem = "\\c 1\n\\q1\n\\v 1 நம்மைக்\n\\q2 \\nd கர்த்தர்\\nd* காப்பார்.\n";
        LocatedOccurrence o = Locate(poem, false)[0];
        False("poetry line break is a soft boundary", o.LeftBlocked);
        Equal("join found across the line break", "க்", o.SourceLeftJoin);

        string note = "\\c 1\n\\p\n\\v 1 நம்மைக்\\f + \\fr 1:1 \\ft வேறு பிரதிகளில்\\f* \\nd கர்த்தர்\\nd*, துதி.\n";
        o = Locate(note, false)[0];
        Equal("footnote is skipped when finding the previous word", "நம்மை", o.PreviousWord);
        False("footnote does not block the boundary", o.LeftBlocked);
        True("comma blocks the right boundary", o.RightBlocked);

        string inNote = "\\c 1\n\\p\n\\v 1 அவர்\\f + \\fr 1:1 \\ft அல்லது \\+nd கர்த்தர்\\+nd* என்று\\f* வந்தார்.\n";
        o = Locate(inNote, false)[0];
        Equal("nested \\+nd inside a footnote is found", "கர்த்தர்", o.BaseName);
        Equal("previous word comes from inside the footnote", "அல்லது", o.PreviousWord);
        Equal("next word comes from inside the footnote", "என்று", o.NextWord);

        string heading = "\\c 1\n\\p\n\\v 1 அவர் சொன்னார்\n\\s தலைப்பு\n\\p \\nd கர்த்தர்\\nd* வந்தார்.\n";
        o = Locate(heading, false)[0];
        True("a section heading is a hard boundary", o.LeftBlocked);
    }

    private static void LocatorLexicalFallback()
    {
        string usfm = "\\c 1\n\\p\n\\v 1 கர்த்தர் பெரியவர்; \\nd கர்த்தர்\\nd* நல்லவர்.\n\\v 2 யெகோவாவை துதி.\n";

        Equal("fallback off finds only \\nd", 1, Locate(usfm, false).Count);

        List<LocatedOccurrence> found = Locate(usfm, true);
        Equal("fallback finds unmarked names too", 3, found.Count);
        Equal("lexical key", "GEN.1.1.LEX.1", found[0].Key);
        Equal("marked key is the same with fallback on", "GEN.1.1.YHWH.1", found[1].Key);
        Equal("second lexical key", "GEN.1.2.LEX.1", found[2].Key);
        Equal("lexical kind", OccurrenceKind.Lexical, found[0].Kind);
    }

    private static void LocatorDuplicateReferences()
    {
        string usfm = "\\c 1\n\\v 1 \\nd கர்த்தர்\\nd*\n\\c 1\n\\v 1 \\nd கர்த்தர்\\nd*\n";
        List<LocatedOccurrence> found = Locate(usfm, false);
        Equal("repeated reference still gets unique keys", "GEN.1.1.YHWH.2", found[1].Key);
    }

    private static void StaleIsClearedByReapproval()
    {
        DivineNameRegistry registry = NewRegistry();
        Scan(registry, "GEN", Gen);
        ApproveAll(registry, Profiles.Jehovah, "யெகோவா");

        string changed = Gen.Replace("காப்பார்", "இரட்சிப்பார்");
        Scan(registry, "GEN", changed);

        OccurrenceRecord o = registry.Find("GEN.1.1.YHWH.1");
        True("context change marks the record stale", o.Stale);
        False("context change withdraws approval", o.Jehovah.Approved);
        Equal("context is updated", "இரட்சிப்பார்", o.NextWord);
        False("unchanged record is not stale", registry.Find("GEN.2.1.YHWH.1").Stale);

        Approve(o, Profiles.Jehovah, "யெகோவா", "", "");
        False("approving again clears stale", o.Stale);

        Scan(registry, "GEN", changed);
        False("a clean rescan keeps it clear", o.Stale);
        True("a clean rescan keeps the approval", o.Jehovah.Approved);

        RenderResult r = PublicationRenderer.RenderBook("T", "GEN", changed, registry, Profiles.Jehovah);
        True("re-approved record renders", r.Success);
    }

    private static void OrphansAreFlaggedNotDeleted()
    {
        DivineNameRegistry registry = NewRegistry();
        Scan(registry, "GEN", Gen);
        ApproveAll(registry, Profiles.Jehovah, "யெகோவா");

        string removed = Gen.Replace("நம்மைக் \\nd கர்த்தர்\\nd* காப்பார்", "நம்மை அவர் காப்பார்");
        Scan(registry, "GEN", removed);

        OccurrenceRecord o = registry.Find("GEN.1.1.YHWH.1");
        True("removed name is kept as an orphan", o != null && o.Orphan);
        True("orphan keeps its approved work", o.Jehovah.Approved);

        RenderResult r = PublicationRenderer.RenderBook("T", "GEN", removed, registry, Profiles.Jehovah);
        True("an orphan does not block rendering", r.Success);

        Scan(registry, "GEN", Gen);
        False("name restored: no longer an orphan", o.Orphan);

        Scan(registry, "GEN", removed);
        Equal("one orphan counted", 1, RegistryUpdater.CountOrphans(registry));
        Equal("orphans removed", 1, RegistryUpdater.RemoveOrphans(registry));
        True("orphan is gone", registry.Find("GEN.1.1.YHWH.1") == null);
        Equal("other records stay", 1, registry.Occurrences.Count);
    }

    private static void ChapterScanOnlyTouchesItsChapter()
    {
        DivineNameRegistry registry = NewRegistry();
        MemorySource source = new MemorySource().Add(1, "GEN", Gen);

        ScanSummary first = ProjectScanner.ScanChapter(source, registry, source.Books[0], 1);
        Equal("chapter scan adds only that chapter", 1, registry.Occurrences.Count);
        Equal("summary counts", 1, first.Added);

        ProjectScanner.ScanChapter(source, registry, source.Books[0], 2);
        Equal("second chapter added", 2, registry.Occurrences.Count);

        source.Add(1, "GEN", Gen.Replace("\\nd கர்த்தர்\\nd* பெரியவர்", "அவர் பெரியவர்"));
        ScanSummary again = ProjectScanner.ScanChapter(source, registry, source.Books[0], 1);
        Equal("chapter 1 scan does not orphan chapter 2", 0, again.Orphaned);
        False("chapter 2 record untouched", registry.Find("GEN.2.1.YHWH.1").Orphan);
    }

    private static void RenderChangesNameAndLeftJoin()
    {
        DivineNameRegistry registry = NewRegistry();
        Scan(registry, "GEN", Gen);
        ApproveAll(registry, Profiles.Jehovah, "யெகோவா");

        RenderResult r = PublicationRenderer.RenderBook("T", "GEN", Gen, registry, Profiles.Jehovah);
        True("renders", r.Success);
        Equal("jehovah rendering",
            Gen.Replace("நம்மைக் \\nd கர்த்தர்\\nd*", "நம்மை \\nd யெகோவா\\nd*")
               .Replace("\\v 1 \\nd கர்த்தர்\\nd* பெரியவர்", "\\v 1 \\nd யெகோவா\\nd* பெரியவர்"),
            r.Text);

        // Rendering the source profile with its own forms must reproduce the source.
        foreach (OccurrenceRecord o in registry.Occurrences)
            Approve(o, Profiles.Karthar, o.Karthar.Surface, o.Karthar.LeftJoin, o.Karthar.RightJoin);
        r = PublicationRenderer.RenderBook("T", "GEN", Gen, registry, Profiles.Karthar);
        Equal("karthar rendering is the source text", Gen, r.Text);
        Equal("no edits needed", 0, r.Edits.Count);
    }

    private static void RenderAcrossPoetryLineBreak()
    {
        string poem = "\\c 1\n\\q1\n\\v 1 நம்மைக்\n\\q2 \\nd கர்த்தர்\\nd* காப்பார்.\n";
        DivineNameRegistry registry = NewRegistry();
        Scan(registry, "PSA", poem);
        ApproveAll(registry, Profiles.Jehovah, "யெகோவா");

        RenderResult r = PublicationRenderer.RenderBook("T", "PSA", poem, registry, Profiles.Jehovah);
        Equal("left join removed across the line break",
            "\\c 1\n\\q1\n\\v 1 நம்மை\n\\q2 \\nd யெகோவா\\nd* காப்பார்.\n", r.Text);
    }

    private static void RenderAddsLeftJoinAndKeepsMarkup()
    {
        string usfm = "\\c 1\n\\p\n\\v 1 நம்மை \\nd யெகோவா\\nd* காப்பார்; \\f + \\ft அல்லது \\+nd யெகோவா\\+nd*\\f* முடிவு.\n";
        DivineNameRegistry registry = NewRegistry();
        Scan(registry, "GEN", usfm);
        Equal("two names", 2, registry.Occurrences.Count);

        Approve(registry.Find("GEN.1.1.YHWH.1"), Profiles.Karthar, "கர்த்தர்", "க்", "");
        Approve(registry.Find("GEN.1.1.YHWH.2"), Profiles.Karthar, "கர்த்தர்", "", "");

        RenderResult r = PublicationRenderer.RenderBook("T", "GEN", usfm, registry, Profiles.Karthar);
        Equal("join added, nested marker kept",
            "\\c 1\n\\p\n\\v 1 நம்மைக் \\nd கர்த்தர்\\nd* காப்பார்; \\f + \\ft அல்லது \\+nd கர்த்தர்\\+nd*\\f* முடிவு.\n",
            r.Text);
    }

    private static void RenderRefusesMixedNames()
    {
        DivineNameRegistry registry = NewRegistry();
        Scan(registry, "GEN", Gen);
        ApproveAll(registry, Profiles.Jehovah, "யெகோவா");

        // A divine name added after the scan must stop the rendering.
        string added = Gen.Replace("அவர் நல்லவர்", "\\nd கர்த்தர்\\nd* நல்லவர்");
        RenderResult r = PublicationRenderer.RenderBook("T", "GEN", added, registry, Profiles.Jehovah);
        False("unregistered name blocks", r.Success);
        True("no text is produced", r.Text == null);
        True("issue names the occurrence", r.Issues[0].StartsWith("GEN.1.2.YHWH.1"));

        // Context changed without a rescan.
        string changed = Gen.Replace("காப்பார்", "இரட்சிப்பார்");
        r = PublicationRenderer.RenderBook("T", "GEN", changed, registry, Profiles.Jehovah);
        False("changed context blocks", r.Success);

        // Unapproved profile.
        r = PublicationRenderer.RenderBook("T", "GEN", Gen, registry, Profiles.Yahweh);
        False("unapproved profile blocks", r.Success);
        Equal("every unapproved name is reported", 2, r.Issues.Count);
    }

    private static void RenderRefusesImpossibleLeftJoin()
    {
        string usfm = "\\c 1\n\\p\n\\v 1 நாடுகளே, \\nd யெகோவா\\nd* பெரியவர்.\n";
        DivineNameRegistry registry = NewRegistry();
        Scan(registry, "GEN", usfm);
        Approve(registry.Occurrences[0], Profiles.Karthar, "கர்த்தர்", "க்", "");

        RenderResult r = PublicationRenderer.RenderBook("T", "GEN", usfm, registry, Profiles.Karthar);
        False("a left join across punctuation is refused", r.Success);
    }

    private static void SkipLeavesNameUnchanged()
    {
        DivineNameRegistry registry = NewRegistry();
        Scan(registry, "GEN", Gen);
        ApproveAll(registry, Profiles.Jehovah, "யெகோவா");

        OccurrenceRecord second = registry.Find("GEN.2.1.YHWH.1");
        RecordEdit edit = EditOf(second);
        edit.Skip = true;
        edit.Jehovah.Approved = false;
        RegistryUpdater.ApplyEdit(second, edit);

        RenderResult r = PublicationRenderer.RenderBook("T", "GEN", Gen, registry, Profiles.Jehovah);
        True("skip does not block", r.Success);
        Equal("one skipped", 1, r.Skipped);
        True("skipped name is unchanged", r.Text.Contains("\\v 1 \\nd கர்த்தர்\\nd* பெரியவர்"));
        Equal("no QA findings for a skipped record", 0, TamilSandhiEngine.Check(second, Profiles.Jehovah).Count);

        // A skip decision does not survive a change of context.
        Scan(registry, "GEN", Gen.Replace("பெரியவர்", "வல்லவர்"));
        False("context change withdraws skip", second.Skip);
    }

    private static void LexicalNamesRender()
    {
        string usfm = "\\c 1\n\\p\n\\v 1 நம்மைக் கர்த்தர் காப்பார்.\n\\v 2 கர்த்தராகிய இயேசு.\n";
        DivineNameRegistry registry = NewRegistry();
        registry.LexicalFallback = true;
        Scan(registry, "GEN", usfm);
        Equal("two lexical records", 2, registry.Occurrences.Count);

        Approve(registry.Find("GEN.1.1.LEX.1"), Profiles.Jehovah, "யெகோவா", "", "");

        RenderResult r = PublicationRenderer.RenderBook("T", "GEN", usfm, registry, Profiles.Jehovah);
        False("unreviewed lexical match blocks", r.Success);

        OccurrenceRecord jesus = registry.Find("GEN.1.2.LEX.1");
        RecordEdit edit = EditOf(jesus);
        edit.Skip = true;
        RegistryUpdater.ApplyEdit(jesus, edit);

        r = PublicationRenderer.RenderBook("T", "GEN", usfm, registry, Profiles.Jehovah);
        Equal("lexical name rendered without adding markers",
            "\\c 1\n\\p\n\\v 1 நம்மை யெகோவா காப்பார்.\n\\v 2 கர்த்தராகிய இயேசு.\n", r.Text);

        // Turning the fallback off leaves the lexical records behind as orphans.
        registry.LexicalFallback = false;
        Scan(registry, "GEN", usfm);
        Equal("lexical records orphaned when fallback is off", 2, RegistryUpdater.CountOrphans(registry));
    }

    private static void QaRespectsPunctuationAndJoins()
    {
        string usfm = "\\c 1\n\\p\n\\v 1 \\nd கர்த்தரை\\nd*, துதியுங்கள்.\n\\v 2 \\nd கர்த்தரை\\nd* துதியுங்கள்.\n";
        DivineNameRegistry registry = NewRegistry();
        Scan(registry, "GEN", usfm);

        foreach (OccurrenceRecord o in registry.Occurrences)
        {
            RecordEdit edit = EditOf(o);
            edit.GrammarTag = "acc";
            edit.Karthar.Approved = true;
            RegistryUpdater.ApplyEdit(o, edit);
        }

        Equal("grammar tag normalised", "ACC", registry.Occurrences[0].GrammarTag);
        Equal("no suggestion across a comma", 0,
            TamilSandhiEngine.Check(registry.Find("GEN.1.1.YHWH.1"), Profiles.Karthar).Count);

        List<QaFinding> findings = TamilSandhiEngine.Check(registry.Find("GEN.1.2.YHWH.1"), Profiles.Karthar);
        Equal("suggestion without punctuation", 1, findings.Count);
        Equal("suggestion is a warning", "WARN", findings[0].Severity);
        False("a warning does not block", TamilSandhiEngine.IsBlocking(findings[0]));

        findings = TamilSandhiEngine.Check(registry.Find("GEN.1.2.YHWH.1"), Profiles.Yahweh);
        True("missing form is blocking", findings.Count == 1 && TamilSandhiEngine.IsBlocking(findings[0]));
    }

    private static void QaReportSummarisesRegistry()
    {
        List<string> lines = TamilSandhiEngine.CheckAll(NewRegistry(), Profiles.Karthar).ToLines();
        Equal("empty registry: one line", 1, lines.Count);
        Equal("empty registry passes", "PASS: no QA findings for karthar.", lines[0]);

        string usfm = "\\c 1\n\\p\n\\v 1 \\nd கர்த்தரை\\nd*, துதியுங்கள்.\n\\v 2 \\nd கர்த்தரை\\nd* துதியுங்கள்.\n";
        DivineNameRegistry registry = NewRegistry();
        Scan(registry, "GEN", usfm);

        foreach (OccurrenceRecord o in registry.Occurrences)
        {
            RecordEdit edit = EditOf(o);
            edit.GrammarTag = "ACC";
            edit.Karthar.Approved = true;
            RegistryUpdater.ApplyEdit(o, edit);
        }

        // The report must not depend on the order of the registry.
        registry.Occurrences.Reverse();

        QaReport report = TamilSandhiEngine.CheckAll(registry, Profiles.Karthar);
        Equal("warning only: nothing blocking", 0, report.BlockingCount);
        Equal("warning only: one other", 1, report.OtherCount);
        lines = report.ToLines();
        Equal("warning only: summary plus finding", 2, lines.Count);
        Equal("warning only: summary line", "0 blocking finding(s), 1 other, for karthar.", lines[0]);
        Equal("finding line follows the summary", report.Findings[0].ToString(), lines[1]);

        report = TamilSandhiEngine.CheckAll(registry, Profiles.Yahweh);
        Equal("missing forms: two blocking", 2, report.BlockingCount);
        Equal("missing forms: none other", 0, report.OtherCount);
        Equal("missing forms: summary line", "2 blocking finding(s), 0 other, for yahweh.", report.ToLines()[0]);
        Equal("findings in canonical order: first", "GEN.1.1.YHWH.1", report.Findings[0].Key);
        Equal("findings in canonical order: second", "GEN.1.2.YHWH.1", report.Findings[1].Key);
        Equal("registry order is left alone", "GEN.1.2.YHWH.1", registry.Occurrences[0].Key);
    }

    private static void ExportIsAllOrNothing()
    {
        string exo = "\\id EXO\n\\c 1\n\\p\n\\v 1 \\nd கர்த்தர்\\nd* சொன்னார்.\n";
        MemorySource source = new MemorySource().Add(1, "GEN", Gen).Add(2, "EXO", exo);
        DivineNameRegistry registry = NewRegistry();
        string root = TempDir();

        try
        {
            // Only Genesis is scanned and approved; Exodus has never been seen.
            ProjectScanner.ScanChapter(source, registry, source.Books[0], 1);
            ProjectScanner.ScanChapter(source, registry, source.Books[0], 2);
            ApproveAll(registry, Profiles.Jehovah, "யெகோவா");

            string outDir = Path.Combine(root, "T-jehovah");
            ExportResult result = PublicationExporter.Export(source, registry, Profiles.Jehovah, outDir, null);
            False("export with an unscanned book is blocked", result.Success);
            False("nothing is written when blocked", Directory.Exists(outDir));
            True("the export registered the missing name", registry.Find("EXO.1.1.YHWH.1") != null);
            True("issue names the unapproved occurrence", result.Issues[0].StartsWith("EXO.1.1.YHWH.1"));

            ApproveAll(registry, Profiles.Jehovah, "யெகோவா");
            result = PublicationExporter.Export(source, registry, Profiles.Jehovah, outDir, null);
            True("export succeeds once everything is approved", result.Success);
            Equal("one file per book", 2, result.Files.Count);
            Equal("three names rendered", 3, result.Rendered);

            string gen = File.ReadAllText(Path.Combine(outDir, "01GEN.SFM"));
            True("book starts with its \\id line", gen.StartsWith("\\id GEN Test\n"));
            False("no source-profile name is left", gen.Contains("கர்த்தர்"));
            Equal("only the registered zones differ",
                Gen.Replace("நம்மைக் \\nd கர்த்தர்\\nd*", "நம்மை \\nd யெகோவா\\nd*").Replace("கர்த்தர்", "யெகோவா"), gen);
            False("no byte-order mark", File.ReadAllBytes(Path.Combine(outDir, "02EXO.SFM"))[0] == 0xEF);

            // A book that left the project must not block later exports.
            source.Remove(2);
            result = PublicationExporter.Export(source, registry, Profiles.Jehovah, outDir, null);
            True("export without the removed book succeeds", result.Success);
            True("its records are orphans", registry.Find("EXO.1.1.YHWH.1").Orphan);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static void RegistryRoundTrip()
    {
        string root = TempDir();
        try
        {
            string path = Path.Combine(root, "sub", "T.json");
            DivineNameRegistry registry = NewRegistry();
            registry.LexicalFallback = true;
            Scan(registry, "GEN", Gen);
            ApproveAll(registry, Profiles.Jehovah, "யெகோவா");
            registry.Occurrences[0].Notes = "braces },{ and \"quotes\" and a\ttab";
            registry.Occurrences[0].Skip = true;

            RegistryStore.SaveTo(registry, path);
            False("no temporary file left", File.Exists(path + ".tmp"));
            RegistryStore.SaveTo(registry, path);
            True("previous version kept as backup", File.Exists(path + ".bak"));
            True("file is indented", File.ReadAllText(path).Contains("\r\n  \"Occurrences\": ["));

            DivineNameRegistry loaded = RegistryStore.LoadFrom(path, "T");
            Equal("occurrences survive", 2, loaded.Occurrences.Count);
            OccurrenceRecord o = loaded.Find(registry.Occurrences[0].Key);
            Equal("notes survive formatting", registry.Occurrences[0].Notes, o.Notes);
            Equal("tamil survives", "யெகோவா", o.Jehovah.Surface);
            True("approval survives", o.Jehovah.Approved);
            True("skip survives", o.Skip);
            True("fallback setting survives", loaded.LexicalFallback);
            Equal("context hash survives", registry.Occurrences[0].ContextHash, o.ContextHash);

            Equal("missing file gives an empty registry", 0,
                RegistryStore.LoadFrom(Path.Combine(root, "none.json"), "T").Occurrences.Count);

            string corrupt = Path.Combine(root, "corrupt.json");
            File.WriteAllText(corrupt, "{ not json");
            bool threw = false;
            try { RegistryStore.LoadFrom(corrupt, "T"); }
            catch (InvalidDataException) { threw = true; }
            True("a corrupt file is reported, not replaced", threw && File.ReadAllText(corrupt) == "{ not json");

            // A registry written by schema 0.1.0.
            string legacy = Path.Combine(root, "legacy.json");
            File.WriteAllText(legacy,
                "{\"SchemaVersion\":\"0.1.0\",\"ProjectShortName\":\"T\",\"Occurrences\":[{" +
                "\"Key\":\"GEN.1.1.YHWH.1\",\"BookCode\":\"GEN\",\"Chapter\":1,\"Verse\":\"1\",\"Ordinal\":1," +
                "\"PreviousWord\":\"நம்மை\",\"SourceName\":\"கர்த்தர்\",\"NextWord\":\"காப்பார்\"," +
                "\"GrammarTag\":\"NOM\",\"SourceLeftJoin\":\"க்\",\"SourceRightJoin\":\"\"," +
                "\"ContextHash\":\"" + TextUtil.Sha256("T|GEN|1|1|1|நம்மை|கர்த்தர்|காப்பார்") + "\",\"Stale\":true," +
                "\"Karthar\":{\"Surface\":\"கர்த்தர்\",\"LeftJoin\":\"க்\",\"RightJoin\":\"\",\"Approved\":false}," +
                "\"Yahweh\":{\"Surface\":\"\",\"LeftJoin\":\"\",\"RightJoin\":\"\",\"Approved\":false}," +
                "\"Jehovah\":{\"Surface\":\"யெகோவா\",\"LeftJoin\":\"\",\"RightJoin\":\"\",\"Approved\":true}}]}");

            DivineNameRegistry old = RegistryStore.LoadFrom(legacy, "T");
            OccurrenceRecord legacyRecord = old.Find("GEN.1.1.YHWH.1");
            Equal("legacy record is a marked name", OccurrenceKind.Marked, legacyRecord.Kind);
            False("legacy stale flag on an approved record is cleared", legacyRecord.Stale);

            Scan(old, "GEN", Gen);
            True("legacy approval is still valid after a scan", legacyRecord.Jehovah.Approved);
            False("legacy record is not stale after a scan", legacyRecord.Stale);

            // Schema 0.1.0 kept lexical matches under YHWH keys. In a project
            // without \\nd markers they move to LEX keys with their work intact.
            string unmarked = Gen.Replace("\\nd ", "").Replace("\\nd*", "");
            old = RegistryStore.LoadFrom(legacy, "T");
            old.LexicalFallback = true;
            Scan(old, "GEN", unmarked);
            OccurrenceRecord moved = old.Find("GEN.1.1.LEX.1");
            True("legacy lexical record moved to its LEX key", moved != null && old.Find("GEN.1.1.YHWH.1") == null);
            True("moved record keeps its approval", moved != null && moved.Jehovah.Approved && !moved.Orphan);
            Equal("moved record is lexical", OccurrenceKind.Lexical, moved.Kind);
            Equal("no duplicate was added", 2, old.Occurrences.Count);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static void SortOrderIsCanonical()
    {
        List<OccurrenceRecord> records = new List<OccurrenceRecord>();
        string[] refs = { "1CH|1|1", "GEN|1|10", "EXO|1|1", "GEN|1|2", "GEN|1|2-3", "MAT|1|1", "GEN|1|0", "XXA|1|1" };
        foreach (string r in refs)
        {
            string[] parts = r.Split('|');
            OccurrenceRecord o = new OccurrenceRecord();
            o.BookCode = parts[0];
            o.Chapter = int.Parse(parts[1]);
            o.Verse = parts[2];
            o.Ordinal = 1;
            records.Add(o);
        }
        records.Sort(BookOrder.Compare);

        List<string> order = new List<string>();
        foreach (OccurrenceRecord o in records) order.Add(o.BookCode + " " + o.Verse);
        Equal("canonical book order, numeric verses",
            "GEN 0, GEN 2, GEN 2-3, GEN 10, EXO 1, 1CH 1, MAT 1, XXA 1", string.Join(", ", order.ToArray()));
    }

    private static void TextEditsIntegrity()
    {
        List<TextEdit> edits = new List<TextEdit>();
        edits.Add(new TextEdit { Key = "b", Start = 6, Length = 5, Replacement = "there" });
        edits.Add(new TextEdit { Key = "a", Start = 0, Length = 5, Replacement = "HELLO!" });

        string rendered = TextEdits.Apply("hello world.", edits);
        Equal("edits applied in order", "HELLO! there.", rendered);
        True("integrity holds", TextEdits.VerifyOnlyZonesDiffer("hello world.", rendered, edits) == null);
        True("a change outside the zones is detected",
            TextEdits.VerifyOnlyZonesDiffer("hello world.", "HELLO! there!", edits) != null);

        edits.Add(new TextEdit { Key = "c", Start = 3, Length = 4, Replacement = "x" });
        bool threw = false;
        try { TextEdits.Apply("hello world.", edits); }
        catch (InvalidOperationException) { threw = true; }
        True("overlapping edits are refused", threw);
    }

    // ------------------------------------------------------------------

    private static void Run(string name, Action test)
    {
        int before = _fails;
        try
        {
            test();
        }
        catch (Exception ex)
        {
            Console.WriteLine("FAIL " + name + " threw " + ex);
            _fails++;
        }
        Console.WriteLine((_fails == before ? "ok   " : "FAIL ") + name);
    }

    public static int Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        Run("sandhi suggestions", SandhiSuggestions);
        Run("locator: basics", LocatorBasics);
        Run("locator: right join, two names in a verse", LocatorRightJoinAndTwoInVerse);
        Run("locator: psalm titles and book introductions", LocatorPreVerseAndIntro);
        Run("locator: poetry and footnotes", LocatorPoetryAndFootnotes);
        Run("locator: lexical fallback", LocatorLexicalFallback);
        Run("locator: repeated references", LocatorDuplicateReferences);
        Run("registry: stale is cleared by re-approval", StaleIsClearedByReapproval);
        Run("registry: orphans are flagged, not deleted", OrphansAreFlaggedNotDeleted);
        Run("registry: chapter scan scope", ChapterScanOnlyTouchesItsChapter);
        Run("render: name and left join", RenderChangesNameAndLeftJoin);
        Run("render: poetry line break", RenderAcrossPoetryLineBreak);
        Run("render: adds join, keeps markup", RenderAddsLeftJoinAndKeepsMarkup);
        Run("render: refuses mixed names", RenderRefusesMixedNames);
        Run("render: refuses impossible left join", RenderRefusesImpossibleLeftJoin);
        Run("render: skip", SkipLeavesNameUnchanged);
        Run("render: lexical names", LexicalNamesRender);
        Run("qa: punctuation and joins", QaRespectsPunctuationAndJoins);
        Run("qa: registry report", QaReportSummarisesRegistry);
        Run("export: all or nothing", ExportIsAllOrNothing);
        Run("store: round trip, backup, legacy schema", RegistryRoundTrip);
        Run("grid sort order", SortOrderIsCanonical);
        Run("text edits and integrity rule", TextEditsIntegrity);

        Console.WriteLine();
        Console.WriteLine(_fails == 0
            ? "ALL TESTS PASS (" + _passes + " checks)"
            : _fails + " CHECK(S) FAILED, " + _passes + " passed");
        return _fails == 0 ? 0 : 1;
    }
}
