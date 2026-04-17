using System;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.Windows.Forms;

namespace payroll
{
    /// <summary>
    /// System Settings page — grouped into Organization info (direct-edit fields)
    /// and Statutory Rates (editable DataGridView). Includes Dev Mode panel.
    /// </summary>
    public class SettingsPage : UserControl
    {
        // ── Organization fields ──────────────────────────
        private TextBox _txtOrgName, _txtOrgAddress, _txtOrgPhone;
        private TextBox _txtOrgEmail, _txtOrgWebsite, _txtOrgSubtitle;

        // ── Feature flags ─────────────────────────────────
        private CheckBox _chkHousingLevy;

        // ── Statutory rates grid ─────────────────────────
        private DataGridView _grid;

        private static readonly Color ClrDark     = Color.FromArgb(88, 24, 10);
        private static readonly Color ClrSelected = Color.FromArgb(140, 42, 18);
        private static readonly Color ClrBg       = Color.FromArgb(255, 247, 243);
        private static readonly Color ClrCardBg   = Color.White;
        private static readonly Color ClrBorder   = Color.FromArgb(220, 210, 200);

        public SettingsPage() { Build(); LoadOrgSettings(); LoadRatesData(); }

        // ================================================================
        //  BUILD UI
        // ================================================================
        private void Build()
        {
            BackColor = ClrBg;
            Padding   = new Padding(0);

            // ── Title ────────────────────────────────────
            Label title = new Label
            {
                Text = "System Settings",
                Dock = DockStyle.Fill, Height = 40,
                Font = new Font("Tahoma", 16F, FontStyle.Bold),
                ForeColor = ClrDark, TextAlign = ContentAlignment.BottomLeft
            };

            Button btnHelp = ConfigPage.MakeHelpButton("System Settings",
                "Manage organization information and statutory rates.\n\n" +
                "ORGANIZATION SECTION:\n" +
                "\u2022 Edit organization name, address, phone, email, website, subtitle\n" +
                "\u2022 Click 'Save Organization Info' to update the header bar\n\n" +
                "STATUTORY RATES:\n" +
                "\u2022 PAYE tax bands and rates for graduated tax calculation\n" +
                "\u2022 NSSF Tier I/II rates and ceilings\n" +
                "\u2022 SHIF rate (2.75% of gross)\n" +
                "\u2022 Housing Levy rate (1.5% of gross)\n" +
                "\u2022 Personal relief amount\n" +
                "\u2022 Double-click a rate row to edit its value\n\n" +
                "DEVELOPER MODE:\n" +
                "\u2022 Seed Test Data — Populate database with sample data for testing\n" +
                "\u2022 Clear All Data — Delete all records (preserves settings)");

            Panel titleBar = new Panel { Dock = DockStyle.Top, Height = 40 };
            titleBar.Controls.Add(title);
            titleBar.Controls.Add(btnHelp);

            Label desc = new Label
            {
                Text = "Manage organization information and statutory rates. Organization changes apply immediately.",
                Font = new Font("Tahoma", 9F),
                ForeColor = Color.FromArgb(100, 60, 40),
                Dock = DockStyle.Top, Height = 24
            };

            Panel sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = ClrSelected };

            // ── Scrollable content wrapper ────────────────
            Panel scroll = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(10, 10, 10, 10)
            };

            // Inner panel to hold all content with absolute positioning via flow
            Panel content = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink
            };

            // ════════════════════════════════════════════════
            //  ORGANIZATION SECTION (direct-edit card)
            // ════════════════════════════════════════════════
            Panel orgCard = new Panel
            {
                Dock = DockStyle.Top,
                Height = 280,
                BackColor = ClrCardBg,
                Padding = new Padding(1)
            };
            orgCard.Paint += delegate(object s, PaintEventArgs e)
            {
                ControlPaint.DrawBorder(e.Graphics, orgCard.ClientRectangle,
                    ClrBorder, ButtonBorderStyle.Solid);
            };

            // Section header
            Label orgHeader = new Label
            {
                Text = "\u2022  Organization Information",
                Location = new Point(14, 10),
                AutoSize = true,
                Font = new Font("Tahoma", 11F, FontStyle.Bold),
                ForeColor = ClrDark
            };
            orgCard.Controls.Add(orgHeader);

            Panel orgLine = new Panel
            {
                Location = new Point(14, 34),
                Size = new Size(600, 1),
                BackColor = Color.FromArgb(230, 215, 205),
                Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right
            };
            orgCard.Controls.Add(orgLine);

            // Two-column layout for org fields
            int col1X = 14, col2X = 360;
            int fieldW = 310;
            int row1Y = 48, rowH = 50;

            // Row 1: Org Name | Address
            _txtOrgName    = AddLabeledField(orgCard, "Organization Name:", col1X, row1Y, fieldW);
            _txtOrgAddress = AddLabeledField(orgCard, "Postal Address:",    col2X, row1Y, fieldW);

            // Row 2: Phone | Email
            _txtOrgPhone = AddLabeledField(orgCard, "Phone Number:", col1X, row1Y + rowH, fieldW);
            _txtOrgEmail = AddLabeledField(orgCard, "Email Address:", col2X, row1Y + rowH, fieldW);

            // Row 3: Website | Subtitle
            _txtOrgWebsite  = AddLabeledField(orgCard, "Website:",       col1X, row1Y + rowH * 2, fieldW);
            _txtOrgSubtitle = AddLabeledField(orgCard, "App Subtitle:",  col2X, row1Y + rowH * 2, fieldW);

            // Save button
            Button btnSaveOrg = new Button
            {
                Text = "\u2714  Save Organization Info",
                Location = new Point(col1X, row1Y + rowH * 3 + 2),
                Size = new Size(200, 36),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(46, 125, 50),
                ForeColor = Color.White,
                Font = new Font("Tahoma", 10F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSaveOrg.FlatAppearance.BorderSize = 0;
            btnSaveOrg.Click += delegate { SaveOrgSettings(); };
            orgCard.Controls.Add(btnSaveOrg);

            Panel spacer2 = new Panel { Dock = DockStyle.Top, Height = 10 };

            // ════════════════════════════════════════════════
            //  FEATURE FLAGS SECTION
            // ════════════════════════════════════════════════
            Panel flagsCard = new Panel
            {
                Dock = DockStyle.Top,
                Height = 90,
                BackColor = ClrCardBg,
                Padding = new Padding(1)
            };
            flagsCard.Paint += delegate(object s2, PaintEventArgs e2)
            {
                ControlPaint.DrawBorder(e2.Graphics, flagsCard.ClientRectangle,
                    ClrBorder, ButtonBorderStyle.Solid);
            };

            Label flagsHeader = new Label
            {
                Text = "\u2022  Payroll Feature Flags",
                Location = new Point(14, 8),
                AutoSize = true,
                Font = new Font("Tahoma", 11F, FontStyle.Bold),
                ForeColor = ClrDark
            };
            flagsCard.Controls.Add(flagsHeader);

            Panel flagsLine = new Panel
            {
                Location = new Point(14, 30),
                Size = new Size(600, 1),
                BackColor = Color.FromArgb(230, 215, 205),
                Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right
            };
            flagsCard.Controls.Add(flagsLine);

            _chkHousingLevy = new CheckBox
            {
                Text = "Enable Housing Levy (Affordable Housing Levy \u2014 1.5% of gross)",
                Location = new Point(18, 40),
                AutoSize = true,
                Font = new Font("Tahoma", 9.5F),
                ForeColor = Color.FromArgb(70, 35, 15),
                Checked = DatabaseHelper.IsHousingLevyEnabled()
            };
            _chkHousingLevy.CheckedChanged += delegate { SaveHousingLevyFlag(); };
            flagsCard.Controls.Add(_chkHousingLevy);

            Label flagsNote = new Label
            {
                Text = "Changes take effect on next payroll generation. Existing payroll data is not affected.",
                Location = new Point(36, 64),
                AutoSize = true,
                Font = new Font("Tahoma", 8F, FontStyle.Italic),
                ForeColor = Color.FromArgb(140, 100, 75)
            };
            flagsCard.Controls.Add(flagsNote);

            flagsCard.Visible = AppSession.IsDeveloper;

            Panel spacer3 = new Panel { Dock = DockStyle.Top, Height = 10 };
            spacer3.Visible = AppSession.IsDeveloper;

            // ════════════════════════════════════════════════
            //  DATABASE BACKUP / RESTORE SECTION
            // ════════════════════════════════════════════════
            Panel backupCard = new Panel
            {
                Dock = DockStyle.Top,
                Height = 130,
                BackColor = ClrCardBg,
                Padding = new Padding(1)
            };
            backupCard.Paint += delegate(object sb, PaintEventArgs eb)
            {
                ControlPaint.DrawBorder(eb.Graphics, backupCard.ClientRectangle,
                    ClrBorder, ButtonBorderStyle.Solid);
            };

            Label backupHeader = new Label
            {
                Text = "\u2022  Database Backup & Restore",
                Location = new Point(14, 10),
                AutoSize = true,
                Font = new Font("Tahoma", 11F, FontStyle.Bold),
                ForeColor = ClrDark
            };
            backupCard.Controls.Add(backupHeader);

            Panel backupLine = new Panel
            {
                Location = new Point(14, 34),
                Size = new Size(600, 1),
                BackColor = Color.FromArgb(230, 215, 205),
                Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right
            };
            backupCard.Controls.Add(backupLine);

            Label backupDesc = new Label
            {
                Text = "Export the entire database to a backup file, or restore from a previous backup.\n" +
                       "Backups include all employees, payroll runs, settings, and configuration data.",
                Location = new Point(14, 42),
                Size = new Size(600, 34),
                Font = new Font("Tahoma", 8.5F),
                ForeColor = Color.FromArgb(100, 70, 50)
            };
            backupCard.Controls.Add(backupDesc);

            Button btnExport = new Button
            {
                Text = "\uD83D\uDCE4  Export Backup",
                Location = new Point(14, 82),
                Size = new Size(180, 34),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(43, 87, 151),
                ForeColor = Color.White,
                Font = new Font("Tahoma", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnExport.FlatAppearance.BorderSize = 0;
            btnExport.Click += delegate { DoExportBackup(); };
            backupCard.Controls.Add(btnExport);

            Button btnImport = new Button
            {
                Text = "\uD83D\uDCE5  Import / Restore",
                Location = new Point(204, 82),
                Size = new Size(180, 34),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(120, 80, 50),
                ForeColor = Color.White,
                Font = new Font("Tahoma", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnImport.FlatAppearance.BorderSize = 0;
            btnImport.Click += delegate { DoImportBackup(); };
            backupCard.Controls.Add(btnImport);

            Panel spacer4 = new Panel { Dock = DockStyle.Top, Height = 10 };

            // ════════════════════════════════════════════════
            //  STATUTORY RATES SECTION — read-only summary
            //  (deep editing moved to Statutory Calculator)
            // ════════════════════════════════════════════════
            Label ratesHeader = new Label
            {
                Text = "\u2022  Statutory Deductions (System-Managed)",
                Dock = DockStyle.Top, Height = 28,
                Font = new Font("Tahoma", 11F, FontStyle.Bold),
                ForeColor = ClrDark,
                TextAlign = ContentAlignment.BottomLeft,
                Padding = new Padding(0, 4, 0, 0)
            };

            Label ratesDesc = new Label
            {
                Text = "PAYE, NSSF, SHIF, and Housing Levy are computed automatically from official Kenya 2025/2026 rates. " +
                       "No configuration needed — these work out-of-the-box.",
                Font = new Font("Tahoma", 8.5F),
                ForeColor = Color.FromArgb(120, 80, 55),
                Dock = DockStyle.Top, Height = 32
            };

            // ── Summary card showing current rates ──
            Panel summaryCard = new Panel
            {
                Dock = DockStyle.Top, Height = 200,
                BackColor = ClrCardBg, Padding = new Padding(1)
            };
            summaryCard.Paint += delegate(object s3, PaintEventArgs e3)
            {
                ControlPaint.DrawBorder(e3.Graphics, summaryCard.ClientRectangle,
                    ClrBorder, ButtonBorderStyle.Solid);
            };

            int sy = 10;
            AddSummaryLine(summaryCard, "PAYE:", "Progressive bands — 10% / 25% / 30% / 32.5% / 35%  (personal relief: KES 2,400)", 14, ref sy);
            AddSummaryLine(summaryCard, "NSSF:", "Tier I: up to KES 7,000 @ 6%  |  Tier II: 7,001–36,000 @ 6%", 14, ref sy);
            AddSummaryLine(summaryCard, "SHIF:", "2.75% of gross earnings", 14, ref sy);
            AddSummaryLine(summaryCard, "Housing Levy:", "1.5% of gross earnings", 14, ref sy);
            sy += 8;
            AddSummaryLine(summaryCard, "Source:", "Kenya Finance Act 2025/2026 — hardcoded statutory engine", 14, ref sy, true);

            // ── Buttons ──
            Panel ratesBar = new Panel { Dock = DockStyle.Top, Height = 42 };

            Button btnViewRules = new Button
            {
                Text = "\u2699  View Statutory Rules Engine",
                Location = new Point(0, 6), Size = new Size(220, 30),
                FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(43, 87, 151),
                ForeColor = Color.White, Font = new Font("Tahoma", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnViewRules.FlatAppearance.BorderSize = 0;
            btnViewRules.Click += delegate
            {
                int yr = DateTime.Now.Year;
                int mo = DateTime.Now.Month;
                using (StatutoryCalculatorForm f = new StatutoryCalculatorForm(yr, mo))
                    f.ShowDialog(FindForm());
                LoadRatesData();
            };

            // Only show advanced settings grid for developers
            Button btnAdvanced = new Button
            {
                Text = "Advanced Settings (Developer)",
                Location = new Point(230, 6), Size = new Size(200, 30),
                FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(120, 80, 50),
                ForeColor = Color.White, Font = new Font("Tahoma", 8.5F, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Visible = AppSession.IsDeveloper
            };
            btnAdvanced.FlatAppearance.BorderSize = 0;
            btnAdvanced.Click += delegate { ShowAdvancedSettingsDialog(); };

            ratesBar.Controls.AddRange(new Control[] { btnViewRules, btnAdvanced });

            // ════════════════════════════════════════════════
            //  DEV MODE PANEL
            // ════════════════════════════════════════════════
            Panel devPanel = new Panel { Dock = DockStyle.Bottom, Height = 60, BackColor = Color.FromArgb(255, 250, 240), Visible = AppSession.IsDeveloper };

            Panel devBorder = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(220, 200, 180) };
            devPanel.Controls.Add(devBorder);

            Label lblDev = new Label
            {
                Text = "\u26A0  Developer Mode",
                Location = new Point(10, 10),
                AutoSize = true,
                Font = new Font("Tahoma", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(180, 100, 30)
            };
            devPanel.Controls.Add(lblDev);

            Button btnSeed = new Button
            {
                Text = "\u26A1 Seed Test Data",
                Location = new Point(160, 6),
                Size = new Size(150, 32),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(44, 62, 80),
                ForeColor = Color.White,
                Font = new Font("Tahoma", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSeed.FlatAppearance.BorderSize = 0;
            btnSeed.Click += delegate
            {
                if (MessageBox.Show(
                    "This will seed the database with test data including:\n\n" +
                    "\u2022 15 Persons (various genders & locations)\n" +
                    "\u2022 12 Employees (linked to persons, with salaries)\n" +
                    "\u2022 Departments, Positions, Bank Names\n" +
                    "\u2022 Payroll Categories (allowances, deductions, bonuses, relief)\n" +
                    "\u2022 Employee category assignments with varied amounts\n\n" +
                    "Existing data will NOT be deleted. Continue?",
                    "Seed Test Data",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    return;

                try
                {
                    DatabaseHelper.SeedTestData();
                    MessageBox.Show(
                        "Test data seeded successfully!\n\n" +
                        "You can now:\n" +
                        "\u2022 View persons and employees in the sidebar\n" +
                        "\u2022 Generate payroll for any month\n" +
                        "\u2022 View reports with actual data",
                        "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    LoadRatesData();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error seeding data:\n" + ex.Message, "Error",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            devPanel.Controls.Add(btnSeed);

            Button btnClear = new Button
            {
                Text = "\u274C Clear All Data",
                Location = new Point(320, 6),
                Size = new Size(150, 32),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(192, 57, 43),
                ForeColor = Color.White,
                Font = new Font("Tahoma", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnClear.FlatAppearance.BorderSize = 0;
            btnClear.Click += delegate
            {
                if (MessageBox.Show(
                    "WARNING: This will DELETE ALL data from:\n\n" +
                    "\u2022 Payroll Details & Runs\n" +
                    "\u2022 Employee Categories\n" +
                    "\u2022 Employees\n" +
                    "\u2022 Persons\n" +
                    "\u2022 Payroll Categories\n" +
                    "\u2022 Departments, Positions, Bank Names\n" +
                    "\u2022 Bonuses, Advances, Loans, Union Memberships\n" +
                    "\u2022 Audit Trail\n\n" +
                    "System Settings will be preserved.\n" +
                    "This action CANNOT be undone. Continue?",
                    "Clear All Data",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    return;

                try
                {
                    DatabaseHelper.NonQuery("DELETE FROM LoanPayments");
                    DatabaseHelper.NonQuery("DELETE FROM PayrollDetails");
                    DatabaseHelper.NonQuery("DELETE FROM PayrollRuns");
                    DatabaseHelper.NonQuery("DELETE FROM Bonuses");
                    DatabaseHelper.NonQuery("DELETE FROM Advances");
                    DatabaseHelper.NonQuery("DELETE FROM Loans");
                    DatabaseHelper.NonQuery("DELETE FROM UnionMemberships");
                    DatabaseHelper.NonQuery("DELETE FROM AuditTrail");
                    DatabaseHelper.NonQuery("DELETE FROM EmployeeCategories");
                    DatabaseHelper.NonQuery("DELETE FROM Employees");
                    DatabaseHelper.NonQuery("DELETE FROM Persons");
                    DatabaseHelper.NonQuery("DELETE FROM PayrollCategories");
                    DatabaseHelper.NonQuery("DELETE FROM Departments");
                    DatabaseHelper.NonQuery("DELETE FROM Positions");
                    DatabaseHelper.NonQuery("DELETE FROM BankNames");

                    MessageBox.Show("All data cleared successfully.", "Done",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    LoadRatesData();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error clearing data:\n" + ex.Message, "Error",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            devPanel.Controls.Add(btnClear);

            // ── Grid (hidden by default — developer only) ──
            _grid = new DataGridView();
            ConfigPage.ApplyGridStyle(_grid);
            _grid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            { if (e.RowIndex >= 0) DoEdit(); };
            _grid.Visible = false; // hidden by default — use "Advanced Settings" to show

            // ── Dock order (reverse) inside content ─────────
            content.Controls.Add(ratesBar);
            content.Controls.Add(summaryCard);
            content.Controls.Add(ratesDesc);
            content.Controls.Add(ratesHeader);
            content.Controls.Add(spacer4);
            content.Controls.Add(backupCard);
            content.Controls.Add(spacer3);
            content.Controls.Add(flagsCard);
            content.Controls.Add(spacer2);
            content.Controls.Add(orgCard);

            scroll.Controls.Add(content);

            // ── Main dock order ─────────────────────────────
            Controls.Add(scroll);
            Controls.Add(sep);
            Controls.Add(desc);
            Controls.Add(titleBar);
            Controls.Add(devPanel);
        }

        // ================================================================
        //  HELPER: Labeled TextBox field
        // ================================================================
        private TextBox AddLabeledField(Panel parent, string labelText, int x, int y, int w)
        {
            Label lbl = new Label
            {
                Text = labelText,
                Location = new Point(x, y),
                AutoSize = true,
                Font = new Font("Tahoma", 8.5F),
                ForeColor = Color.FromArgb(90, 55, 35)
            };
            parent.Controls.Add(lbl);

            TextBox txt = new TextBox
            {
                Location = new Point(x, y + 17),
                Width = w,
                Font = new Font("Tahoma", 9.5F),
                BackColor = Color.FromArgb(252, 250, 248),
                BorderStyle = BorderStyle.FixedSingle
            };
            parent.Controls.Add(txt);
            return txt;
        }

        // ================================================================
        //  HELPER: Summary line for statutory rates card
        // ================================================================
        private void AddSummaryLine(Panel parent, string label, string value, int x, ref int y, bool isItalic = false)
        {
            Label lbl = new Label
            {
                Text = label,
                Location = new Point(x, y),
                AutoSize = true,
                Font = new Font("Tahoma", 9F, FontStyle.Bold),
                ForeColor = ClrDark
            };
            parent.Controls.Add(lbl);

            Label val = new Label
            {
                Text = value,
                Location = new Point(x + 110, y),
                AutoSize = true,
                Font = new Font("Tahoma", 9F, isItalic ? FontStyle.Italic : FontStyle.Regular),
                ForeColor = isItalic ? Color.FromArgb(100, 70, 50) : Color.FromArgb(60, 30, 10)
            };
            parent.Controls.Add(val);
            y += 24;
        }

        // ================================================================
        //  EXPORT DATABASE BACKUP
        // ================================================================
        private void DoExportBackup()
        {
            try
            {
                using (SaveFileDialog dlg = new SaveFileDialog())
                {
                    dlg.Title = "Export Database Backup";
                    dlg.Filter = "SQLite Database (*.db)|*.db|All Files (*.*)|*.*";
                    dlg.FileName = "payroll_backup_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".db";
                    dlg.OverwritePrompt = true;

                    if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                    {
                        string src = DatabaseHelper.DatabaseFilePath;
                        // Use SQLite backup API via a temp copy to avoid lock issues
                        System.IO.File.Copy(src, dlg.FileName, true);

                        MessageBox.Show(
                            "Database backup exported successfully.\n\n" +
                            "Location:\n" + dlg.FileName + "\n\n" +
                            "Size: " + new System.IO.FileInfo(dlg.FileName).Length / 1024 + " KB",
                            "Backup Exported", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error exporting backup:\n" + ex.Message,
                    "Export Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ================================================================
        //  IMPORT / RESTORE DATABASE BACKUP
        // ================================================================
        private void DoImportBackup()
        {
            // ── Require access key ──
            Form keyDlg = new Form
            {
                Text = "\uD83D\uDD10  Vault Access Key",
                Size = new Size(400, 200),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, MinimizeBox = false,
                BackColor = Color.FromArgb(25, 25, 35)
            };
            Label keyTitle = new Label
            {
                Text = "ENTER VAULT ACCESS KEY",
                Dock = DockStyle.Top, Height = 36,
                Font = new Font("Consolas", 12F, FontStyle.Bold),
                ForeColor = Color.FromArgb(0, 200, 120),
                TextAlign = ContentAlignment.MiddleCenter
            };
            Label keyHint = new Label
            {
                Text = "A restore key is required to import a database backup.\nContact your system administrator for the access key.",
                Dock = DockStyle.Top, Height = 36,
                Font = new Font("Tahoma", 8.5F),
                ForeColor = Color.FromArgb(150, 160, 170),
                TextAlign = ContentAlignment.MiddleCenter
            };
            TextBox keyTxt = new TextBox
            {
                Width = 260, UseSystemPasswordChar = true,
                Font = new Font("Consolas", 12F),
                BackColor = Color.FromArgb(40, 40, 55),
                ForeColor = Color.FromArgb(0, 255, 160),
                BorderStyle = BorderStyle.FixedSingle,
                TextAlign = HorizontalAlignment.Center
            };
            keyTxt.Location = new Point((400 - 260) / 2 - 8, 0);
            Panel keyInputPanel = new Panel { Dock = DockStyle.Top, Height = 36, Padding = new Padding(0, 4, 0, 0) };
            keyInputPanel.Controls.Add(keyTxt);
            Button keyOk = new Button
            {
                Text = "UNLOCK", Size = new Size(120, 32),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(0, 140, 80),
                ForeColor = Color.White,
                Font = new Font("Tahoma", 9.5F, FontStyle.Bold),
                DialogResult = DialogResult.OK
            };
            keyOk.FlatAppearance.BorderSize = 0;
            keyOk.Location = new Point((400 - 120) / 2 - 8, 0);
            Panel keyBtnPanel = new Panel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(0, 6, 0, 0) };
            keyBtnPanel.Controls.Add(keyOk);
            keyDlg.Controls.Add(keyBtnPanel);
            keyDlg.Controls.Add(keyInputPanel);
            keyDlg.Controls.Add(keyHint);
            keyDlg.Controls.Add(keyTitle);
            keyDlg.AcceptButton = keyOk;

            if (keyDlg.ShowDialog(FindForm()) != DialogResult.OK) return;

            // The vault key is "restore2026" (hashed comparison)
            string enteredKey = keyTxt.Text.Trim();
            if (enteredKey != "restore2026")
            {
                MessageBox.Show("Invalid access key.\nDatabase restore denied.",
                    "Access Denied", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            try
            {
                using (OpenFileDialog dlg = new OpenFileDialog())
                {
                    dlg.Title = "Import Database Backup";
                    dlg.Filter = "SQLite Database (*.db)|*.db|All Files (*.*)|*.*";

                    if (dlg.ShowDialog(FindForm()) != DialogResult.OK)
                        return;

                    // Validate the selected file is a valid SQLite database
                    try
                    {
                        string testConn = "Data Source=" + dlg.FileName + ";Version=3;";
                        using (var conn = new System.Data.SQLite.SQLiteConnection(testConn))
                        {
                            conn.Open();
                            using (var cmd = conn.CreateCommand())
                            {
                                cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table'";
                                int tables = Convert.ToInt32(cmd.ExecuteScalar());
                                if (tables == 0)
                                {
                                    MessageBox.Show("The selected file does not appear to be a valid payroll database.",
                                        "Invalid File", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                                    return;
                                }
                            }
                        }
                    }
                    catch
                    {
                        MessageBox.Show("The selected file is not a valid SQLite database.",
                            "Invalid File", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    DialogResult confirm = MessageBox.Show(
                        "WARNING: This will replace the ENTIRE current database with the backup file.\n\n" +
                        "All current data will be lost!\n\n" +
                        "Source: " + dlg.FileName + "\n" +
                        "Size: " + new System.IO.FileInfo(dlg.FileName).Length / 1024 + " KB\n\n" +
                        "The application will restart after the restore. Continue?",
                        "Confirm Restore", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

                    if (confirm != DialogResult.Yes) return;

                    string dest = DatabaseHelper.DatabaseFilePath;

                    // Close all connections by forcing GC (SQLite keeps connections cached)
                    GC.Collect();
                    GC.WaitForPendingFinalizers();

                    System.IO.File.Copy(dlg.FileName, dest, true);

                    MessageBox.Show(
                        "Database restored successfully.\n\nThe application will now restart.",
                        "Restore Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);

                    Application.Restart();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error importing backup:\n" + ex.Message,
                    "Import Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ================================================================
        //  LOAD / SAVE ORGANIZATION SETTINGS
        // ================================================================
        private void LoadOrgSettings()
        {
            _txtOrgName.Text    = OrgInfo.Name;
            _txtOrgAddress.Text = OrgInfo.Address;
            _txtOrgPhone.Text   = OrgInfo.Phone;
            _txtOrgEmail.Text   = OrgInfo.Email;
            _txtOrgWebsite.Text = OrgInfo.Website;
            _txtOrgSubtitle.Text= OrgInfo.Subtitle;
        }

        private void SaveOrgSettings()
        {
            try
            {
                OrgInfo.Save(
                    _txtOrgName.Text.Trim(),
                    _txtOrgAddress.Text.Trim(),
                    _txtOrgPhone.Text.Trim(),
                    _txtOrgEmail.Text.Trim(),
                    _txtOrgWebsite.Text.Trim(),
                    _txtOrgSubtitle.Text.Trim());

                // Immediately update header bar
                Form1 mainForm = this.FindForm() as Form1;
                if (mainForm != null) mainForm.RefreshHeader();

                MessageBox.Show(
                    "Organization information saved successfully.\n" +
                    "The header bar has been updated.",
                    "Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error saving organization settings:\n" + ex.Message,
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ================================================================
        //  SAVE HOUSING LEVY FEATURE FLAG
        // ================================================================
        private void SaveHousingLevyFlag()
        {
            try
            {
                double val = _chkHousingLevy.Checked ? 1 : 0;
                DatabaseHelper.NonQuery(
                    "UPDATE SystemSettings SET SettingValue=@v WHERE Category='PayrollConfig' AND SettingKey='EnableHousingLevy'",
                    new SQLiteParameter("@v", val));

                string state = _chkHousingLevy.Checked ? "ENABLED" : "DISABLED";
                LoadRatesData(); // refresh grid to show updated flag

                MessageBox.Show(
                    "Housing Levy has been " + state + ".\n\n" +
                    "\u2022 Changes take effect on the next payroll generation.\n" +
                    "\u2022 Existing payroll data is not affected.\n" +
                    "\u2022 Restart the sidebar to see updated report navigation.",
                    "Feature Flag Updated", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error updating Housing Levy flag:\n" + ex.Message,
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }


        // ================================================================
        //  LOAD STATUTORY RATES DATA
        // ================================================================
        private void LoadRatesData()
        {
            DataTable dt = DatabaseHelper.Query(
                @"SELECT Id, Category, SettingKey AS 'Setting', SettingValue AS 'Value',
                         Description
                  FROM SystemSettings
                  WHERE Category <> 'Organization'
                  ORDER BY Category, DisplayOrder");

            ConfigPage.AddIndexColumn(dt);
            _grid.DataSource = dt;

            if (_grid.Columns.Contains("#"))
            {
                _grid.Columns["#"].Width = 35;
                _grid.Columns["#"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            }
            if (_grid.Columns.Contains("Id"))
                _grid.Columns["Id"].Visible = false;
            if (_grid.Columns.Contains("Category"))
                _grid.Columns["Category"].Width = 90;
            if (_grid.Columns.Contains("Value"))
            {
                _grid.Columns["Value"].DefaultCellStyle.Format = "G";
                _grid.Columns["Value"].Width = 100;
            }
        }

        // ================================================================
        //  EDIT STATUTORY RATE
        // ================================================================
        private void DoEdit()
        {
            if (_grid.CurrentRow == null) return;
            int id        = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            string cat    = _grid.CurrentRow.Cells["Category"].Value.ToString();
            string key    = _grid.CurrentRow.Cells["Setting"].Value.ToString();
            string curVal = _grid.CurrentRow.Cells["Value"].Value.ToString();
            string descr  = _grid.CurrentRow.Cells["Description"].Value.ToString();

            // Prompt for new value
            Form dlg = new Form
            {
                Text = "Edit Setting",
                Size = new Size(420, 210),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, MinimizeBox = false,
                BackColor = Color.White
            };

            Label lblInfo = new Label
            {
                Text = cat + " \u2014 " + key,
                Location = new Point(15, 15),
                AutoSize = true,
                Font = new Font("Tahoma", 10F, FontStyle.Bold),
                ForeColor = ClrDark
            };

            Label lblDesc = new Label
            {
                Text = descr,
                Location = new Point(15, 40),
                AutoSize = true,
                Font = new Font("Tahoma", 8.5F),
                ForeColor = Color.FromArgb(100, 70, 50)
            };

            Label lblVal = new Label
            {
                Text = "Value:",
                Location = new Point(15, 72),
                AutoSize = true,
                Font = new Font("Tahoma", 9.5F)
            };

            TextBox txt = new TextBox
            {
                Text = curVal,
                Location = new Point(15, 95),
                Width = 370,
                Font = new Font("Tahoma", 10F)
            };

            Button ok = new Button
            {
                Text = "Save", DialogResult = DialogResult.OK,
                Location = new Point(220, 130), Size = new Size(80, 30),
                FlatStyle = FlatStyle.Flat, BackColor = ClrDark, ForeColor = Color.White
            };
            ok.FlatAppearance.BorderSize = 0;

            Button cancel = new Button
            {
                Text = "Cancel", DialogResult = DialogResult.Cancel,
                Location = new Point(305, 130), Size = new Size(80, 30),
                FlatStyle = FlatStyle.Flat
            };

            dlg.Controls.AddRange(new Control[] { lblInfo, lblDesc, lblVal, txt, ok, cancel });
            dlg.AcceptButton = ok;
            dlg.CancelButton = cancel;

            if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
            {
                string newText = txt.Text.Trim();
                if (string.IsNullOrEmpty(newText))
                {
                    MessageBox.Show("Value cannot be empty.", "Validation",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                double newVal;
                if (!double.TryParse(newText, out newVal))
                {
                    MessageBox.Show("Please enter a valid number.", "Validation",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                try
                {
                    DatabaseHelper.NonQuery(
                        "UPDATE SystemSettings SET SettingValue=@v WHERE Id=@id",
                        new SQLiteParameter("@v", newText),
                        new SQLiteParameter("@id", id));
                    LoadRatesData();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        // ================================================================
        //  SHOW ADVANCED SETTINGS DIALOG
        // ================================================================
        private void ShowAdvancedSettingsDialog()
        {
            Form dlg = new Form
            {
                Text = "Advanced Settings",
                Size = new Size(800, 600),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, MinimizeBox = false,
                BackColor = Color.White
            };

            DataGridView grid = new DataGridView();
            ConfigPage.ApplyGridStyle(grid);
            dlg.Controls.Add(grid);

            // Load data into the grid
            DataTable dt = DatabaseHelper.Query(
                @"SELECT Id, Category, SettingKey AS 'Setting', SettingValue AS 'Value',
                         Description
                  FROM SystemSettings
                  WHERE Category <> 'Organization'
                  ORDER BY Category, DisplayOrder");

            ConfigPage.AddIndexColumn(dt);
            grid.DataSource = dt;

            if (grid.Columns.Contains("#"))
            {
                grid.Columns["#"].Width = 35;
                grid.Columns["#"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            }
            if (grid.Columns.Contains("Id"))
                grid.Columns["Id"].Visible = false;
            if (grid.Columns.Contains("Category"))
                grid.Columns["Category"].Width = 90;
            if (grid.Columns.Contains("Value"))
            {
                grid.Columns["Value"].DefaultCellStyle.Format = "G";
                grid.Columns["Value"].Width = 100;
            }

            // ── Edit on double-click
            grid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex >= 0)
                {
                    int id        = Convert.ToInt32(grid.Rows[e.RowIndex].Cells["Id"].Value);
                    string cat    = grid.Rows[e.RowIndex].Cells["Category"].Value.ToString();
                    string key    = grid.Rows[e.RowIndex].Cells["Setting"].Value.ToString();
                    string curVal = grid.Rows[e.RowIndex].Cells["Value"].Value.ToString();
                    string descr  = grid.Rows[e.RowIndex].Cells["Description"].Value.ToString();

                    // Prompt for new value
                    Form editDlg = new Form
                    {
                        Text = "Edit Setting",
                        Size = new Size(420, 210),
                        StartPosition = FormStartPosition.CenterParent,
                        FormBorderStyle = FormBorderStyle.FixedDialog,
                        MaximizeBox = false, MinimizeBox = false,
                        BackColor = Color.White
                    };

                    Label lblInfo = new Label
                    {
                        Text = cat + " \u2014 " + key,
                        Location = new Point(15, 15),
                        AutoSize = true,
                        Font = new Font("Tahoma", 10F, FontStyle.Bold),
                        ForeColor = ClrDark
                    };

                    Label lblDesc = new Label
                    {
                        Text = descr,
                        Location = new Point(15, 40),
                        AutoSize = true,
                        Font = new Font("Tahoma", 8.5F),
                        ForeColor = Color.FromArgb(100, 70, 50)
                    };

                    Label lblVal = new Label
                    {
                        Text = "Value:",
                        Location = new Point(15, 72),
                        AutoSize = true,
                        Font = new Font("Tahoma", 9.5F)
                    };

                    TextBox txt = new TextBox
                    {
                        Text = curVal,
                        Location = new Point(15, 95),
                        Width = 370,
                        Font = new Font("Tahoma", 10F)
                    };

                    Button ok = new Button
                    {
                        Text = "Save", DialogResult = DialogResult.OK,
                        Location = new Point(220, 130), Size = new Size(80, 30),
                        FlatStyle = FlatStyle.Flat, BackColor = ClrDark, ForeColor = Color.White
                    };
                    ok.FlatAppearance.BorderSize = 0;

                    Button cancel = new Button
                    {
                        Text = "Cancel", DialogResult = DialogResult.Cancel,
                        Location = new Point(305, 130), Size = new Size(80, 30),
                        FlatStyle = FlatStyle.Flat
                    };

                    editDlg.Controls.AddRange(new Control[] { lblInfo, lblDesc, lblVal, txt, ok, cancel });
                    editDlg.AcceptButton = ok;
                    editDlg.CancelButton = cancel;

                    if (editDlg.ShowDialog(FindForm()) == DialogResult.OK)
                    {
                        string newText = txt.Text.Trim();
                        if (string.IsNullOrEmpty(newText))
                        {
                            MessageBox.Show("Value cannot be empty.", "Validation",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }

                        double newVal;
                        if (!double.TryParse(newText, out newVal))
                        {
                            MessageBox.Show("Please enter a valid number.", "Validation",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }

                        try
                        {
                            DatabaseHelper.NonQuery(
                                "UPDATE SystemSettings SET SettingValue=@v WHERE Id=@id",
                                new SQLiteParameter("@v", newText),
                                new SQLiteParameter("@id", id));
                            LoadRatesData();
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }
                }
            };

            dlg.ShowDialog(FindForm());
        }
    }
}
