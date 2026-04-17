using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace payroll
{
    /// <summary>
    /// Premium side-sheet form: "Payroll Statutory Calculator"
    /// Provides configurable rule management, tax band editing,
    /// live calculation preview, and audit/snapshot viewing.
    /// </summary>
    public class StatutoryCalculatorForm : Form
    {
        private readonly int _year;
        private readonly int _month;
        private readonly string _period;

        private TabControl _tabs;

        // Tab 1 — Version Management
        private DataGridView _gridVersions;
        private Label _lblVersionStatus;

        // Tab 2 — Rules & Tax Bands
        private DataGridView _gridRules;
        private DataGridView _gridBands;
        private int _selectedVersionId = -1;
        private Label _lblRuleVersionInfo;

        // Tab 3 — Calculator Preview
        private TextBox _txtBasic, _txtHouseAllow, _txtOtherAllow, _txtPension, _txtOvertime;
        private Label _lblCalcGross, _lblCalcOT, _lblCalcHouseAllow, _lblCalcOtherAllow,
                      _lblCalcGrossTotal, _lblCalcNSSF, _lblCalcNSSFEmployer, _lblCalcSHIF,
                      _lblCalcHLevy, _lblCalcTaxable, _lblCalcPAYE, _lblCalcTotalDed,
                      _lblCalcEmployerCost, _lblCalcNetPay;
        private Panel _calcResultPanel;

        // Tab 4 — Audit / Snapshots
        private DataGridView _gridSnapshots;
        private TextBox _txtSnapshotJson;

        // Colors matching system theme
        private static readonly Color ClrDark = Color.FromArgb(88, 24, 10);
        private static readonly Color ClrBg = Color.FromArgb(255, 247, 243);
        private static readonly Color ClrAccent = Color.FromArgb(140, 42, 18);
        private static readonly Color ClrGreen = Color.FromArgb(46, 125, 50);
        private static readonly Color ClrHeader = Color.FromArgb(248, 242, 238);

        public StatutoryCalculatorForm(int year, int month)
        {
            _year = year;
            _month = month;
            _period = year + "/" + month.ToString("D2");
            BuildForm();
            LoadVersions();
        }

        // ══════════════════════════════════════════════════════════��═════
        //  FORM CONSTRUCTION
        // ════════════════════════════════════════════════════════════════

        private void BuildForm()
        {
            Text = "Payroll Statutory Calculator — PREVIEW ONLY — " + _period;
            Size = new Size(960, 720);
            MinimumSize = new Size(800, 600);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = ClrBg;
            Font = new Font("Tahoma", 9F);
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            ShowInTaskbar = false;

            // ── Header banner ──
            Panel header = new Panel
            {
                Dock = DockStyle.Top, Height = 56, BackColor = ClrDark
            };
            header.Paint += (s, e) =>
            {
                using (Brush b = new LinearGradientBrush(header.ClientRectangle,
                    Color.FromArgb(110, 30, 12), ClrDark, 0F))
                    e.Graphics.FillRectangle(b, header.ClientRectangle);
            };

            Label headerTitle = new Label
            {
                Text = "\u2699  Payroll Statutory Calculator  \u2014  PREVIEW ONLY",
                ForeColor = Color.White,
                Font = new Font("Tahoma", 14F, FontStyle.Bold),
                Location = new Point(16, 6), AutoSize = true
            };
            Label headerSub = new Label
            {
                Text = "Period: " + _period + "  |  Simulation preview \u2014 does NOT affect payroll generation",
                ForeColor = Color.FromArgb(255, 220, 200),
                Font = new Font("Tahoma", 8.5F),
                Location = new Point(18, 32), AutoSize = true
            };
            header.Controls.AddRange(new Control[] { headerTitle, headerSub });

            // ── Tabs ──
            _tabs = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Tahoma", 9.5F, FontStyle.Bold),
                Padding = new Point(12, 6)
            };

            _tabs.TabPages.Add(BuildVersionsTab());
            _tabs.TabPages.Add(BuildRulesTab());
            _tabs.TabPages.Add(BuildCalculatorTab());
            _tabs.TabPages.Add(BuildAuditTab());

            Controls.Add(_tabs);
            Controls.Add(header);
        }

        // ════════════════════════════════════════════════════════════════
        //  TAB 1 — RULE VERSIONS
        // ════════════════════════════════════════════════════════════════

        private TabPage BuildVersionsTab()
        {
            TabPage tp = new TabPage("Rule Versions") { BackColor = ClrBg, Padding = new Padding(8) };

            Panel toolbar = new Panel { Dock = DockStyle.Top, Height = 44 };

            Button btnNew = MakeBtn("New Draft", 0, ClrDark);
            btnNew.Click += delegate { CreateNewDraft(); };

            Button btnClone = MakeBtn("Clone Selected", 110, Color.FromArgb(43, 87, 151));
            btnClone.Click += delegate { CloneSelected(); };

            Button btnActivate = MakeBtn("Activate", 240, ClrGreen);
            btnActivate.Click += delegate { ActivateSelected(); };

            Button btnArchive = MakeBtn("Archive", 340, Color.FromArgb(120, 80, 50));
            btnArchive.Click += delegate { ArchiveSelected(); };

            Button btnCarryFwd = MakeBtn("Carry Forward", 440, Color.FromArgb(43, 87, 151));
            btnCarryFwd.Width = 120;
            btnCarryFwd.Click += delegate { DoCarryForward(); };

            _lblVersionStatus = new Label
            {
                Location = new Point(570, 12), AutoSize = true,
                Font = new Font("Tahoma", 9F, FontStyle.Italic),
                ForeColor = Color.FromArgb(120, 80, 50)
            };

            toolbar.Controls.AddRange(new Control[] { btnNew, btnClone, btnActivate, btnArchive, btnCarryFwd, _lblVersionStatus });

            _gridVersions = new DataGridView();
            ApplyGrid(_gridVersions);
            _gridVersions.SelectionChanged += delegate { OnVersionSelected(); };
            _gridVersions.CellFormatting += GridVersions_CellFormatting;

            tp.Controls.Add(_gridVersions);
            tp.Controls.Add(toolbar);
            return tp;
        }

        private void GridVersions_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (_gridVersions.Columns[e.ColumnIndex].Name == "Status" && e.Value != null)
            {
                string status = e.Value.ToString();
                if (status == "Active")
                {
                    e.CellStyle.ForeColor = ClrGreen;
                    e.CellStyle.Font = new Font("Tahoma", 9F, FontStyle.Bold);
                }
                else if (status == "Archived")
                {
                    e.CellStyle.ForeColor = Color.Gray;
                }
                else if (status == "Frozen")
                {
                    e.CellStyle.ForeColor = Color.FromArgb(43, 87, 151);
                    e.CellStyle.Font = new Font("Tahoma", 9F, FontStyle.Bold);
                }
            }
        }

        // ════════════════════════════════════════════════════════════════
        //  TAB 2 — RULES & TAX BANDS
        // ════════════════════════════════════════════════════════════════

        private TabPage BuildRulesTab()
        {
            TabPage tp = new TabPage("Rules & Tax Bands") { BackColor = ClrBg, Padding = new Padding(8) };

            _lblRuleVersionInfo = new Label
            {
                Dock = DockStyle.Top, Height = 28,
                Font = new Font("Tahoma", 9F, FontStyle.Bold),
                ForeColor = ClrDark, Text = "Select a version in the Rule Versions tab first",
                TextAlign = ContentAlignment.MiddleLeft
            };

            // Split panel: top = statutory rules, bottom = tax bands
            SplitContainer split = new SplitContainer
            {
                Dock = DockStyle.Fill, Orientation = Orientation.Horizontal,
                SplitterDistance = 280, BackColor = ClrBg
            };

            // ── Statutory Rules panel ──
            Panel rulesHeader = new Panel { Dock = DockStyle.Top, Height = 36 };
            Label lblRules = new Label
            {
                Text = "Statutory Rules (NSSF, SHIF, Housing Levy, PAYE, Config)",
                Font = new Font("Tahoma", 9.5F, FontStyle.Bold), ForeColor = ClrDark,
                Location = new Point(4, 8), AutoSize = true
            };
            Button btnSaveRules = MakeBtn("Save Changes", 500, ClrGreen);
            btnSaveRules.Width = 120;
            btnSaveRules.Click += delegate { SaveRules(); };
            rulesHeader.Controls.AddRange(new Control[] { lblRules, btnSaveRules });

            _gridRules = new DataGridView();
            ApplyGrid(_gridRules);
            _gridRules.ReadOnly = false;
            _gridRules.AllowUserToAddRows = false;
            _gridRules.AllowUserToDeleteRows = false;
            _gridRules.EditMode = DataGridViewEditMode.EditOnEnter;

            split.Panel1.Controls.Add(_gridRules);
            split.Panel1.Controls.Add(rulesHeader);

            // ── Tax Bands panel ──
            Panel bandsHeader = new Panel { Dock = DockStyle.Top, Height = 36 };
            Label lblBands = new Label
            {
                Text = "PAYE Tax Bands",
                Font = new Font("Tahoma", 9.5F, FontStyle.Bold), ForeColor = ClrDark,
                Location = new Point(4, 8), AutoSize = true
            };
            Button btnAddBand = MakeBtn("Add Band", 300, ClrDark);
            btnAddBand.Click += delegate { AddTaxBand(); };
            Button btnDelBand = MakeBtn("Remove", 400, Color.FromArgb(180, 60, 40));
            btnDelBand.Click += delegate { DeleteTaxBand(); };
            Button btnSaveBands = MakeBtn("Save Bands", 500, ClrGreen);
            btnSaveBands.Width = 110;
            btnSaveBands.Click += delegate { SaveTaxBands(); };
            bandsHeader.Controls.AddRange(new Control[] { lblBands, btnAddBand, btnDelBand, btnSaveBands });

            _gridBands = new DataGridView();
            ApplyGrid(_gridBands);
            _gridBands.ReadOnly = false;
            _gridBands.AllowUserToAddRows = false;
            _gridBands.AllowUserToDeleteRows = false;
            _gridBands.EditMode = DataGridViewEditMode.EditOnEnter;

            split.Panel2.Controls.Add(_gridBands);
            split.Panel2.Controls.Add(bandsHeader);

            tp.Controls.Add(split);
            tp.Controls.Add(_lblRuleVersionInfo);
            return tp;
        }

        // ════════════════════════════════════════════════════════════════
        //  TAB 3 — CALCULATOR PREVIEW (earnings + deductions)
        // ════════════════════════════════════════════════════════════════

        private TabPage BuildCalculatorTab()
        {
            TabPage tp = new TabPage("Calculator Preview") { BackColor = ClrBg, Padding = new Padding(12) };

            // ── Input panel ──
            Panel inputPanel = new Panel { Dock = DockStyle.Top, Height = 210 };

            Label lblInput = new Label
            {
                Text = "Enter sample pay components to preview full payroll calculation:",
                Font = new Font("Tahoma", 9.5F, FontStyle.Bold), ForeColor = ClrDark,
                Location = new Point(0, 0), AutoSize = true
            };

            int y = 28;
            _txtBasic = AddInputField(inputPanel, "Basic Pay:", 0, y, "50000");
            _txtHouseAllow = AddInputField(inputPanel, "House Allowance:", 0, y + 34, "10000");
            _txtOtherAllow = AddInputField(inputPanel, "Other Allowances:", 0, y + 68, "5000");
            _txtPension = AddInputField(inputPanel, "Vol. Pension:", 250, y, "0");
            _txtOvertime = AddInputField(inputPanel, "Overtime:", 250, y + 34, "0");

            Button btnCalc = new Button
            {
                Text = "\u2699 Calculate",
                Size = new Size(140, 36),
                Location = new Point(0, y + 110),
                FlatStyle = FlatStyle.Flat,
                BackColor = ClrDark, ForeColor = Color.White,
                Font = new Font("Tahoma", 10F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnCalc.FlatAppearance.BorderSize = 0;
            btnCalc.Click += delegate { RunCalculation(); };

            Button btnClear = MakeBtn("Clear", 150, Color.FromArgb(120, 80, 50));
            btnClear.Location = new Point(150, y + 113);
            btnClear.Click += delegate
            {
                _txtBasic.Text = "0"; _txtHouseAllow.Text = "0"; _txtOtherAllow.Text = "0";
                _txtPension.Text = "0"; _txtOvertime.Text = "0";
            };

            inputPanel.Controls.AddRange(new Control[] { lblInput, btnCalc, btnClear });

            // ── Results panel ──
            _calcResultPanel = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            // Earnings section
            Label lblEarnings = new Label
            {
                Text = "\u25B2  EARNINGS",
                Font = new Font("Tahoma", 10F, FontStyle.Bold), ForeColor = ClrGreen,
                Location = new Point(12, 8), AutoSize = true
            };

            int ry = 30;
            _lblCalcGross = AddResultRow(_calcResultPanel, "Basic Pay:", ref ry);
            _lblCalcOT = AddResultRow(_calcResultPanel, "Overtime:", ref ry);
            _lblCalcHouseAllow = AddResultRow(_calcResultPanel, "House Allowance:", ref ry);
            _lblCalcOtherAllow = AddResultRow(_calcResultPanel, "Other Allowances:", ref ry);
            AddSeparator(_calcResultPanel, ref ry);
            Label lblGrossLabel = new Label { Text = "GROSS EARNINGS:", Location = new Point(12, ry), AutoSize = true,
                Font = new Font("Tahoma", 10F, FontStyle.Bold), ForeColor = ClrDark };
            _calcResultPanel.Controls.Add(lblGrossLabel);
            _lblCalcGrossTotal = new Label { Text = "0.00", Location = new Point(220, ry), AutoSize = true,
                Font = new Font("Tahoma", 10F, FontStyle.Bold), ForeColor = ClrDark };
            _calcResultPanel.Controls.Add(_lblCalcGrossTotal);
            ry += 30;

            // Deductions section
            AddSeparator(_calcResultPanel, ref ry);
            Label lblDeds = new Label
            {
                Text = "\u25BC  DEDUCTIONS",
                Font = new Font("Tahoma", 10F, FontStyle.Bold), ForeColor = Color.FromArgb(180, 60, 40),
                Location = new Point(12, ry), AutoSize = true
            };
            _calcResultPanel.Controls.Add(lblDeds);
            ry += 24;

            Label lblStatutory = new Label { Text = "Statutory:", Location = new Point(12, ry), AutoSize = true,
                Font = new Font("Tahoma", 8.5F, FontStyle.Italic), ForeColor = Color.FromArgb(100, 80, 60) };
            _calcResultPanel.Controls.Add(lblStatutory);
            ry += 18;

            _lblCalcNSSF = AddResultRow(_calcResultPanel, "  NSSF (Employee):", ref ry);
            _lblCalcNSSFEmployer = AddResultRow(_calcResultPanel, "  NSSF (Employer):", ref ry);
            _lblCalcSHIF = AddResultRow(_calcResultPanel, "  SHIF:", ref ry);
            _lblCalcHLevy = AddResultRow(_calcResultPanel, "  Housing Levy:", ref ry);
            _lblCalcTaxable = AddResultRow(_calcResultPanel, "  Taxable Income:", ref ry);
            _lblCalcPAYE = AddResultRow(_calcResultPanel, "  PAYE:", ref ry);

            AddSeparator(_calcResultPanel, ref ry);
            _lblCalcTotalDed = AddResultRow(_calcResultPanel, "TOTAL DEDUCTIONS:", ref ry, true);
            _lblCalcTotalDed.ForeColor = Color.FromArgb(180, 60, 40);

            AddSeparator(_calcResultPanel, ref ry);
            _lblCalcEmployerCost = AddResultRow(_calcResultPanel, "Employer Cost:", ref ry);
            AddSeparator(_calcResultPanel, ref ry);
            _lblCalcNetPay = AddResultRow(_calcResultPanel, "NET PAY:", ref ry, true);

            _calcResultPanel.Controls.Add(lblEarnings);

            tp.Controls.Add(_calcResultPanel);
            tp.Controls.Add(inputPanel);
            return tp;
        }

        // ════════════════════════════════════════════════════════════════
        //  TAB 4 — AUDIT / SNAPSHOTS
        // ════════════════════════════════════════════════════════════════

        private TabPage BuildAuditTab()
        {
            TabPage tp = new TabPage("Audit & Snapshots") { BackColor = ClrBg, Padding = new Padding(8) };

            SplitContainer split = new SplitContainer
            {
                Dock = DockStyle.Fill, Orientation = Orientation.Horizontal,
                SplitterDistance = 200, BackColor = ClrBg
            };

            Panel snapHeader = new Panel { Dock = DockStyle.Top, Height = 32 };
            Label lblSnap = new Label
            {
                Text = "Payroll Run Snapshots (frozen rule sets used at approval time)",
                Font = new Font("Tahoma", 9.5F, FontStyle.Bold), ForeColor = ClrDark,
                Location = new Point(4, 8), AutoSize = true
            };
            snapHeader.Controls.Add(lblSnap);

            _gridSnapshots = new DataGridView();
            ApplyGrid(_gridSnapshots);
            _gridSnapshots.SelectionChanged += delegate { OnSnapshotSelected(); };

            split.Panel1.Controls.Add(_gridSnapshots);
            split.Panel1.Controls.Add(snapHeader);

            Panel jsonHeader = new Panel { Dock = DockStyle.Top, Height = 28 };
            Label lblJson = new Label
            {
                Text = "Snapshot Detail (immutable audit record):",
                Font = new Font("Tahoma", 9F, FontStyle.Bold), ForeColor = ClrDark,
                Location = new Point(4, 6), AutoSize = true
            };
            jsonHeader.Controls.Add(lblJson);

            _txtSnapshotJson = new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ReadOnly = true,
                ScrollBars = ScrollBars.Both, Font = new Font("Consolas", 9F),
                BackColor = Color.FromArgb(252, 250, 248), ForeColor = Color.FromArgb(60, 30, 10),
                WordWrap = false
            };

            split.Panel2.Controls.Add(_txtSnapshotJson);
            split.Panel2.Controls.Add(jsonHeader);

            tp.Controls.Add(split);
            return tp;
        }

        // ════════════════════════════════════════════════════════════════
        //  DATA LOADING
        // ════════════════════════════════════════════════════════════════

        private void LoadVersions()
        {
            try
            {
                using (SQLiteConnection conn = DatabaseHelper.GetConnection())
                {
                    DataTable dt = StatutoryRulesEngine.LoadAllVersions(conn);
                    _gridVersions.DataSource = dt;

                    if (_gridVersions.Columns.Contains("Id"))
                    {
                        _gridVersions.Columns["Id"].Width = 50;
                        _gridVersions.Columns["Id"].HeaderText = "ID";
                    }
                    if (_gridVersions.Columns.Contains("EffectivePeriod"))
                        _gridVersions.Columns["EffectivePeriod"].HeaderText = "Effective Period";
                    if (_gridVersions.Columns.Contains("CreatedBy"))
                        _gridVersions.Columns["CreatedBy"].HeaderText = "Created By";
                    if (_gridVersions.Columns.Contains("CreatedAt"))
                        _gridVersions.Columns["CreatedAt"].HeaderText = "Created At";

                    _lblVersionStatus.Text = dt.Rows.Count + " version(s) found.";

                    // Auto-select first version
                    if (dt.Rows.Count > 0 && _gridVersions.Rows.Count > 0)
                        _gridVersions.Rows[0].Selected = true;
                }
            }
            catch (Exception ex)
            {
                _lblVersionStatus.Text = "Error: " + ex.Message;
            }

            LoadSnapshots();
        }

        private void OnVersionSelected()
        {
            if (_gridVersions.SelectedRows.Count == 0) return;
            DataGridViewRow row = _gridVersions.SelectedRows[0];
            if (row.Cells["Id"].Value == null || row.Cells["Id"].Value == DBNull.Value) return;

            _selectedVersionId = Convert.ToInt32(row.Cells["Id"].Value);
            string period = row.Cells["EffectivePeriod"].Value.ToString();
            string status = row.Cells["Status"].Value.ToString();

            _lblRuleVersionInfo.Text = "Version #" + _selectedVersionId + "  |  Period: " + period +
                "  |  Status: " + status;

            bool editable = (status == "Draft" || status == "Active");
            LoadRulesForVersion(_selectedVersionId, editable);
            LoadTaxBandsForVersion(_selectedVersionId, editable);
        }

        private void LoadRulesForVersion(int versionId, bool editable)
        {
            try
            {
                using (SQLiteConnection conn = DatabaseHelper.GetConnection())
                {
                    DataTable dt = StatutoryRulesEngine.LoadRulesTable(conn, versionId);
                    _gridRules.DataSource = dt;

                    _gridRules.ReadOnly = !editable;
                    if (_gridRules.Columns.Contains("Id")) _gridRules.Columns["Id"].ReadOnly = true;
                    if (_gridRules.Columns.Contains("Category")) _gridRules.Columns["Category"].ReadOnly = true;
                    if (_gridRules.Columns.Contains("RuleKey"))
                    {
                        _gridRules.Columns["RuleKey"].ReadOnly = true;
                        _gridRules.Columns["RuleKey"].HeaderText = "Rule Key";
                    }
                    if (_gridRules.Columns.Contains("RuleValue"))
                        _gridRules.Columns["RuleValue"].HeaderText = "Value";
                    if (_gridRules.Columns.Contains("DisplayOrder"))
                        _gridRules.Columns["DisplayOrder"].Visible = false;
                    if (_gridRules.Columns.Contains("Description"))
                        _gridRules.Columns["Description"].ReadOnly = true;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error loading rules: " + ex.Message);
            }
        }

        private void LoadTaxBandsForVersion(int versionId, bool editable)
        {
            try
            {
                using (SQLiteConnection conn = DatabaseHelper.GetConnection())
                {
                    using (SQLiteCommand cmd = new SQLiteCommand(
                        @"SELECT Id, BandOrder AS 'Order', LowerLimit AS 'From (KES)', UpperLimit AS 'To (KES)',
                                 Rate, Description, Enabled
                          FROM StatutoryTaxBands WHERE VersionId=@vid ORDER BY BandOrder", conn))
                    {
                        cmd.Parameters.Add(new SQLiteParameter("@vid", versionId));
                        using (SQLiteDataAdapter da = new SQLiteDataAdapter(cmd))
                        {
                            DataTable dt = new DataTable();
                            da.Fill(dt);
                            _gridBands.DataSource = dt;
                        }
                    }

                    _gridBands.ReadOnly = !editable;
                    if (_gridBands.Columns.Contains("Id")) _gridBands.Columns["Id"].ReadOnly = true;

                    // Format rate as percentage display
                    if (_gridBands.Columns.Contains("Rate"))
                        _gridBands.Columns["Rate"].DefaultCellStyle.Format = "P2";
                    if (_gridBands.Columns.Contains("From (KES)"))
                        _gridBands.Columns["From (KES)"].DefaultCellStyle.Format = "N0";
                    if (_gridBands.Columns.Contains("To (KES)"))
                        _gridBands.Columns["To (KES)"].DefaultCellStyle.Format = "N0";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error loading tax bands: " + ex.Message);
            }
        }

        private void LoadSnapshots()
        {
            try
            {
                DataTable dt = DatabaseHelper.Query(
                    @"SELECT s.Id, s.PayrollRunId, r.Year, r.Month, r.Status AS RunStatus,
                             s.VersionId, s.SnapshotAt
                      FROM PayrollRunSnapshots s
                      INNER JOIN PayrollRuns r ON s.PayrollRunId = r.Id
                      ORDER BY s.SnapshotAt DESC");
                _gridSnapshots.DataSource = dt;

                if (_gridSnapshots.Columns.Contains("PayrollRunId"))
                    _gridSnapshots.Columns["PayrollRunId"].HeaderText = "Run ID";
                if (_gridSnapshots.Columns.Contains("RunStatus"))
                    _gridSnapshots.Columns["RunStatus"].HeaderText = "Run Status";
                if (_gridSnapshots.Columns.Contains("VersionId"))
                    _gridSnapshots.Columns["VersionId"].HeaderText = "Rule Version";
                if (_gridSnapshots.Columns.Contains("SnapshotAt"))
                    _gridSnapshots.Columns["SnapshotAt"].HeaderText = "Snapshot Time";
            }
            catch { /* snapshots may be empty */ }
        }

        private void OnSnapshotSelected()
        {
            if (_gridSnapshots.SelectedRows.Count == 0) return;
            DataGridViewRow row = _gridSnapshots.SelectedRows[0];
            if (row.Cells["PayrollRunId"].Value == null) return;

            int runId = Convert.ToInt32(row.Cells["PayrollRunId"].Value);
            try
            {
                using (SQLiteConnection conn = DatabaseHelper.GetConnection())
                {
                    string json = StatutoryRulesEngine.LoadSnapshotJson(conn, runId);
                    _txtSnapshotJson.Text = json ?? "(No snapshot data)";
                }
            }
            catch (Exception ex)
            {
                _txtSnapshotJson.Text = "Error: " + ex.Message;
            }
        }

        // ════════════════════════════════════════════════════════════════
        //  VERSION ACTIONS
        // ════════════════════════════════════════════════════════════════

        private void CreateNewDraft()
        {
            try
            {
                using (SQLiteConnection conn = DatabaseHelper.GetConnection())
                {
                    string now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    using (SQLiteCommand cmd = new SQLiteCommand(
                        @"INSERT INTO StatutoryRuleVersions (EffectivePeriod, Status, CreatedBy, CreatedAt, Notes)
                          VALUES(@p, 'Draft', @user, @now, 'New draft')", conn))
                    {
                        cmd.Parameters.Add(new SQLiteParameter("@p", _period));
                        cmd.Parameters.Add(new SQLiteParameter("@user", AppSession.DisplayName));
                        cmd.Parameters.Add(new SQLiteParameter("@now", now));
                        cmd.ExecuteNonQuery();
                    }

                    int newId;
                    using (SQLiteCommand cmd = new SQLiteCommand("SELECT last_insert_rowid()", conn))
                        newId = Convert.ToInt32(cmd.ExecuteScalar());

                    // Seed with default Kenyan rates
                    SeedDefaultRules(conn, newId);

                    DatabaseHelper.LogAudit("StatutoryRuleCreated", "StatutoryRuleVersions", newId,
                        null, null, _year, _month, null, null,
                        "Created new draft rule version #" + newId, AppSession.DisplayName);
                }
                LoadVersions();
                _lblVersionStatus.Text = "New draft version created.";
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SeedDefaultRules(SQLiteConnection conn, int verId)
        {
            // NSSF
            InsRule(conn, verId, "NSSF", "Tier1Ceiling", 7000, "Tier I pensionable earnings ceiling", 1);
            InsRule(conn, verId, "NSSF", "Tier2Ceiling", 36000, "Tier I+II combined ceiling", 2);
            InsRule(conn, verId, "NSSF", "EmployeeRate", 0.06, "Employee contribution rate", 3);
            InsRule(conn, verId, "NSSF", "EmployerRate", 0.06, "Employer contribution rate", 4);
            // SHIF
            InsRule(conn, verId, "SHIF", "Rate", 0.0275, "SHIF rate (% of gross)", 1);
            // Housing Levy
            InsRule(conn, verId, "HousingLevy", "Rate", 0.015, "Housing Levy rate (1.5% of gross)", 1);
            InsRule(conn, verId, "HousingLevy", "Enabled", DatabaseHelper.IsHousingLevyEnabled() ? 1 : 0, "Enabled flag", 2);
            // PAYE
            InsRule(conn, verId, "PAYE", "PersonalRelief", 2400, "Monthly personal relief (KES)", 10);
            InsRule(conn, verId, "PAYE", "InsuranceRelief", 0, "Monthly insurance relief (KES)", 12);
            InsRule(conn, verId, "PAYE", "HousingLevyRelief", 0, "Monthly housing levy relief (KES)", 13);
            InsRule(conn, verId, "PAYE", "NonResidentRate", 0.30, "Non-resident flat tax rate", 11);
            // Config
            InsRule(conn, verId, "PayrollConfig", "MinNetPayPercent", 0.25, "Min net pay % of gross", 1);
            InsRule(conn, verId, "PayrollConfig", "BonusMaxPercent", 0.50, "Max bonus % of basic", 2);
            InsRule(conn, verId, "PayrollConfig", "AdvanceMaxPercent", 0.30, "Max advance % of net", 3);
            InsRule(conn, verId, "PayrollConfig", "LoanRepayMaxPercent", 0.40, "Max loan repay % of net", 4);

            // Default Kenyan PAYE tax bands
            InsBand(conn, verId, 1, 0, 24000, 0.10, "Band 1 (10%)");
            InsBand(conn, verId, 2, 24000, 32333, 0.25, "Band 2 (25%)");
            InsBand(conn, verId, 3, 32333, 500000, 0.30, "Band 3 (30%)");
            InsBand(conn, verId, 4, 500000, 800000, 0.325, "Band 4 (32.5%)");
            InsBand(conn, verId, 5, 800000, 0, 0.35, "Band 5 (35%) remainder");
        }

        private void InsRule(SQLiteConnection conn, int vid, string cat, string key, double val, string desc, int ord)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"INSERT INTO StatutoryRules (VersionId, Category, RuleKey, RuleValue, Description, DisplayOrder)
                  VALUES(@v,@c,@k,@val,@d,@o)", conn))
            {
                cmd.Parameters.AddWithValue("@v", vid);
                cmd.Parameters.AddWithValue("@c", cat);
                cmd.Parameters.AddWithValue("@k", key);
                cmd.Parameters.AddWithValue("@val", val);
                cmd.Parameters.AddWithValue("@d", desc);
                cmd.Parameters.AddWithValue("@o", ord);
                cmd.ExecuteNonQuery();
            }
        }

        private void InsBand(SQLiteConnection conn, int vid, int order, double lo, double up, double rate, string desc)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"INSERT INTO StatutoryTaxBands (VersionId, BandOrder, LowerLimit, UpperLimit, Rate, Description, Enabled)
                  VALUES(@v,@o,@lo,@up,@r,@d,1)", conn))
            {
                cmd.Parameters.AddWithValue("@v", vid);
                cmd.Parameters.AddWithValue("@o", order);
                cmd.Parameters.AddWithValue("@lo", lo);
                cmd.Parameters.AddWithValue("@up", up > 0 ? (object)up : DBNull.Value);
                cmd.Parameters.AddWithValue("@r", rate);
                cmd.Parameters.AddWithValue("@d", desc);
                cmd.ExecuteNonQuery();
            }
        }

        private void CloneSelected()
        {
            if (_selectedVersionId < 0) { MessageBox.Show("Select a version first."); return; }
            try
            {
                using (SQLiteConnection conn = DatabaseHelper.GetConnection())
                {
                    int newId = StatutoryRulesEngine.CloneVersion(conn, _selectedVersionId, _period,
                        "Draft", "Cloned from version #" + _selectedVersionId);

                    DatabaseHelper.LogAudit("StatutoryRuleCloned", "StatutoryRuleVersions", newId,
                        null, null, _year, _month,
                        "SourceVersion=" + _selectedVersionId, "NewVersion=" + newId,
                        "Cloned rule version", AppSession.DisplayName);
                }
                LoadVersions();
                _lblVersionStatus.Text = "Version cloned successfully.";
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message);
            }
        }

        private void ActivateSelected()
        {
            if (_selectedVersionId < 0) { MessageBox.Show("Select a version first."); return; }

            if (MessageBox.Show(
                "Activate version #" + _selectedVersionId + " for period " + _period + "?\n\n" +
                "Any other Active version for this period will be archived.",
                "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            try
            {
                using (SQLiteConnection conn = DatabaseHelper.GetConnection())
                {
                    // Validate before activating
                    StatutoryRuleSet rs = StatutoryRulesEngine.LoadVersion(conn, _selectedVersionId);
                    List<string> warnings = StatutoryRulesEngine.Validate(rs);
                    if (warnings.Count > 0)
                    {
                        string msg = "Validation warnings:\n\n";
                        foreach (string w in warnings) msg += "\u2022 " + w + "\n";
                        msg += "\nActivate anyway?";
                        if (MessageBox.Show(msg, "Warnings", MessageBoxButtons.YesNo, MessageBoxIcon.Warning)
                            != DialogResult.Yes)
                            return;
                    }

                    StatutoryRulesEngine.ActivateVersion(conn, _selectedVersionId);

                    DatabaseHelper.LogAudit("StatutoryRuleActivated", "StatutoryRuleVersions",
                        _selectedVersionId, null, null, _year, _month, null, null,
                        "Activated rule version #" + _selectedVersionId, AppSession.DisplayName);
                }
                LoadVersions();
                _lblVersionStatus.Text = "Version #" + _selectedVersionId + " activated.";
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message);
            }
        }

        private void ArchiveSelected()
        {
            if (_selectedVersionId < 0) { MessageBox.Show("Select a version first."); return; }
            try
            {
                using (SQLiteConnection conn = DatabaseHelper.GetConnection())
                    StatutoryRulesEngine.ArchiveVersion(conn, _selectedVersionId);
                LoadVersions();
                _lblVersionStatus.Text = "Version archived.";
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message);
            }
        }

        private void DoCarryForward()
        {
            try
            {
                using (SQLiteConnection conn = DatabaseHelper.GetConnection())
                {
                    int? newId = StatutoryRulesEngine.CarryForward(conn, _period);
                    if (!newId.HasValue)
                    {
                        MessageBox.Show("No active version found to carry forward.", "Info",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }

                    DatabaseHelper.LogAudit("StatutoryRuleCarryForward", "StatutoryRuleVersions",
                        newId.Value, null, null, _year, _month, null, null,
                        "Carried forward rules to " + _period, AppSession.DisplayName);
                }
                LoadVersions();
                _lblVersionStatus.Text = "Rules carried forward to " + _period + ".";
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message);
            }
        }

        // ════════════════════════════════════════════════════════════════
        //  SAVE RULES & TAX BANDS
        // ════════════════════════════════════════════════════════════════

        private void SaveRules()
        {
            if (_selectedVersionId < 0) return;
            DataTable dt = _gridRules.DataSource as DataTable;
            if (dt == null) return;

            try
            {
                using (SQLiteConnection conn = DatabaseHelper.GetConnection())
                {
                    foreach (DataRow row in dt.Rows)
                    {
                        int id = Convert.ToInt32(row["Id"]);
                        double val = Convert.ToDouble(row["RuleValue"]);
                        StatutoryRulesEngine.SaveRule(conn, id, val);
                    }
                }
                _lblVersionStatus.Text = "Rules saved successfully.";
                MessageBox.Show("Rules saved.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error saving rules: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SaveTaxBands()
        {
            if (_selectedVersionId < 0) return;
            DataTable dt = _gridBands.DataSource as DataTable;
            if (dt == null) return;

            try
            {
                using (SQLiteConnection conn = DatabaseHelper.GetConnection())
                {
                    foreach (DataRow row in dt.Rows)
                    {
                        int id = Convert.ToInt32(row["Id"]);
                        double lo = Convert.ToDouble(row["From (KES)"]);
                        double up = row["To (KES)"] != DBNull.Value ? Convert.ToDouble(row["To (KES)"]) : 0;
                        double rate = Convert.ToDouble(row["Rate"]);
                        string desc = row["Description"] != DBNull.Value ? row["Description"].ToString() : "";
                        bool enabled = row["Enabled"] != DBNull.Value && Convert.ToInt32(row["Enabled"]) == 1;
                        StatutoryRulesEngine.SaveTaxBand(conn, id, lo, up, rate, desc, enabled);
                    }
                }
                _lblVersionStatus.Text = "Tax bands saved.";
                MessageBox.Show("Tax bands saved.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error saving tax bands: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void AddTaxBand()
        {
            if (_selectedVersionId < 0) { MessageBox.Show("Select a version first."); return; }
            try
            {
                int nextOrder = 1;
                DataTable dt = _gridBands.DataSource as DataTable;
                if (dt != null && dt.Rows.Count > 0)
                    nextOrder = Convert.ToInt32(dt.Rows[dt.Rows.Count - 1]["Order"]) + 1;

                using (SQLiteConnection conn = DatabaseHelper.GetConnection())
                    StatutoryRulesEngine.AddTaxBand(conn, _selectedVersionId, nextOrder, 0, 0, 0, "New band");

                LoadTaxBandsForVersion(_selectedVersionId, true);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message);
            }
        }

        private void DeleteTaxBand()
        {
            if (_gridBands.SelectedRows.Count == 0) return;
            int bandId = Convert.ToInt32(_gridBands.SelectedRows[0].Cells["Id"].Value);
            try
            {
                using (SQLiteConnection conn = DatabaseHelper.GetConnection())
                    StatutoryRulesEngine.DeleteTaxBand(conn, bandId);
                LoadTaxBandsForVersion(_selectedVersionId, true);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message);
            }
        }

        // ════════════════════════════════════════════════════════════════
        //  CALCULATOR PREVIEW
        // ════════════════════════════════════════════════════════════════

        private void RunCalculation()
        {
            double basic = ParseInput(_txtBasic);
            double houseAllow = ParseInput(_txtHouseAllow);
            double otherAllow = ParseInput(_txtOtherAllow);
            double pension = ParseInput(_txtPension);
            double overtime = ParseInput(_txtOvertime);

            try
            {
                StatutoryRuleSet rs;
                using (SQLiteConnection conn = DatabaseHelper.GetConnection())
                {
                    if (_selectedVersionId > 0)
                        rs = StatutoryRulesEngine.LoadVersion(conn, _selectedVersionId);
                    else
                        rs = StatutoryRulesEngine.LoadForPeriod(conn, _year, _month);
                }

                // Use the unified PayrollComponentEngine preview
                PayrollResult pr = PayrollComponentEngine.PreviewCalculation(
                    basic, houseAllow, otherAllow, overtime, rs, null, null);

                double taxable = pr.Gross - pr.NSSF;

                // Earnings side
                _lblCalcGross.Text       = basic.ToString("N2");
                _lblCalcOT.Text          = overtime.ToString("N2");
                _lblCalcHouseAllow.Text  = houseAllow.ToString("N2");
                _lblCalcOtherAllow.Text  = otherAllow.ToString("N2");
                _lblCalcGrossTotal.Text  = pr.Gross.ToString("N2");

                // Deductions side
                _lblCalcNSSF.Text          = pr.NSSF.ToString("N2");
                _lblCalcNSSFEmployer.Text  = pr.EmployerNSSF.ToString("N2");
                _lblCalcSHIF.Text          = pr.SHIF.ToString("N2");
                _lblCalcHLevy.Text         = pr.HousingLevy.ToString("N2");
                _lblCalcTaxable.Text       = taxable.ToString("N2");
                _lblCalcPAYE.Text          = pr.PAYE.ToString("N2");
                _lblCalcTotalDed.Text      = pr.TotalDed.ToString("N2");
                _lblCalcEmployerCost.Text  = pr.EmployerCost.ToString("N2");
                _lblCalcNetPay.Text        = pr.NetSalary.ToString("N2");

                // Color-code net pay
                _lblCalcNetPay.ForeColor = pr.NetSalary >= 0 ? ClrGreen : Color.Red;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Calculation error: " + ex.Message, "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ════════════════════════════════════════════════════════════════
        //  UI HELPERS
        // ════════════════════════════════════════════════════════════════

        private Button MakeBtn(string text, int x, Color bg)
        {
            Button btn = new Button
            {
                Text = text,
                FlatStyle = FlatStyle.Flat,
                BackColor = bg, ForeColor = Color.White,
                Font = new Font("Tahoma", 8.5F, FontStyle.Bold),
                Size = new Size(100, 30),
                Location = new Point(x, 8),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        private void ApplyGrid(DataGridView g)
        {
            ConfigPage.ApplyGridStyle(g);
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            g.Font = new Font("Tahoma", 8.5F);
        }

        private TextBox AddInputField(Panel parent, string label, int x, int y, string defaultVal)
        {
            Label lbl = new Label
            {
                Text = label, Location = new Point(x, y + 3), AutoSize = true,
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(80, 40, 20)
            };
            TextBox txt = new TextBox
            {
                Text = defaultVal,
                Location = new Point(x + 120, y),
                Size = new Size(100, 22),
                Font = new Font("Tahoma", 9F),
                TextAlign = HorizontalAlignment.Right
            };
            parent.Controls.AddRange(new Control[] { lbl, txt });
            return txt;
        }

        private Label AddResultRow(Panel parent, string label, ref int y, bool isBold = false)
        {
            Label lbl = new Label
            {
                Text = label,
                Location = new Point(12, y),
                AutoSize = true,
                Font = new Font("Tahoma", isBold ? 11F : 9.5F, isBold ? FontStyle.Bold : FontStyle.Regular),
                ForeColor = isBold ? ClrDark : Color.FromArgb(80, 40, 20)
            };
            Label val = new Label
            {
                Text = "0.00",
                Location = new Point(220, y),
                AutoSize = true,
                Font = new Font("Tahoma", isBold ? 11F : 9.5F, FontStyle.Bold),
                ForeColor = isBold ? ClrDark : Color.FromArgb(40, 20, 5),
                TextAlign = ContentAlignment.MiddleRight
            };
            parent.Controls.AddRange(new Control[] { lbl, val });
            y += isBold ? 30 : 24;
            return val;
        }

        private void AddSeparator(Panel parent, ref int y)
        {
            Panel sep = new Panel
            {
                Location = new Point(12, y), Size = new Size(360, 1),
                BackColor = Color.FromArgb(220, 200, 185)
            };
            parent.Controls.Add(sep);
            y += 8;
        }

        private double ParseInput(TextBox txt)
        {
            double val;
            return double.TryParse(txt.Text.Replace(",", ""), out val) ? val : 0;
        }
    }
}

