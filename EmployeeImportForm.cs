using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace payroll
{
    // ════════════════════════════════════════════════════════════════════
    //  EMPLOYEE IMPORT FORM
    //  Single-window workflow: Export Template → Fill → Upload → Preview → Import
    //  Uses existing ConfigPage UI patterns and color scheme.
    // ════════════════════════════════════════════════════════════════════

    public class EmployeeImportForm : Form
    {
        private DataGridView _gridPreview;
        private Label _lblStatus;
        private Label _lblSummary;
        private Button _btnImport;
        private Panel _pnlSummary;

        private List<ImportRow> _parsedRows;

        private static readonly Color ClrDark     = Color.FromArgb(88, 24, 10);
        private static readonly Color ClrSelected = Color.FromArgb(140, 42, 18);
        private static readonly Color ClrBg       = Color.FromArgb(255, 247, 243);

        public bool ImportCompleted { get; private set; }

        public EmployeeImportForm()
        {
            Build();
        }

        // ================================================================
        //  BUILD UI
        // ================================================================
        private void Build()
        {
            Text            = "Import Employees";
            Size            = new Size(1050, 680);
            StartPosition   = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimumSize     = new Size(800, 500);
            BackColor       = Color.White;
            Font            = new Font("Tahoma", 9F);

            // ── Header ──────────────────────────────────────────
            Panel pnlHeader = new Panel
            {
                Dock = DockStyle.Top, Height = 70,
                BackColor = Color.FromArgb(252, 248, 244)
            };

            Label lblTitle = new Label
            {
                Text = "Import Employees from CSV",
                Font = new Font("Tahoma", 14F, FontStyle.Bold),
                ForeColor = ClrDark,
                Location = new Point(16, 10), AutoSize = true
            };
            pnlHeader.Controls.Add(lblTitle);

            Label lblDesc = new Label
            {
                Text = "Export the template \u2192 fill in employee data \u2192 upload \u2192 preview \u2192 import. " +
                       "One row creates both Person and Employee records.",
                Font = new Font("Tahoma", 8.5F),
                ForeColor = Color.FromArgb(100, 60, 40),
                Location = new Point(16, 38), AutoSize = true
            };
            pnlHeader.Controls.Add(lblDesc);

            Panel headerBorder = new Panel
            {
                Dock = DockStyle.Bottom, Height = 2,
                BackColor = ClrSelected
            };
            pnlHeader.Controls.Add(headerBorder);

            // ── Toolbar ─────────────────────────────────────────
            Panel pnlToolbar = new Panel
            {
                Dock = DockStyle.Top, Height = 52,
                BackColor = ClrBg, Padding = new Padding(8, 8, 8, 4)
            };

            // Step 1: Export Template
            Button btnTemplate = new Button
            {
                Text = "\u2B07 Export Template",
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(33, 115, 70),
                ForeColor = Color.White,
                Font = new Font("Tahoma", 9F, FontStyle.Bold),
                Size = new Size(150, 34),
                Location = new Point(8, 8),
                Cursor = Cursors.Hand
            };
            btnTemplate.FlatAppearance.BorderSize = 0;
            btnTemplate.Click += BtnTemplate_Click;
            pnlToolbar.Controls.Add(btnTemplate);

            // Step 2: Upload CSV
            Button btnUpload = new Button
            {
                Text = "\u2B06 Upload CSV",
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(43, 87, 151),
                ForeColor = Color.White,
                Font = new Font("Tahoma", 9F, FontStyle.Bold),
                Size = new Size(130, 34),
                Location = new Point(168, 8),
                Cursor = Cursors.Hand
            };
            btnUpload.FlatAppearance.BorderSize = 0;
            btnUpload.Click += BtnUpload_Click;
            pnlToolbar.Controls.Add(btnUpload);

            // Step 3: Import (disabled until preview is validated)
            _btnImport = new Button
            {
                Text = "\u2714 Import All Valid Rows",
                FlatStyle = FlatStyle.Flat,
                BackColor = ClrDark,
                ForeColor = Color.White,
                Font = new Font("Tahoma", 9F, FontStyle.Bold),
                Size = new Size(180, 34),
                Location = new Point(308, 8),
                Enabled = false,
                Cursor = Cursors.Hand
            };
            _btnImport.FlatAppearance.BorderSize = 0;
            _btnImport.Click += BtnImport_Click;
            pnlToolbar.Controls.Add(_btnImport);

            // Close button
            Button btnClose = new Button
            {
                Text = "Close",
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(120, 100, 90),
                ForeColor = Color.White,
                Font = new Font("Tahoma", 9F, FontStyle.Bold),
                Size = new Size(80, 34),
                Location = new Point(500, 8),
                Cursor = Cursors.Hand
            };
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.Click += delegate { Close(); };
            pnlToolbar.Controls.Add(btnClose);

            // Status label
            _lblStatus = new Label
            {
                Text = "Step 1: Export the CSV template and fill in employee data.",
                Font = new Font("Tahoma", 9F, FontStyle.Italic),
                ForeColor = Color.FromArgb(80, 50, 30),
                Location = new Point(592, 16), AutoSize = true
            };
            pnlToolbar.Controls.Add(_lblStatus);

            // ── Summary panel (bottom) ──────────────────────────
            _pnlSummary = new Panel
            {
                Dock = DockStyle.Bottom, Height = 75,
                BackColor = Color.FromArgb(245, 240, 235),
                Visible = false
            };

            _lblSummary = new Label
            {
                Dock = DockStyle.Fill,
                Font = new Font("Tahoma", 9.5F),
                ForeColor = Color.FromArgb(50, 30, 15),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(16, 0, 16, 0)
            };
            _pnlSummary.Controls.Add(_lblSummary);

            Panel summaryBorder = new Panel
            {
                Dock = DockStyle.Top, Height = 1,
                BackColor = Color.FromArgb(200, 180, 165)
            };
            _pnlSummary.Controls.Add(summaryBorder);

            // ── Preview grid ────────────────────────────────────
            _gridPreview = new DataGridView();
            ConfigPage.ApplyGridStyle(_gridPreview);
            _gridPreview.Font = new Font("Tahoma", 8.5F);
            _gridPreview.RowTemplate.Height = 26;

            // Dock order (reverse)
            Controls.Add(_gridPreview);
            Controls.Add(_pnlSummary);
            Controls.Add(pnlToolbar);
            Controls.Add(pnlHeader);

            CancelButton = btnClose;
        }

        // ================================================================
        //  STEP 1: EXPORT TEMPLATE
        // ================================================================
        private void BtnTemplate_Click(object sender, EventArgs e)
        {
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Filter = "CSV files (*.csv)|*.csv";
                dlg.FileName = "Employee_Import_Template.csv";
                dlg.Title = "Save Employee Import Template";

                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    try
                    {
                        string dir = Path.GetDirectoryName(dlg.FileName);

                        // Generate template + reference file
                        EmployeeImportService.GenerateTemplate(dlg.FileName);

                        // Also generate reference file alongside
                        string refPath = Path.Combine(dir, "Employee_Import_Reference.csv");
                        EmployeeImportService.GenerateTemplateWithReference(dir);

                        _lblStatus.Text = "Template exported. Fill in employee data and upload.";
                        _lblStatus.ForeColor = Color.FromArgb(33, 115, 70);

                        MessageBox.Show(
                            "Template saved to:\n" + dlg.FileName + "\n\n" +
                            "Reference file (valid departments, positions, banks) saved to:\n" + refPath + "\n\n" +
                            "Open the template in Excel, fill in employee data (one row per employee), " +
                            "then save as CSV and upload.",
                            "Template Exported",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Error exporting template:\n" + ex.Message,
                            "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        // ================================================================
        //  STEP 2: UPLOAD + VALIDATE + PREVIEW
        // ================================================================
        private void BtnUpload_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*";
                dlg.Title = "Upload Employee CSV File";

                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    _lblStatus.Text = "Parsing CSV...";
                    _lblStatus.ForeColor = Color.FromArgb(80, 50, 30);
                    Application.DoEvents();

                    // Parse
                    _parsedRows = EmployeeImportService.ParseCsv(dlg.FileName);

                    if (_parsedRows.Count == 0)
                    {
                        MessageBox.Show("No data rows found in the CSV file.\n\n" +
                            "Make sure the file has a header row and at least one data row.",
                            "Empty File", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        _lblStatus.Text = "No rows found. Check the file format.";
                        _lblStatus.ForeColor = Color.FromArgb(180, 60, 40);
                        return;
                    }

                    // Validate against DB
                    _lblStatus.Text = "Validating " + _parsedRows.Count + " row(s)...";
                    Application.DoEvents();

                    EmployeeImportService.ValidateAll(_parsedRows);

                    // Build preview
                    DataTable previewDt = EmployeeImportService.BuildPreviewTable(_parsedRows);
                    _gridPreview.DataSource = previewDt;

                    // Style columns
                    if (_gridPreview.Columns.Contains("#"))
                    {
                        _gridPreview.Columns["#"].Width = 35;
                        _gridPreview.Columns["#"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                    }
                    if (_gridPreview.Columns.Contains("Status"))
                    {
                        _gridPreview.Columns["Status"].Width = 90;
                        _gridPreview.Columns["Status"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                    }
                    if (_gridPreview.Columns.Contains("Details"))
                    {
                        _gridPreview.Columns["Details"].MinimumWidth = 200;
                    }

                    // Color-code rows by status
                    foreach (DataGridViewRow gridRow in _gridPreview.Rows)
                    {
                        string statusVal = gridRow.Cells["Status"].Value != null
                            ? gridRow.Cells["Status"].Value.ToString() : "";
                        if (statusVal.Contains("Error"))
                        {
                            gridRow.DefaultCellStyle.BackColor = Color.FromArgb(255, 235, 235);
                            gridRow.DefaultCellStyle.ForeColor = Color.FromArgb(180, 30, 30);
                        }
                        else if (statusVal.Contains("Update"))
                        {
                            gridRow.DefaultCellStyle.BackColor = Color.FromArgb(255, 248, 220);
                            gridRow.DefaultCellStyle.ForeColor = Color.FromArgb(120, 80, 10);
                        }
                        else if (statusVal.Contains("Create"))
                        {
                            gridRow.DefaultCellStyle.BackColor = Color.FromArgb(232, 245, 233);
                            gridRow.DefaultCellStyle.ForeColor = Color.FromArgb(30, 100, 40);
                        }
                    }

                    // Summary
                    int createCount = 0, updateCount = 0, errorCount = 0;
                    foreach (ImportRow r in _parsedRows)
                    {
                        switch (r.Status)
                        {
                            case ImportRowStatus.CreateNew:     createCount++; break;
                            case ImportRowStatus.UpdateExisting: updateCount++; break;
                            case ImportRowStatus.Error:         errorCount++;  break;
                        }
                    }

                    _pnlSummary.Visible = true;
                    _lblSummary.Text = string.Format(
                        "PREVIEW SUMMARY:   {0} total row(s)   |   " +
                        "\u2795 {1} new   |   \u270F {2} update   |   \u274C {3} error(s)\n" +
                        "Review the preview above. Click 'Import All Valid Rows' to commit changes.",
                        _parsedRows.Count, createCount, updateCount, errorCount);

                    _btnImport.Enabled = (createCount + updateCount) > 0;

                    _lblStatus.Text = "Preview ready. " + _parsedRows.Count + " row(s) parsed.";
                    _lblStatus.ForeColor = Color.FromArgb(33, 115, 70);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error processing CSV file:\n" + ex.Message,
                        "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    _lblStatus.Text = "Upload failed.";
                    _lblStatus.ForeColor = Color.FromArgb(180, 60, 40);
                }
            }
        }

        // ================================================================
        //  STEP 3: COMMIT IMPORT
        // ================================================================
        private void BtnImport_Click(object sender, EventArgs e)
        {
            if (_parsedRows == null || _parsedRows.Count == 0)
            {
                MessageBox.Show("No rows to import.", "Info",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // Count valid rows
            int validCount = 0;
            foreach (ImportRow r in _parsedRows)
                if (r.Status != ImportRowStatus.Error && r.Status != ImportRowStatus.Skipped)
                    validCount++;

            if (validCount == 0)
            {
                MessageBox.Show("No valid rows to import. Fix the errors and re-upload.",
                    "No Valid Rows", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // Confirmation
            DialogResult confirm = MessageBox.Show(
                "You are about to import " + validCount + " employee record(s).\n\n" +
                "This will create/update Person and Employee records in the database.\n\n" +
                "Continue?",
                "Confirm Import",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes) return;

            try
            {
                _lblStatus.Text = "Importing...";
                _lblStatus.ForeColor = Color.FromArgb(80, 50, 30);
                _btnImport.Enabled = false;
                Application.DoEvents();

                ImportBatchResult result = EmployeeImportService.CommitImport(_parsedRows);

                ImportCompleted = result.Created > 0 || result.Updated > 0;

                _lblSummary.Text = string.Format(
                    "IMPORT COMPLETE:   {0} created   |   {1} updated   |   {2} error(s)   |   {3} total",
                    result.Created, result.Updated, result.Errors, result.TotalRows);

                _lblStatus.Text = "Import complete!";
                _lblStatus.ForeColor = Color.FromArgb(33, 115, 70);

                // Show detailed result
                string details = "Import Results:\n" +
                    "\u2022 Created: " + result.Created + "\n" +
                    "\u2022 Updated: " + result.Updated + "\n" +
                    "\u2022 Errors: " + result.Errors + "\n\n";

                if (result.Messages.Count > 0)
                {
                    details += "Details:\n";
                    int maxShow = Math.Min(result.Messages.Count, 50);
                    for (int i = 0; i < maxShow; i++)
                        details += result.Messages[i] + "\n";
                    if (result.Messages.Count > maxShow)
                        details += "... and " + (result.Messages.Count - maxShow) + " more.\n";
                }

                MessageBox.Show(details, "Import Complete",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Import failed:\n" + ex.Message,
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                _lblStatus.Text = "Import failed!";
                _lblStatus.ForeColor = Color.FromArgb(180, 60, 40);
            }
        }
    }
}

