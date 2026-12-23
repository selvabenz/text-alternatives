using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Paratext.PluginInterfaces;

namespace TamilDivineName.Paratext95
{
    /// <summary>
    /// The plugin panel. It only shows data and forwards commands; scanning,
    /// merging, QA and export live in the Core classes.
    /// </summary>
    public sealed class DivineNameControl : EmbeddedPluginControl
    {
        private const int MaxReportLines = 2000;

        private IProject _project;
        private IVerseRef _verseRef;
        private DivineNameRegistry _registry;

        private bool _busy;
        private bool _dirty;
        private bool _fillingGrid;
        private bool _hasPendingProject;
        private IProject _pendingProject;

        private readonly FlowLayoutPanel _toolbar;
        private readonly Label _projectLabel;
        private readonly DataGridView _grid;
        private readonly TextBox _report;
        private readonly CheckBox _lexicalFallback;
        private readonly ComboBox _profile;

        public DivineNameControl()
        {
            Dock = DockStyle.Fill;

            _toolbar = new FlowLayoutPanel();
            _toolbar.Dock = DockStyle.Top;
            _toolbar.AutoSize = true;
            _toolbar.WrapContents = true;

            _projectLabel = new Label { AutoSize = true, Padding = new Padding(4, 8, 10, 4) };
            _lexicalFallback = new CheckBox { Text = "Lexical fallback", AutoSize = true, Padding = new Padding(4, 7, 4, 4) };
            _profile = new ComboBox { Width = 110, DropDownStyle = ComboBoxStyle.DropDownList };
            _profile.Items.AddRange(new object[] { Profiles.Karthar, Profiles.Yahweh, Profiles.Jehovah });
            _profile.SelectedIndex = 0;

            _toolbar.Controls.Add(_projectLabel);
            _toolbar.Controls.Add(_lexicalFallback);
            _toolbar.Controls.Add(new Label { Text = "Profile:", AutoSize = true, Padding = new Padding(4, 8, 0, 4) });
            _toolbar.Controls.Add(_profile);
            AddButton("Scan Chapter", ScanCurrentChapter);
            AddButton("Scan Whole Bible", ScanWholeBible);
            AddButton("Save Registry", SaveRegistry);
            AddButton("Run QA", RunQa);
            AddButton("Remove Orphans", RemoveOrphans);
            AddButton("Export Profile", ExportProfile);

            _grid = new DataGridView();
            _grid.Dock = DockStyle.Fill;
            _grid.AutoGenerateColumns = false;
            _grid.AllowUserToAddRows = false;
            _grid.AllowUserToDeleteRows = false;
            _grid.RowHeadersVisible = false;
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells;
            _grid.CellValueChanged += delegate { if (!_fillingGrid) _dirty = true; };

            AddTextColumn("Key", "Key", true, 150);
            AddTextColumn("Type", "Kind", true, 40);
            AddTextColumn("Previous", "PreviousWord", true, 90);
            AddTextColumn("Source", "SourceName", true, 100);
            AddTextColumn("Next", "NextWord", true, 100);
            AddTextColumn("Grammar", "Grammar", false, 70);
            AddCheckColumn("Skip", "Skip");

            AddProfileColumns("Karthar", "K");
            AddProfileColumns("Yahweh", "Y");
            AddProfileColumns("Jehovah", "J");

            AddCheckColumn("Stale", "Stale", true);
            AddCheckColumn("Orphan", "Orphan", true);

            _report = new TextBox();
            _report.Dock = DockStyle.Bottom;
            _report.Multiline = true;
            _report.ScrollBars = ScrollBars.Both;
            _report.WordWrap = false;
            _report.Height = 145;
            _report.ReadOnly = true;
            _report.Font = new Font(FontFamily.GenericMonospace, 9);

            Controls.Add(_grid);
            Controls.Add(_report);
            Controls.Add(_toolbar);
        }

        // ---------------------------------------------------------------
        // Paratext hooks
        // ---------------------------------------------------------------

        public override void OnAddedToParent(IPluginChildWindow parent, IWindowPluginHost host, string state)
        {
            parent.SetTitle(TamilDivineNamePlugin.PluginTitle);
            _verseRef = parent.CurrentState.VerseRef;
            SetProject(parent.CurrentState.Project);

            parent.ProjectChanged += delegate(IPluginChildWindow sender, IProject p)
            {
                SetProject(p);
            };

            parent.VerseRefChanged += delegate(IPluginChildWindow sender, IVerseRef oldRef, IVerseRef newRef)
            {
                _verseRef = newRef;
            };
        }

        public override string GetState() { return null; }
        public override void DoLoad(IProgressInfo progressInfo) { }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            // Closing the panel must not lose review work.
            try { SaveIfDirty(); }
            catch (Exception) { }
            base.OnHandleDestroyed(e);
        }

        // ---------------------------------------------------------------
        // Project handling
        // ---------------------------------------------------------------

        private void SetProject(IProject project)
        {
            if (_busy)
            {
                // A command is running against the current project; switch afterwards.
                _pendingProject = project;
                _hasPendingProject = true;
                return;
            }

            try
            {
                SaveIfDirty();
            }
            catch (Exception ex)
            {
                ShowError("Saving the registry of the previous project failed.", ex);
            }

            _project = project;
            _registry = null;
            _dirty = false;

            if (_project == null)
            {
                _projectLabel.Text = "No project";
                RefreshGrid();
                ShowStatus("Open a Scripture project to begin.");
                return;
            }

            _projectLabel.Text = "Project: " + _project.ShortName;
            try
            {
                _registry = RegistryStore.Load(_project.ShortName);
                _lexicalFallback.Checked = _registry.LexicalFallback;
                RefreshGrid();
                ShowStatus(_registry.Occurrences.Count + " occurrence(s) in the registry.");
            }
            catch (Exception ex)
            {
                RefreshGrid();
                ShowError("The registry could not be loaded. Commands are disabled for this project.", ex);
            }
        }

        private bool Ready()
        {
            if (_project != null && _registry != null) return true;
            ShowStatus(_project == null
                ? "Open a Scripture project to begin."
                : "The registry for this project could not be loaded; see the earlier message.");
            return false;
        }

        // ---------------------------------------------------------------
        // Commands
        // ---------------------------------------------------------------

        private void ScanCurrentChapter()
        {
            if (!Ready()) return;
            if (_verseRef == null)
            {
                ShowStatus("No current reference.");
                return;
            }

            CommitGrid();
            _registry.LexicalFallback = _lexicalFallback.Checked;

            BookRef book = new BookRef(_verseRef.BookNum, _verseRef.BookCode);
            ScanSummary summary = ProjectScanner.ScanChapter(
                new ParatextScriptureSource(_project), _registry, book, _verseRef.ChapterNum);

            RegistryStore.Save(_registry);
            _dirty = false;
            RefreshGrid();
            ShowStatus("Scanned " + book.Code + " " + _verseRef.ChapterNum + ". " + summary);
        }

        private void ScanWholeBible()
        {
            if (!Ready()) return;

            CommitGrid();
            _registry.LexicalFallback = _lexicalFallback.Checked;

            ScanSummary summary = ProjectScanner.ScanAll(
                new ParatextScriptureSource(_project), _registry, ReportProgress);

            RegistryStore.Save(_registry);
            _dirty = false;
            RefreshGrid();
            ShowStatus("Whole-Bible scan complete. " + summary);
        }

        private void SaveRegistry()
        {
            if (!Ready()) return;
            CommitGrid();
            RegistryStore.Save(_registry);
            _dirty = false;
            ShowStatus("Registry saved.");
        }

        private void RunQa()
        {
            if (!Ready()) return;
            CommitGrid();

            string profile = SelectedProfile();
            List<string> lines = new List<string>();
            int errors = 0;

            foreach (OccurrenceRecord o in SortedOccurrences())
            {
                foreach (QaFinding f in TamilSandhiEngine.Check(o, profile))
                {
                    if (TamilSandhiEngine.IsBlocking(f)) errors++;
                    lines.Add(f.ToString());
                }
            }

            if (lines.Count == 0)
                lines.Add("PASS: no QA findings for " + profile + ".");
            else
                lines.Insert(0, errors + " blocking finding(s), " + (lines.Count - errors) + " other, for " + profile + ".");

            ShowLines(lines);
        }

        private void RemoveOrphans()
        {
            if (!Ready()) return;
            CommitGrid();

            int count = RegistryUpdater.CountOrphans(_registry);
            if (count == 0)
            {
                ShowStatus("No orphaned occurrences. Scan first to detect names that were removed from Scripture.");
                return;
            }

            DialogResult answer = MessageBox.Show(
                count + " occurrence(s) are no longer present in Scripture.\n" +
                "Delete them from the registry, including any approved forms?",
                TamilDivineNamePlugin.PluginTitle,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;

            RegistryUpdater.RemoveOrphans(_registry);
            RegistryStore.Save(_registry);
            _dirty = false;
            RefreshGrid();
            ShowStatus("Removed " + count + " orphaned occurrence(s).");
        }

        private void ExportProfile()
        {
            if (!Ready()) return;
            CommitGrid();
            _registry.LexicalFallback = _lexicalFallback.Checked;

            string profile = SelectedProfile();
            string outDir;

            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = "Choose publication export folder";
                if (dlg.ShowDialog() != DialogResult.OK) return;
                outDir = Path.Combine(dlg.SelectedPath, _project.ShortName + "-" + profile);
            }

            if (Directory.Exists(outDir) && Directory.GetFileSystemEntries(outDir).Length > 0)
            {
                DialogResult answer = MessageBox.Show(
                    "The folder already contains files:\n" + outDir + "\n\nOverwrite the exported books?",
                    TamilDivineNamePlugin.PluginTitle,
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (answer != DialogResult.Yes) return;
            }

            ExportResult result = PublicationExporter.Export(
                new ParatextScriptureSource(_project), _registry, profile, outDir, ReportProgress);

            // The export rescans the project, so the registry may have changed
            // even when nothing was written.
            RegistryStore.Save(_registry);
            _dirty = false;
            RefreshGrid();

            List<string> lines = new List<string>();
            if (result.Success)
            {
                lines.Add("Exported " + result.Files.Count + " book(s) for " + profile + " to " + outDir);
                lines.Add(result.Rendered + " divine name(s) rendered, " + result.Skipped + " left unchanged (Skip).");
                ShowLines(lines);
                MessageBox.Show("Publication USFM exported to:\n" + outDir, TamilDivineNamePlugin.PluginTitle);
                return;
            }

            lines.Add("EXPORT BLOCKED for " + profile + ": " + result.Issues.Count + " issue(s). Nothing was written.");
            lines.Add("Scan: " + result.Scan);
            lines.AddRange(result.Issues);
            ShowLines(lines);

            MessageBox.Show(
                "Export blocked. Nothing was written.\n" + result.Issues.Count +
                " issue(s) must be resolved first; they are listed below the grid.\n\nFirst issue:\n" + result.Issues[0],
                TamilDivineNamePlugin.PluginTitle,
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }

        // ---------------------------------------------------------------
        // Command plumbing
        // ---------------------------------------------------------------

        /// <summary>
        /// Runs one command at a time, with errors reported instead of thrown
        /// into Paratext, and applies a project switch that arrived meanwhile.
        /// </summary>
        private void RunCommand(Action command)
        {
            if (_busy) return;

            _busy = true;
            _toolbar.Enabled = false;
            Cursor previousCursor = Cursor;
            Cursor = Cursors.WaitCursor;

            try
            {
                command();
            }
            catch (Exception ex)
            {
                ShowError("The command failed.", ex);
            }
            finally
            {
                Cursor = previousCursor;
                _toolbar.Enabled = true;
                _busy = false;
            }

            if (_hasPendingProject)
            {
                IProject next = _pendingProject;
                _pendingProject = null;
                _hasPendingProject = false;
                SetProject(next);
            }
        }

        private void ReportProgress(BookRef book)
        {
            _report.Text = "Reading " + book.Code + "...";
            _report.Update();
        }

        private void SaveIfDirty()
        {
            if (!_dirty || _registry == null || _project == null) return;
            CommitGrid();
            RegistryStore.Save(_registry);
            _dirty = false;
        }

        private string SelectedProfile()
        {
            return Convert.ToString(_profile.SelectedItem);
        }

        // ---------------------------------------------------------------
        // Grid
        // ---------------------------------------------------------------

        private List<OccurrenceRecord> SortedOccurrences()
        {
            List<OccurrenceRecord> sorted = new List<OccurrenceRecord>(_registry.Occurrences);
            sorted.Sort(BookOrder.Compare);
            return sorted;
        }

        private void RefreshGrid()
        {
            _fillingGrid = true;
            try
            {
                int firstRow = _grid.FirstDisplayedScrollingRowIndex;
                _grid.Rows.Clear();
                if (_registry == null) return;

                List<DataGridViewRow> rows = new List<DataGridViewRow>(_registry.Occurrences.Count);
                foreach (OccurrenceRecord o in SortedOccurrences())
                {
                    DataGridViewRow row = new DataGridViewRow();
                    row.CreateCells(
                        _grid,
                        o.Key,
                        o.Kind,
                        o.PreviousWord,
                        o.SourceName,
                        o.NextWord,
                        o.GrammarTag,
                        o.Skip,
                        o.Karthar.Surface, o.Karthar.LeftJoin, o.Karthar.RightJoin, o.Karthar.Approved,
                        o.Yahweh.Surface, o.Yahweh.LeftJoin, o.Yahweh.RightJoin, o.Yahweh.Approved,
                        o.Jehovah.Surface, o.Jehovah.LeftJoin, o.Jehovah.RightJoin, o.Jehovah.Approved,
                        o.Stale,
                        o.Orphan);
                    rows.Add(row);
                }

                _grid.Rows.AddRange(rows.ToArray());

                if (firstRow > 0 && firstRow < _grid.Rows.Count)
                    _grid.FirstDisplayedScrollingRowIndex = firstRow;
            }
            finally
            {
                _fillingGrid = false;
            }
        }

        /// <summary>Copy what the editor typed in the grid into the registry.</summary>
        private void CommitGrid()
        {
            if (_registry == null) return;
            _grid.EndEdit();

            foreach (DataGridViewRow row in _grid.Rows)
            {
                OccurrenceRecord record = _registry.Find(CellText(row, "Key"));
                if (record == null) continue;

                RecordEdit edit = new RecordEdit();
                edit.GrammarTag = CellText(row, "Grammar");
                edit.Skip = CellFlag(row, "Skip");
                ReadProfile(row, edit.Karthar, "Karthar");
                ReadProfile(row, edit.Yahweh, "Yahweh");
                ReadProfile(row, edit.Jehovah, "Jehovah");

                RegistryUpdater.ApplyEdit(record, edit);
                ShowStale(row, record.Stale);
            }
        }

        private void ShowStale(DataGridViewRow row, bool stale)
        {
            if (CellFlag(row, "Stale") == stale) return;

            bool wasFilling = _fillingGrid;
            _fillingGrid = true;
            try { row.Cells["Stale"].Value = stale; }
            finally { _fillingGrid = wasFilling; }
        }

        private static void ReadProfile(DataGridViewRow row, ProfileRendering p, string prefix)
        {
            p.Surface = CellText(row, prefix + "Surface");
            p.LeftJoin = CellText(row, prefix + "Left");
            p.RightJoin = CellText(row, prefix + "Right");
            p.Approved = CellFlag(row, prefix + "Approved");
        }

        private static string CellText(DataGridViewRow row, string name)
        {
            object v = row.Cells[name].Value;
            return v == null ? "" : Convert.ToString(v);
        }

        private static bool CellFlag(DataGridViewRow row, string name)
        {
            object v = row.Cells[name].Value;
            return v != null && Convert.ToBoolean(v);
        }

        // ---------------------------------------------------------------
        // Report box
        // ---------------------------------------------------------------

        private void ShowStatus(string text)
        {
            _report.Text = text + Environment.NewLine + "Registry: " +
                           (_project == null ? "" : RegistryStore.GetRegistryPath(_project.ShortName));
        }

        private void ShowLines(List<string> lines)
        {
            if (lines.Count > MaxReportLines)
            {
                int hidden = lines.Count - MaxReportLines;
                lines = lines.GetRange(0, MaxReportLines);
                lines.Add("... and " + hidden + " more.");
            }
            _report.Lines = lines.ToArray();
        }

        private void ShowError(string what, Exception ex)
        {
            _report.Text = "ERROR: " + what + Environment.NewLine + ex.Message;
            MessageBox.Show(
                what + "\n\n" + ex.Message,
                TamilDivineNamePlugin.PluginTitle,
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }

        // ---------------------------------------------------------------
        // Construction helpers
        // ---------------------------------------------------------------

        private void AddButton(string text, Action command)
        {
            Button button = new Button { Text = text, AutoSize = true };
            button.Click += delegate { RunCommand(command); };
            _toolbar.Controls.Add(button);
        }

        private void AddProfileColumns(string prefix, string shortName)
        {
            AddTextColumn(prefix, prefix + "Surface", false, 100);
            AddTextColumn(shortName + "-L", prefix + "Left", false, 45);
            AddTextColumn(shortName + "-R", prefix + "Right", false, 45);
            AddCheckColumn(shortName + " ✓", prefix + "Approved");
        }

        private void AddTextColumn(string header, string name, bool readOnly, int width)
        {
            DataGridViewTextBoxColumn c = new DataGridViewTextBoxColumn();
            c.HeaderText = header;
            c.Name = name;
            c.ReadOnly = readOnly;
            c.Width = width;
            _grid.Columns.Add(c);
        }

        private void AddCheckColumn(string header, string name, bool readOnly = false)
        {
            DataGridViewCheckBoxColumn c = new DataGridViewCheckBoxColumn();
            c.HeaderText = header;
            c.Name = name;
            c.ReadOnly = readOnly;
            c.Width = 45;
            _grid.Columns.Add(c);
        }
    }
}
