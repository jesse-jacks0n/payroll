using System;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace payroll
{
    /// <summary>
    /// Reusable configuration page for managing simple name-only lookup tables
    /// (Departments, Positions, Bank Names).
    /// </summary>
    public class ConfigPage : UserControl
    {
        private readonly string _table;
        private readonly string _label;
        private DataGridView _grid;

        private static readonly Color ClrDark     = Color.FromArgb(88, 24, 10);
        private static readonly Color ClrSelected = Color.FromArgb(140, 42, 18);
        private static readonly Color ClrBg       = Color.FromArgb(255, 247, 243);

        public ConfigPage(string tableName, string displayName)
        {
            _table = tableName;
            _label = displayName;
            Build();
            LoadData();
        }

        // ================================================================
        //  UI
        // ================================================================
        private void Build()
        {
            BackColor = ClrBg;
            Padding   = new Padding(10);

            // ── Title ──────────────────────────────────────
            Label title = new Label
            {
                Text      = _label,
                Font      = new Font("Tahoma", 16F, FontStyle.Bold),
                ForeColor = ClrDark,
                Dock      = DockStyle.Fill,
                Height    = 40,
                TextAlign = ContentAlignment.BottomLeft
            };

            Button btnHelp = ConfigPage.MakeHelpButton(_label,
                "Manage " + _label.ToLower() + " lookup values.\n\n" +
                "BUTTONS:\n" +
                "\u2022 Add — Create a new " + _label.ToLower() + " entry\n" +
                "\u2022 Edit — Rename the selected entry\n" +
                "\u2022 Delete — Remove the selected entry\n" +
                "\u2022 Excel — Export the list to Excel\n" +
                "\u2022 Print — Print preview of the list\n\n" +
                "These values are used as dropdown options throughout the system\n" +
                "(e.g. when creating employees or payroll categories).");

            Panel titleBar = new Panel { Dock = DockStyle.Top, Height = 40 };
            titleBar.Controls.Add(title);
            titleBar.Controls.Add(btnHelp);

            Label desc = new Label
            {
                Text      = "Manage " + _label.ToLower() + " used across the payroll system.",
                Font      = new Font("Tahoma", 9F),
                ForeColor = Color.FromArgb(100, 60, 40),
                Dock      = DockStyle.Top,
                Height    = 28
            };

            Panel sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = ClrSelected };

            // ── Toolbar ────────────────────────────────────
            Panel bar = new Panel { Dock = DockStyle.Top, Height = 42 };

            Button btnAdd = MakeToolbarButton("Add", IconPlus(), 0);
            btnAdd.Click += delegate { DoAdd(); };

            Button btnEdit = MakeToolbarButton("Edit", IconPencil(), 90);
            btnEdit.Click += delegate { DoEdit(); };

            Button btnDel = MakeToolbarButton("Delete", IconTrash(), 185);
            btnDel.BackColor = Color.FromArgb(180, 60, 40);
            btnDel.Click += delegate { DoDelete(); };

            Button btnExcel = MakeToolbarButton("Excel", IconExcel(), 290);
            btnExcel.Size = new Size(75, 30);
            btnExcel.BackColor = Color.FromArgb(33, 115, 70);
            btnExcel.Click += delegate
            {
                ExportExcel(_grid.DataSource as DataTable,
                    _label, "All " + _label,
                    _label.Replace(" ", "_") + ".xls", this);
            };

            Button btnPrint = MakeToolbarButton("Print", IconPrint(), 370);
            btnPrint.Size = new Size(75, 30);
            btnPrint.BackColor = Color.FromArgb(120, 60, 30);
            btnPrint.Click += delegate
            {
                OpenPrintPreview(_grid.DataSource as DataTable,
                    _label, "All " + _label, this);
            };

            bar.Controls.AddRange(new Control[] { btnAdd, btnEdit, btnDel, btnExcel, btnPrint });

            // ── Grid ───────────────────────────────────────
            _grid = new DataGridView();
            ApplyGridStyle(_grid);
            _grid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            { if (e.RowIndex >= 0) DoEdit(); };

            // ── Dock order ─────────────────────────────────
            Controls.Add(_grid);
            Controls.Add(bar);
            Controls.Add(sep);
            Controls.Add(desc);
            Controls.Add(titleBar);
        }

        // ================================================================
        //  DATA
        // ================================================================
        private void LoadData()
        {
            DataTable dt = DatabaseHelper.Query(
                "SELECT Id, Name FROM " + _table + " ORDER BY Name");
            AddIndexColumn(dt);
            _grid.DataSource = dt;

            if (_grid.Columns.Contains("#"))
            {
                _grid.Columns["#"].Width = 40;
                _grid.Columns["#"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            }
            if (_grid.Columns.Contains("Id"))
                _grid.Columns["Id"].Visible = false;
            if (_grid.Columns.Contains("Name"))
                _grid.Columns["Name"].HeaderText = _label;
        }

        private void DoAdd()
        {
            string val = Prompt("Add " + _label, "Enter name:", "");
            if (val == null) return;
            try
            {
                DatabaseHelper.NonQuery(
                    "INSERT INTO " + _table + " (Name) VALUES (@n)",
                    new SQLiteParameter("@n", val));
                LoadData();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void DoEdit()
        {
            if (_grid.CurrentRow == null) return;
            int id      = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            string cur  = _grid.CurrentRow.Cells["Name"].Value.ToString();
            string val  = Prompt("Edit " + _label, "Enter new name:", cur);
            if (val == null) return;
            try
            {
                DatabaseHelper.NonQuery(
                    "UPDATE " + _table + " SET Name=@n WHERE Id=@id",
                    new SQLiteParameter("@n", val),
                    new SQLiteParameter("@id", id));
                LoadData();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void DoDelete()
        {
            if (_grid.CurrentRow == null) return;
            int id     = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            string nm  = _grid.CurrentRow.Cells["Name"].Value.ToString();
            if (MessageBox.Show("Delete '" + nm + "'?", "Confirm",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            try
            {
                DatabaseHelper.NonQuery(
                    "DELETE FROM " + _table + " WHERE Id=@id",
                    new SQLiteParameter("@id", id));
                LoadData();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ================================================================
        //  HELPERS
        // ================================================================
        private static Button MakeBtn(string text, int x)
        {
            return MakeToolbarButton(text, null, x);
        }

        /// <summary>Creates a styled toolbar button with optional GDI+ icon.</summary>
        internal static Button MakeToolbarButton(string text, Bitmap icon, int x)
        {
            Button btn = new Button
            {
                Text      = text,
                FlatStyle = FlatStyle.Flat,
                BackColor = ClrDark,
                ForeColor = Color.White,
                Font      = new Font("Tahoma", 9F, FontStyle.Bold),
                Size      = new Size(85, 30),
                Location  = new Point(x, 6),
                Cursor    = Cursors.Hand,
                TextAlign = ContentAlignment.MiddleCenter,
                Padding   = new Padding(2, 0, 2, 0)
            };
            btn.FlatAppearance.BorderSize = 0;
            if (icon != null)
            {
                btn.Image = icon;
                btn.TextImageRelation = TextImageRelation.ImageBeforeText;
                btn.ImageAlign = ContentAlignment.MiddleCenter;
                btn.TextAlign = ContentAlignment.MiddleCenter;
                btn.Padding = new Padding(6, 0, 6, 0);
            }
            return btn;
        }

        // ── Toolbar icon bitmaps (GDI+, XP-safe, no external images) ──

        internal static Bitmap IconPlus()
        {
            Bitmap bmp = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(bmp))
            using (Pen p = new Pen(Color.White, 2f))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.DrawLine(p, 8, 3, 8, 13);
                g.DrawLine(p, 3, 8, 13, 8);
            }
            return bmp;
        }

        internal static Bitmap IconPencil()
        {
            Bitmap bmp = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (Pen p = new Pen(Color.White, 1.5f))
                {
                    g.DrawLine(p, 2, 14, 5, 11);
                    g.DrawLine(p, 5, 11, 13, 3);
                    g.DrawLine(p, 13, 3, 14, 2);
                }
                g.FillPolygon(new SolidBrush(Color.White),
                    new Point[] { new Point(2, 14), new Point(4, 11), new Point(5, 13) });
            }
            return bmp;
        }

        internal static Bitmap IconTrash()
        {
            Bitmap bmp = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(bmp))
            using (Pen p = new Pen(Color.White, 1.5f))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.DrawLine(p, 3, 4, 13, 4);
                g.DrawLine(p, 6, 1, 10, 1);
                g.DrawLine(p, 6, 1, 6, 4);
                g.DrawLine(p, 10, 1, 10, 4);
                g.DrawRectangle(p, 4, 4, 8, 10);
                g.DrawLine(p, 7, 6, 7, 12);
                g.DrawLine(p, 9, 6, 9, 12);
            }
            return bmp;
        }

        internal static Bitmap IconExport()
        {
            Bitmap bmp = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(bmp))
            using (Pen p = new Pen(Color.White, 1.5f))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.DrawRectangle(p, 1, 1, 10, 14);
                g.DrawLine(p, 4, 5, 8, 5);
                g.DrawLine(p, 4, 8, 8, 8);
                g.DrawLine(p, 12, 7, 15, 10);
                g.DrawLine(p, 12, 13, 15, 10);
                g.DrawLine(p, 9, 10, 15, 10);
            }
            return bmp;
        }

        /// <summary>Tag icon for Categories/deductions button.</summary>
        internal static Bitmap IconTag()
        {
            Bitmap bmp = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(bmp))
            using (Pen p = new Pen(Color.White, 1.5f))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                Point[] pts = { new Point(2, 2), new Point(9, 2), new Point(14, 8), new Point(8, 14), new Point(2, 8) };
                g.DrawPolygon(p, pts);
                g.FillEllipse(new SolidBrush(Color.White), 4, 4, 3, 3);
            }
            return bmp;
        }

        /// <summary>Excel icon (green-tinted grid).</summary>
        internal static Bitmap IconExcel()
        {
            Bitmap bmp = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(bmp))
            using (Pen p = new Pen(Color.White, 1.3f))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.DrawRectangle(p, 2, 1, 12, 14);
                g.DrawLine(p, 2, 5, 14, 5);
                g.DrawLine(p, 2, 9, 14, 9);
                g.DrawLine(p, 8, 1, 8, 15);
            }
            return bmp;
        }

        /// <summary>Word icon (document with lines).</summary>
        internal static Bitmap IconWord()
        {
            Bitmap bmp = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(bmp))
            using (Pen p = new Pen(Color.White, 1.3f))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.DrawRectangle(p, 2, 1, 12, 14);
                g.DrawLine(p, 5, 5, 12, 5);
                g.DrawLine(p, 5, 8, 12, 8);
                g.DrawLine(p, 5, 11, 10, 11);
            }
            return bmp;
        }

        /// <summary>Printer icon for Print/PDF.</summary>
        internal static Bitmap IconPrint()
        {
            Bitmap bmp = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(bmp))
            using (Pen p = new Pen(Color.White, 1.3f))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.DrawRectangle(p, 1, 5, 14, 7);
                g.DrawRectangle(p, 3, 1, 10, 5);
                g.DrawRectangle(p, 3, 10, 10, 5);
                g.FillEllipse(new SolidBrush(Color.White), 11, 7, 2, 2);
            }
            return bmp;
        }

        internal static Bitmap IconDoc()
        {
            Bitmap bmp = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(bmp))
            using (Pen p = new Pen(Color.White, 1.3f))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.DrawRectangle(p, 2, 1, 12, 14);
                g.DrawLine(p, 5, 5, 11, 5);
                g.DrawLine(p, 5, 8, 11, 8);
                g.DrawLine(p, 5, 11, 9, 11);
            }
            return bmp;
        }

        internal static void ApplyGridStyle(DataGridView g)
        {
            g.Dock                = DockStyle.Fill;
            g.BackgroundColor     = Color.White;
            g.BorderStyle         = BorderStyle.None;
            g.ReadOnly            = true;
            g.AllowUserToAddRows  = false;
            g.AllowUserToDeleteRows = false;
            g.SelectionMode       = DataGridViewSelectionMode.FullRowSelect;
            g.MultiSelect         = false;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            g.RowHeadersVisible   = false;
            g.Font                = new Font("Tahoma", 9.5F);
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersHeight = 32;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(248, 242, 238);
            g.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(80, 35, 15);
            g.ColumnHeadersDefaultCellStyle.Font      = new Font("Tahoma", 9.5F, FontStyle.Bold);
            g.DefaultCellStyle.BackColor              = Color.White;
            g.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(252, 248, 245);
            g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(230, 215, 205);
            g.DefaultCellStyle.SelectionForeColor = Color.FromArgb(60, 20, 5);
            g.GridColor           = Color.FromArgb(228, 212, 200);
            g.RowTemplate.Height  = 28;
            g.CellBorderStyle     = DataGridViewCellBorderStyle.SingleHorizontal;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        }

        /// <summary>
        /// Adds a "#" index column (1-based) to a DataTable as the first column.
        /// </summary>
        internal static void AddIndexColumn(DataTable dt)
        {
            dt.Columns.Add("#", typeof(int)).SetOrdinal(0);
            for (int i = 0; i < dt.Rows.Count; i++)
                dt.Rows[i]["#"] = i + 1;
        }

        /// <summary>
        /// Creates a copy of the DataTable with internal DB ID columns removed for clean exports.
        /// </summary>
        internal static DataTable PrepareForExport(DataTable dt)
        {
            if (dt == null) return null;
            DataTable clean = dt.Copy();
            string[] stripCols = { "Id", "EmployeeId", "PersonId", "PayrollRunId",
                                   "CategoryId", "DepartmentId", "PositionId", "BankNameId",
                                   "LoanId", "AdvanceId", "BonusId", "UnionId", "RecordId" };
            foreach (string col in stripCols)
            {
                if (clean.Columns.Contains(col))
                    clean.Columns.Remove(col);
            }

            // Strip Housing Levy columns when the feature flag is OFF
            if (!DatabaseHelper.IsHousingLevyEnabled())
            {
                string[] levyCols = { "H/Levy", "HousingLevy", "Housing Levy",
                                      "Annual H/Levy", "Employee Levy (1.5%)",
                                      "Employer Levy (1.5%)", "Total Contribution" };
                foreach (string col in levyCols)
                {
                    if (clean.Columns.Contains(col))
                        clean.Columns.Remove(col);
                }
            }

            return clean;
        }

        /// <summary>Exports a DataTable to CSV via SaveFileDialog.</summary>
        internal static void ExportCsv(DataTable dt, string defaultFileName, Control owner)
        {
            DataTable exportDt = PrepareForExport(dt);
            if (exportDt == null || exportDt.Rows.Count == 0)
            {
                MessageBox.Show("No data to export.", "Export",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Filter   = "CSV files (*.csv)|*.csv";
                dlg.FileName = defaultFileName;
                Form parent  = owner != null ? owner.FindForm() : null;
                if (dlg.ShowDialog(parent) == DialogResult.OK)
                {
                    try
                    {
                        StringBuilder sb = new StringBuilder();
                        for (int c = 0; c < exportDt.Columns.Count; c++)
                        {
                            if (c > 0) sb.Append(",");
                            sb.Append("\"" + exportDt.Columns[c].ColumnName + "\"");
                        }
                        sb.AppendLine();
                        foreach (DataRow row in exportDt.Rows)
                        {
                            for (int c = 0; c < exportDt.Columns.Count; c++)
                            {
                                if (c > 0) sb.Append(",");
                                string val = row[c] != null ? row[c].ToString() : "";
                                sb.Append("\"" + val.Replace("\"", "\"\"") + "\"");
                            }
                            sb.AppendLine();
                        }
                        File.WriteAllText(dlg.FileName, sb.ToString(), Encoding.UTF8);
                        MessageBox.Show("Exported " + exportDt.Rows.Count + " row(s) to:\r\n" + dlg.FileName,
                            "Export Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Export failed:\r\n" + ex.Message, "Error",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        /// <summary>Builds the HTML header with organization info and report metadata.</summary>
        internal static string GetReportHtmlHeader(string reportTitle, string period)
        {
            string orgName    = OrgInfo.Name;
            string orgAddress = OrgInfo.Address;
            string orgPhone   = OrgInfo.Phone;
            string orgEmail   = OrgInfo.Email;

            return string.Format(
                "<div style='text-align:center;font-family:Tahoma,Arial,sans-serif;margin-bottom:12px;'>" +
                "<h2 style='margin:0 0 2px 0;color:#58180A;font-size:16pt;'>{3}</h2>" +
                "<p style='margin:1px 0;font-size:8pt;color:#666;'>{4} &nbsp;|&nbsp; Tel: {5} &nbsp;|&nbsp; {6}</p>" +
                "<h3 style='margin:8px 0 2px 0;color:#333;font-size:13pt;'>{0}</h3>" +
                "<p style='margin:2px 0;font-size:9pt;color:#555;'>Period: {1} &nbsp;&nbsp;|&nbsp;&nbsp; Generated: {2}</p>" +
                "<hr style='border:none;border-top:2px solid #8E2614;margin-top:6px;'/>" +
                "</div>",
                reportTitle, period, DateTime.Now.ToString("dd MMM yyyy, hh:mm tt"),
                orgName, orgAddress, orgPhone, orgEmail);
        }

        /// <summary>Builds an HTML table string from a DataTable.</summary>
        private static string BuildHtmlTable(DataTable dt)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("<table cellspacing='0' cellpadding='5' style='border-collapse:collapse;width:100%;font-family:Tahoma,Arial,sans-serif;font-size:9pt;'>");
            sb.Append("<tr>");
            foreach (DataColumn col in dt.Columns)
                sb.AppendFormat("<th style='border:1px solid #ccc;background-color:#58180A;color:white;padding:5px 8px;text-align:left;'>{0}</th>", col.ColumnName);
            sb.AppendLine("</tr>");

            // Check if last row is a totals row
            bool hasTotals = dt.Rows.Count > 0 && dt.Columns.Count > 1
                && dt.Columns[1].DataType == typeof(string)
                && dt.Rows[dt.Rows.Count - 1][1] != DBNull.Value
                && dt.Rows[dt.Rows.Count - 1][1].ToString() == "TOTALS";

            for (int r = 0; r < dt.Rows.Count; r++)
            {
                bool isTotalRow = hasTotals && r == dt.Rows.Count - 1;
                string bgStyle = isTotalRow ? "background-color:#F5EDE8;font-weight:bold;"
                    : (r % 2 == 1) ? "background-color:#FDF8F5;" : "";
                string borderTop = isTotalRow ? "border-top:2px solid #58180A;" : "";
                sb.Append("<tr>");
                foreach (DataColumn col in dt.Columns)
                {
                    string val = dt.Rows[r][col] != null && dt.Rows[r][col] != DBNull.Value
                        ? dt.Rows[r][col].ToString() : "";
                    if (col.DataType == typeof(double) || col.DataType == typeof(decimal))
                        sb.AppendFormat("<td style='border:1px solid #ddd;padding:4px 8px;text-align:right;{0}{1}'>{2}</td>", bgStyle, borderTop, val);
                    else
                        sb.AppendFormat("<td style='border:1px solid #ddd;padding:4px 8px;{0}{1}'>{2}</td>", bgStyle, borderTop, val);
                }
                sb.AppendLine("</tr>");
            }
            sb.AppendLine("</table>");
            return sb.ToString();
        }

        /// <summary>Exports a DataTable to Excel (.xls HTML format) with report headings.</summary>
        internal static void ExportExcel(DataTable dt, string reportTitle, string period, string defaultFileName, Control owner)
        {
            DataTable exportDt = PrepareForExport(dt);
            if (exportDt == null || exportDt.Rows.Count == 0)
            {
                MessageBox.Show("No data to export.", "Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Filter = "Excel files (*.xls)|*.xls";
                dlg.FileName = defaultFileName;
                Form parent = owner != null ? owner.FindForm() : null;
                if (dlg.ShowDialog(parent) == DialogResult.OK)
                {
                    try
                    {
                        StringBuilder sb = new StringBuilder();
                        sb.AppendLine("<html xmlns:o='urn:schemas-microsoft-com:office:office' xmlns:x='urn:schemas-microsoft-com:office:excel'>");
                        sb.AppendLine("<head><meta charset='utf-8'/>");
                        sb.AppendLine("<style>td,th{font-family:Tahoma;font-size:10pt;}</style></head><body>");
                        sb.AppendLine(GetReportHtmlHeader(reportTitle, period));
                        sb.AppendLine(BuildHtmlTable(exportDt));
                        sb.AppendLine("<p style='font-size:8pt;color:#999;margin-top:10px;'>Rows: " + exportDt.Rows.Count + " &nbsp;|&nbsp; Payroll Management System &copy; " + DateTime.Now.Year + "</p>");
                        sb.AppendLine("</body></html>");
                        File.WriteAllText(dlg.FileName, sb.ToString(), Encoding.UTF8);
                        MessageBox.Show("Exported " + exportDt.Rows.Count + " row(s) to:\r\n" + dlg.FileName,
                            "Export Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Export failed:\r\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        /// <summary>Exports a DataTable to Word (.doc HTML format) with report headings.</summary>
        internal static void ExportWord(DataTable dt, string reportTitle, string period, string defaultFileName, Control owner)
        {
            DataTable exportDt = PrepareForExport(dt);
            if (exportDt == null || exportDt.Rows.Count == 0)
            {
                MessageBox.Show("No data to export.", "Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Filter = "Word documents (*.doc)|*.doc";
                dlg.FileName = defaultFileName;
                Form parent = owner != null ? owner.FindForm() : null;
                if (dlg.ShowDialog(parent) == DialogResult.OK)
                {
                    try
                    {
                        StringBuilder sb = new StringBuilder();
                        sb.AppendLine("<html xmlns:o='urn:schemas-microsoft-com:office:office' xmlns:w='urn:schemas-microsoft-com:office:word'>");
                        sb.AppendLine("<head><meta charset='utf-8'/>");
                        sb.AppendLine("<style>@page{size:landscape;margin:1cm;} td,th{font-family:Tahoma;font-size:9pt;}</style></head><body>");
                        sb.AppendLine(GetReportHtmlHeader(reportTitle, period));
                        sb.AppendLine(BuildHtmlTable(exportDt));
                        sb.AppendLine("<br/><p style='font-size:8pt;color:#999;'>Rows: " + exportDt.Rows.Count + " &nbsp;|&nbsp; Payroll Management System &copy; " + DateTime.Now.Year + "</p>");
                        sb.AppendLine("<p style='font-size:8pt;color:#999;'>This document was generated by the Payroll Management System on " + DateTime.Now.ToString("dd MMMM yyyy 'at' hh:mm tt") + ".</p>");
                        sb.AppendLine("</body></html>");
                        File.WriteAllText(dlg.FileName, sb.ToString(), Encoding.UTF8);
                        MessageBox.Show("Exported " + exportDt.Rows.Count + " row(s) to:\r\n" + dlg.FileName,
                            "Export Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Export failed:\r\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        /// <summary>Opens a print-ready HTML report in the default browser for printing to PDF.</summary>
        internal static void OpenPrintPreview(DataTable dt, string reportTitle, string period, Control owner)
        {
            DataTable exportDt = PrepareForExport(dt);
            if (exportDt == null || exportDt.Rows.Count == 0)
            {
                MessageBox.Show("No data to preview.", "Print", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'/>");
                sb.AppendLine("<title>" + reportTitle + "</title>");
                sb.AppendLine("<style>");
                sb.AppendLine("@media print { @page { size: landscape; margin: 1cm; } body { -webkit-print-color-adjust: exact; print-color-adjust: exact; } }");
                sb.AppendLine("body { font-family: Tahoma, Arial, sans-serif; margin: 15px; }");
                sb.AppendLine("table { border-collapse: collapse; width: 100%; font-size: 9pt; }");
                sb.AppendLine("th { background-color: #58180A; color: white; padding: 5px 8px; border: 1px solid #ccc; }");
                sb.AppendLine("td { padding: 4px 8px; border: 1px solid #ddd; }");
                sb.AppendLine("tr:nth-child(even) { background-color: #FDF8F5; }");
                sb.AppendLine(".footer { font-size: 8pt; color: #999; margin-top: 12px; }");
                sb.AppendLine("</style></head><body>");
                sb.AppendLine(GetReportHtmlHeader(reportTitle, period));
                sb.AppendLine(BuildHtmlTable(exportDt));
                sb.AppendLine("<p class='footer'>Rows: " + exportDt.Rows.Count + " | Payroll Management System &copy; " + DateTime.Now.Year + "</p>");
                sb.AppendLine("<script>window.print();</script>");
                sb.AppendLine("</body></html>");

                string tempPath = Path.Combine(Path.GetTempPath(), "payroll_report_" + DateTime.Now.ToString("yyyyMMddHHmmss") + ".html");
                File.WriteAllText(tempPath, sb.ToString(), Encoding.UTF8);
                System.Diagnostics.Process.Start(tempPath);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Print preview failed:\r\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>Generates and opens a single-employee payslip HTML for print/PDF.</summary>
        internal static void OpenSinglePayslip(DataGridView grid, string period, Control owner)
        {
            if (grid == null || grid.CurrentRow == null)
            {
                MessageBox.Show("Please select an employee row first.", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            DataGridViewRow row = grid.CurrentRow;
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'/><title>Payslip</title>");
                sb.AppendLine("<style>");
                sb.AppendLine("@media print { @page { size: A4 portrait; margin: 1.5cm; } body { -webkit-print-color-adjust: exact; print-color-adjust: exact; } }");
                sb.AppendLine("body { font-family: Tahoma, Arial, sans-serif; margin: 20px; max-width: 700px; margin: 20px auto; }");
                sb.AppendLine(".header { text-align: center; border-bottom: 3px solid #58180A; padding-bottom: 10px; margin-bottom: 15px; }");
                sb.AppendLine(".header h2 { margin: 0; color: #58180A; }");
                sb.AppendLine(".header p { margin: 2px 0; font-size: 9pt; color: #666; }");
                sb.AppendLine(".slip-title { text-align: center; font-size: 14pt; font-weight: bold; color: #333; margin: 10px 0; background: #FDF8F5; padding: 8px; border: 1px solid #ddd; }");
                sb.AppendLine(".info-table { width: 100%; margin: 10px 0; }");
                sb.AppendLine(".info-table td { padding: 3px 8px; font-size: 10pt; }");
                sb.AppendLine(".info-table .lbl { font-weight: bold; color: #58180A; width: 35%; }");
                sb.AppendLine("table.details { width: 100%; border-collapse: collapse; margin: 10px 0; font-size: 10pt; }");
                sb.AppendLine("table.details th { background: #58180A; color: white; padding: 6px 8px; text-align: left; }");
                sb.AppendLine("table.details td { padding: 5px 8px; border-bottom: 1px solid #ddd; }");
                sb.AppendLine("table.details .amt { text-align: right; }");
                sb.AppendLine(".section-hdr { background: #FDF8F5; font-weight: bold; color: #58180A; }");
                sb.AppendLine(".total-row { font-weight: bold; border-top: 2px solid #58180A; }");
                sb.AppendLine(".net-row { font-size: 12pt; font-weight: bold; color: #58180A; background: #FDF8F5; }");
                sb.AppendLine(".footer { text-align: center; margin-top: 20px; font-size: 8pt; color: #999; border-top: 1px solid #ddd; padding-top: 8px; }");
                sb.AppendLine("</style></head><body>");

                // Header
                string orgName2    = OrgInfo.Name;
                string orgAddress2 = OrgInfo.Address;
                string orgPhone2   = OrgInfo.Phone;
                string orgEmail2   = OrgInfo.Email;

                sb.AppendLine("<div class='header'>");
                sb.AppendLine("<h2>" + orgName2 + "</h2>");
                sb.AppendLine("<p>" + orgAddress2 + " &nbsp;|&nbsp; Tel: " + orgPhone2 + " &nbsp;|&nbsp; " + orgEmail2 + "</p>");
                sb.AppendLine("</div>");
                sb.AppendLine("<div class='slip-title'>PAYSLIP &mdash; " + period + "</div>");

                // Employee Info
                string empName = GetCellVal(row, "Employee");
                string staffNo = GetCellVal(row, "Staff No");
                sb.AppendLine("<table class='info-table'><tr><td class='lbl'>Employee Name:</td><td>" + empName + "</td><td class='lbl'>Staff No:</td><td>" + staffNo + "</td></tr></table>");

                // Earnings
                sb.AppendLine("<table class='details'>");
                sb.AppendLine("<tr><th colspan='2'>EARNINGS</th></tr>");
                AddPayslipRow(sb, "Basic Salary", GetCellVal(row, "Basic"));
                AddPayslipRow(sb, "Overtime", GetCellVal(row, "Overtime"));
                AddPayslipRow(sb, "House Allowance", GetCellVal(row, "H/Allow"));
                AddPayslipRow(sb, "Leave Allowance", GetCellVal(row, "L/Allow"));
                AddPayslipRow(sb, "Medical Allowance", GetCellVal(row, "Med Allow"));
                AddPayslipRow(sb, "Other Allowances", GetCellVal(row, "Other Allow"));
                sb.AppendLine("<tr class='total-row'><td>GROSS PAY</td><td class='amt'>" + GetCellVal(row, "Gross Pay", "Gross") + "</td></tr>");

                // Deductions
                sb.AppendLine("<tr><th colspan='2'>DEDUCTIONS</th></tr>");
                AddPayslipRow(sb, "NSSF", GetCellVal(row, "NSSF"));
                AddPayslipRow(sb, "PAYE", GetCellVal(row, "PAYE"));
                AddPayslipRow(sb, "SHIF", GetCellVal(row, "SHIF"));
                if (DatabaseHelper.IsHousingLevyEnabled())
                    AddPayslipRow(sb, "Housing Levy", GetCellVal(row, "H/Levy"));
                AddPayslipRow(sb, "Advance", GetCellVal(row, "Advance", "Adv"));
                AddPayslipRow(sb, "Electricity & Water", GetCellVal(row, "E&W"));
                AddPayslipRow(sb, "Loan", GetCellVal(row, "Loan"));
                AddPayslipRow(sb, "Staff Union", GetCellVal(row, "Staff Union"));
                AddPayslipRow(sb, "Other Deductions", GetCellVal(row, "Other Ded"));
                sb.AppendLine("<tr class='total-row'><td>TOTAL DEDUCTIONS</td><td class='amt'>" + GetCellVal(row, "Total Ded", "T Deds") + "</td></tr>");

                // Net
                sb.AppendLine("<tr class='net-row'><td>NET PAY</td><td class='amt'>" + GetCellVal(row, "Net Pay", "Net Salary") + "</td></tr>");
                sb.AppendLine("</table>");

                // Footer
                sb.AppendLine("<div class='footer'>");
                sb.AppendLine("<p>This is a computer-generated payslip. No signature required.</p>");
                sb.AppendLine("<p>Generated: " + DateTime.Now.ToString("dd MMMM yyyy 'at' hh:mm tt") + " &nbsp;|&nbsp; Payroll Management System &copy; " + DateTime.Now.Year + "</p>");
                sb.AppendLine("</div>");

                sb.AppendLine("<script>window.print();</script></body></html>");

                string tempPath = Path.Combine(Path.GetTempPath(), "payslip_" + empName.Replace(" ", "_") + "_" + DateTime.Now.ToString("yyyyMMddHHmmss") + ".html");
                File.WriteAllText(tempPath, sb.ToString(), Encoding.UTF8);
                System.Diagnostics.Process.Start(tempPath);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Payslip generation failed:\r\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static void AddPayslipRow(StringBuilder sb, string label, string amount)
        {
            if (string.IsNullOrEmpty(amount) || amount == "0" || amount == "0.00") return;
            sb.AppendLine("<tr><td>" + label + "</td><td class='amt'>" + amount + "</td></tr>");
        }

        /// <summary>Opens a batch print of individual payslips for every row in the grid.</summary>
        internal static void OpenBatchPayslips(DataGridView grid, string period, Control owner)
        {
            if (grid == null || grid.Rows.Count == 0)
            {
                MessageBox.Show("No payslip data to print.", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'/><title>All Payslips - " + period + "</title>");
                sb.AppendLine("<style>");
                sb.AppendLine("@media print { @page { size: A4 portrait; margin: 1.5cm; } .page-break { page-break-after: always; } body { -webkit-print-color-adjust: exact; print-color-adjust: exact; } }");
                sb.AppendLine("body { font-family: Tahoma, Arial, sans-serif; margin: 0; }");
                sb.AppendLine(".slip { max-width: 700px; margin: 20px auto; padding: 20px; }");
                sb.AppendLine(".header { text-align: center; border-bottom: 3px solid #58180A; padding-bottom: 10px; margin-bottom: 15px; }");
                sb.AppendLine(".header h2 { margin: 0; color: #58180A; }");
                sb.AppendLine(".header p { margin: 2px 0; font-size: 9pt; color: #666; }");
                sb.AppendLine(".slip-title { text-align: center; font-size: 14pt; font-weight: bold; color: #333; margin: 10px 0; background: #FDF8F5; padding: 8px; border: 1px solid #ddd; }");
                sb.AppendLine(".info-table { width: 100%; margin: 10px 0; }");
                sb.AppendLine(".info-table td { padding: 3px 8px; font-size: 10pt; }");
                sb.AppendLine(".info-table .lbl { font-weight: bold; color: #58180A; width: 35%; }");
                sb.AppendLine("table.details { width: 100%; border-collapse: collapse; margin: 10px 0; font-size: 10pt; }");
                sb.AppendLine("table.details th { background: #58180A; color: white; padding: 6px 8px; text-align: left; }");
                sb.AppendLine("table.details td { padding: 5px 8px; border-bottom: 1px solid #ddd; }");
                sb.AppendLine("table.details .amt { text-align: right; }");
                sb.AppendLine(".total-row { font-weight: bold; border-top: 2px solid #58180A; }");
                sb.AppendLine(".net-row { font-size: 12pt; font-weight: bold; color: #58180A; background: #FDF8F5; }");
                sb.AppendLine(".footer { text-align: center; margin-top: 20px; font-size: 8pt; color: #999; border-top: 1px solid #ddd; padding-top: 8px; }");
                sb.AppendLine("</style></head><body>");

                string batchOrgName    = OrgInfo.Name;
                string batchOrgAddr    = OrgInfo.Address;
                string batchOrgPhone   = OrgInfo.Phone;
                string batchOrgEmail   = OrgInfo.Email;

                for (int i = 0; i < grid.Rows.Count; i++)
                {
                    DataGridViewRow row = grid.Rows[i];
                    string empName = GetCellVal(row, "Employee");
                    string staffNo = GetCellVal(row, "Staff No");

                    sb.AppendLine("<div class='slip" + (i < grid.Rows.Count - 1 ? " page-break" : "") + "'>");
                    sb.AppendLine("<div class='header'><h2>" + batchOrgName + "</h2>");
                    sb.AppendLine("<p>" + batchOrgAddr + " &nbsp;|&nbsp; Tel: " + batchOrgPhone + " &nbsp;|&nbsp; " + batchOrgEmail + "</p></div>");
                    sb.AppendLine("<div class='slip-title'>PAYSLIP &mdash; " + period + "</div>");
                    sb.AppendLine("<table class='info-table'><tr><td class='lbl'>Employee Name:</td><td>" + empName + "</td><td class='lbl'>Staff No:</td><td>" + staffNo + "</td></tr></table>");

                    sb.AppendLine("<table class='details'>");
                    sb.AppendLine("<tr><th colspan='2'>EARNINGS</th></tr>");
                    AddPayslipRow(sb, "Basic Salary", GetCellVal(row, "Basic"));
                    AddPayslipRow(sb, "Overtime", GetCellVal(row, "Overtime"));
                    AddPayslipRow(sb, "House Allowance", GetCellVal(row, "H/Allow"));
                    AddPayslipRow(sb, "Leave Allowance", GetCellVal(row, "L/Allow"));
                    AddPayslipRow(sb, "Medical Allowance", GetCellVal(row, "Med Allow"));
                    AddPayslipRow(sb, "Other Allowances", GetCellVal(row, "Other Allow"));
                    sb.AppendLine("<tr class='total-row'><td>GROSS PAY</td><td class='amt'>" + GetCellVal(row, "Gross Pay", "Gross") + "</td></tr>");

                    sb.AppendLine("<tr><th colspan='2'>DEDUCTIONS</th></tr>");
                    AddPayslipRow(sb, "NSSF", GetCellVal(row, "NSSF"));
                    AddPayslipRow(sb, "PAYE", GetCellVal(row, "PAYE"));
                    AddPayslipRow(sb, "SHIF", GetCellVal(row, "SHIF"));
                    if (DatabaseHelper.IsHousingLevyEnabled())
                        AddPayslipRow(sb, "Housing Levy", GetCellVal(row, "H/Levy"));
                    AddPayslipRow(sb, "Advance", GetCellVal(row, "Advance", "Adv"));
                    AddPayslipRow(sb, "Electricity & Water", GetCellVal(row, "E&W"));
                    AddPayslipRow(sb, "Loan", GetCellVal(row, "Loan"));
                    AddPayslipRow(sb, "Staff Union", GetCellVal(row, "Staff Union"));
                    AddPayslipRow(sb, "Other Deductions", GetCellVal(row, "Other Ded"));
                    sb.AppendLine("<tr class='total-row'><td>TOTAL DEDUCTIONS</td><td class='amt'>" + GetCellVal(row, "Total Ded", "T Deds") + "</td></tr>");
                    sb.AppendLine("<tr class='net-row'><td>NET PAY</td><td class='amt'>" + GetCellVal(row, "Net Pay", "Net Salary") + "</td></tr>");
                    sb.AppendLine("</table>");

                    sb.AppendLine("<div class='footer'><p>This is a computer-generated payslip. No signature required.</p>");
                    sb.AppendLine("<p>Generated: " + DateTime.Now.ToString("dd MMMM yyyy 'at' hh:mm tt") + "</p></div>");
                    sb.AppendLine("</div>");
                }

                sb.AppendLine("<script>window.print();</script></body></html>");

                string tempPath = Path.Combine(Path.GetTempPath(), "payslips_all_" + DateTime.Now.ToString("yyyyMMddHHmmss") + ".html");
                File.WriteAllText(tempPath, sb.ToString(), Encoding.UTF8);
                System.Diagnostics.Process.Start(tempPath);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Batch payslip generation failed:\r\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>Adds a totals row to a DataTable for numeric columns.</summary>
        internal static void AddTotalsRow(DataTable dt)
        {
            if (dt == null || dt.Rows.Count == 0) return;

            DataRow totals = dt.NewRow();
            bool hasTotal = false;

            foreach (DataColumn col in dt.Columns)
            {
                if (col.DataType == typeof(double) || col.DataType == typeof(decimal))
                {
                    double sum = 0;
                    foreach (DataRow row in dt.Rows)
                    {
                        if (row[col] != DBNull.Value)
                            sum += Convert.ToDouble(row[col]);
                    }
                    totals[col] = sum;
                    hasTotal = true;
                }
                else if (col.Ordinal == 0)
                {
                    // First non-numeric column: put "TOTALS"
                    if (col.DataType == typeof(int))
                        totals[col] = DBNull.Value;
                    else
                        totals[col] = "TOTALS";
                }
            }

            if (hasTotal)
            {
                // If first column (#) is int and second is string, put "TOTALS" in second col
                if (dt.Columns.Count > 1 && dt.Columns[0].DataType == typeof(int) && dt.Columns[1].DataType == typeof(string))
                    totals[1] = "TOTALS";

                dt.Rows.Add(totals);
            }
        }

        private static string GetCellVal(DataGridViewRow row, string colName, string altColName = null)
        {
            if (row.DataGridView.Columns.Contains(colName))
            {
                object v = row.Cells[colName].Value;
                return v != null && v != DBNull.Value ? v.ToString() : "";
            }
            if (altColName != null && row.DataGridView.Columns.Contains(altColName))
            {
                object v = row.Cells[altColName].Value;
                return v != null && v != DBNull.Value ? v.ToString() : "";
            }
            return "";
        }

        private string Prompt(string title, string prompt, string defaultVal)
        {
            Form dlg = new Form
            {
                Text            = title,
                Size            = new Size(400, 180),
                StartPosition   = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox     = false,
                MinimizeBox     = false,
                BackColor       = Color.White
            };

            Label lbl = new Label
            {
                Text     = prompt,
                Location = new Point(15, 20),
                AutoSize = true,
                Font     = new Font("Tahoma", 9.5F)
            };

            TextBox txt = new TextBox
            {
                Text     = defaultVal,
                Location = new Point(15, 48),
                Width    = 350,
                Font     = new Font("Tahoma", 10F)
            };

            Button ok = new Button
            {
                Text         = "Save",
                DialogResult = DialogResult.OK,
                Location     = new Point(200, 90),
                Size         = new Size(80, 30),
                FlatStyle    = FlatStyle.Flat,
                BackColor    = ClrDark,
                ForeColor    = Color.White
            };
            ok.FlatAppearance.BorderSize = 0;

            Button cancel = new Button
            {
                Text         = "Cancel",
                DialogResult = DialogResult.Cancel,
                Location     = new Point(285, 90),
                Size         = new Size(80, 30),
                FlatStyle    = FlatStyle.Flat
            };

            dlg.Controls.AddRange(new Control[] { lbl, txt, ok, cancel });
            dlg.AcceptButton = ok;
            dlg.CancelButton = cancel;

            if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
            {
                string v = txt.Text.Trim();
                if (v.Length == 0)
                {
                    MessageBox.Show("Name cannot be empty.", "Validation",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return null;
                }
                return v;
            }
            return null;
        }

        // ================================================================
        //  HELP BUTTON — reusable "?" button with contextual help popup
        // ================================================================
        /// <summary>Creates a small "?" help button (Dock=Right) that shows a help dialog.</summary>
        public static Button MakeHelpButton(string pageTitle, string helpText)
        {
            Button btn = new Button
            {
                Text = "?",
                Dock = DockStyle.Right,
                Width = 36,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(88, 24, 10),
                ForeColor = Color.White,
                Font = new Font("Tahoma", 12F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.Click += delegate
            {
                ShowHelp(pageTitle, helpText, btn.FindForm());
            };
            return btn;
        }

        /// <summary>Shows a modal help dialog with page info, styled with rich formatting.</summary>
        public static void ShowHelp(string title, string body, IWin32Window owner)
        {
            Form dlg = new Form
            {
                Text = "Help \u2014 " + title,
                Size = new Size(560, 480),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.Sizable,
                MinimumSize = new Size(420, 320),
                MaximizeBox = false, MinimizeBox = false,
                BackColor = Color.White
            };

            // ── Header bar ──
            Panel hdrBar = new Panel
            {
                Dock = DockStyle.Top, Height = 44,
                BackColor = Color.FromArgb(88, 24, 10)
            };
            Label hdr = new Label
            {
                Text = "\u2753  " + title,
                Dock = DockStyle.Fill,
                Font = new Font("Tahoma", 13F, FontStyle.Bold),
                ForeColor = Color.White,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(12, 0, 0, 0)
            };
            hdrBar.Controls.Add(hdr);

            // ── Rich text body ──
            RichTextBox rtb = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = Color.FromArgb(255, 252, 248),
                Font = new Font("Tahoma", 9.5F),
                Padding = new Padding(10)
            };
            rtb.ContentsResized += delegate { }; // prevent flicker

            // Build formatted content
            FormatHelpContent(rtb, body);

            // ── Bottom bar ──
            Panel btmBar = new Panel
            {
                Dock = DockStyle.Bottom, Height = 46,
                BackColor = Color.FromArgb(248, 244, 240)
            };
            Panel btmSep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(220, 200, 180) };
            Button ok = new Button
            {
                Text = "Close",
                DialogResult = DialogResult.OK,
                Size = new Size(90, 32),
                Location = new Point(10, 7),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(88, 24, 10),
                ForeColor = Color.White,
                Font = new Font("Tahoma", 9.5F, FontStyle.Bold)
            };
            ok.FlatAppearance.BorderSize = 0;
            btmBar.Controls.Add(ok);
            btmBar.Controls.Add(btmSep);

            dlg.Controls.Add(rtb);
            dlg.Controls.Add(hdrBar);
            dlg.Controls.Add(btmBar);
            dlg.AcceptButton = ok;
            dlg.ShowDialog(owner);
        }

        /// <summary>
        /// Parses plain help text and applies rich formatting:
        /// headings (lines ending with ':' or ALL CAPS), bullets, and body text.
        /// </summary>
        private static void FormatHelpContent(RichTextBox rtb, string body)
        {
            rtb.Clear();

            Color clrHeading = Color.FromArgb(88, 24, 10);
            Color clrBody    = Color.FromArgb(50, 30, 15);
            Color clrBullet  = Color.FromArgb(60, 40, 20);
            Color clrAccent  = Color.FromArgb(140, 42, 18);

            Font fntHeading  = new Font("Tahoma", 10.5F, FontStyle.Bold);
            Font fntBody     = new Font("Tahoma", 9.5F);
            Font fntBullet   = new Font("Tahoma", 9.5F);
            Font fntBulletB  = new Font("Tahoma", 9.5F, FontStyle.Bold);

            string[] lines = body.Split('\n');

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].TrimEnd('\r');

                // Skip fully empty lines — add a small spacer
                if (string.IsNullOrEmpty(line.Trim()))
                {
                    AppendRtb(rtb, "\n", fntBody, clrBody);
                    continue;
                }

                string trimmed = line.Trim();

                // ── Heading: ALL CAPS line ending with ':' (e.g. "BUTTONS:", "HOW IT WORKS:") ──
                bool isHeading = false;
                if (trimmed.EndsWith(":") && trimmed.Length > 1)
                {
                    string test = trimmed.TrimEnd(':').Trim();
                    if (test.Length > 0 && test == test.ToUpper() && test.Length <= 60)
                        isHeading = true;
                }

                if (isHeading)
                {
                    if (rtb.TextLength > 0) AppendRtb(rtb, "\n", fntBody, clrBody);
                    AppendRtb(rtb, "  " + trimmed + "\n", fntHeading, clrHeading);
                    // Draw a subtle underline via a row of dashes
                    AppendRtb(rtb, "  " + new string('\u2500', Math.Min(trimmed.Length + 4, 40)) + "\n", fntBody, Color.FromArgb(200, 180, 160));
                    continue;
                }

                // ── Bullet line: starts with • or - ──
                if (trimmed.StartsWith("\u2022") || (trimmed.StartsWith("- ") && trimmed.Length > 2))
                {
                    string bulletText = trimmed;
                    if (trimmed.StartsWith("- "))
                        bulletText = "\u2022 " + trimmed.Substring(2);

                    // If bullet has a bold prefix like "• Generate Payroll — description"
                    int dashIdx = bulletText.IndexOf(" \u2014 ");
                    if (dashIdx < 0) dashIdx = bulletText.IndexOf(" — ");
                    if (dashIdx < 0) dashIdx = bulletText.IndexOf(" - ", 3);

                    if (dashIdx > 0)
                    {
                        string boldPart = bulletText.Substring(0, dashIdx);
                        string restPart = bulletText.Substring(dashIdx);
                        AppendRtb(rtb, "    " + boldPart, fntBulletB, clrAccent);
                        AppendRtb(rtb, restPart + "\n", fntBullet, clrBullet);
                    }
                    else
                    {
                        AppendRtb(rtb, "    " + bulletText + "\n", fntBullet, clrBullet);
                    }
                    continue;
                }

                // ── Regular paragraph text ──
                AppendRtb(rtb, "  " + trimmed + "\n", fntBody, clrBody);
            }

            rtb.SelectionStart = 0;
            rtb.ScrollToCaret();
        }

        private static void AppendRtb(RichTextBox rtb, string text, Font font, Color color)
        {
            int start = rtb.TextLength;
            rtb.AppendText(text);
            rtb.Select(start, text.Length);
            rtb.SelectionFont = font;
            rtb.SelectionColor = color;
            rtb.SelectionLength = 0;
        }
    }
}

