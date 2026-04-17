using System;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.Windows.Forms;

namespace payroll
{
    /// <summary>
    /// Audit Trail viewer — search, filter, and export all audit log entries.
    /// </summary>
    public class AuditTrailPage : UserControl
    {
        private DataGridView _grid;
        private Label _lblStatus;
        private ComboBox _cmbAction;
        private DateTimePicker _dtFrom, _dtTo;
        private TextBox _txtSearch;

        private static readonly Color ClrDark = Color.FromArgb(88, 24, 10);
        private static readonly Color ClrBg   = Color.FromArgb(255, 247, 243);

        public AuditTrailPage() { Build(); LoadData(); }

        private void Build()
        {
            BackColor = ClrBg;
            Padding   = new Padding(10);

            Label title = new Label
            {
                Text = "Audit Trail", Dock = DockStyle.Top, Height = 40,
                Font = new Font("Tahoma", 16F, FontStyle.Bold),
                ForeColor = ClrDark, TextAlign = ContentAlignment.BottomLeft
            };

            Label desc = new Label
            {
                Text = "View all system activity logs. Use filters to narrow down results.",
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(100, 60, 40),
                Dock = DockStyle.Top, Height = 24
            };

            Panel sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(140, 42, 18) };

            // ── Filter bar ──────────────────────────────
            Panel filterBar = new Panel { Dock = DockStyle.Top, Height = 40 };

            Label lblFrom = new Label { Text = "From:", Location = new Point(0, 10), AutoSize = true, Font = new Font("Tahoma", 9F) };
            _dtFrom = new DateTimePicker
            {
                Location = new Point(40, 7), Width = 120, Format = DateTimePickerFormat.Short,
                Value = DateTime.Now.AddMonths(-3)
            };

            Label lblTo = new Label { Text = "To:", Location = new Point(170, 10), AutoSize = true, Font = new Font("Tahoma", 9F) };
            _dtTo = new DateTimePicker
            {
                Location = new Point(195, 7), Width = 120, Format = DateTimePickerFormat.Short,
                Value = DateTime.Now
            };

            Label lblAction = new Label { Text = "Action:", Location = new Point(330, 10), AutoSize = true, Font = new Font("Tahoma", 9F) };
            _cmbAction = new ComboBox
            {
                Location = new Point(380, 7), Width = 160,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cmbAction.Items.Add("-- All --");
            // Populate action types from audit trail
            DataTable actions = DatabaseHelper.Query("SELECT DISTINCT Action FROM AuditTrail ORDER BY Action");
            foreach (DataRow r in actions.Rows)
                _cmbAction.Items.Add(r["Action"].ToString());
            _cmbAction.SelectedIndex = 0;

            Label lblSearch = new Label { Text = "Search:", Location = new Point(555, 10), AutoSize = true, Font = new Font("Tahoma", 9F) };
            _txtSearch = new TextBox { Location = new Point(605, 7), Width = 140 };

            Button btnFilter = new Button
            {
                Text = "Filter", Location = new Point(755, 5), Size = new Size(70, 28),
                FlatStyle = FlatStyle.Flat, BackColor = ClrDark, ForeColor = Color.White,
                Font = new Font("Tahoma", 8.5F, FontStyle.Bold), Cursor = Cursors.Hand
            };
            btnFilter.FlatAppearance.BorderSize = 0;
            btnFilter.Click += delegate { LoadData(); };

            filterBar.Controls.AddRange(new Control[] { lblFrom, _dtFrom, lblTo, _dtTo, lblAction, _cmbAction, lblSearch, _txtSearch, btnFilter });

            // ── Toolbar ─────────────────────────────────
            Panel bar = new Panel { Dock = DockStyle.Top, Height = 42 };

            Button btnExcel = ConfigPage.MakeToolbarButton("Excel", ConfigPage.IconExcel(), 0);
            btnExcel.Size = new Size(75, 30);
            btnExcel.BackColor = Color.FromArgb(33, 115, 70);
            btnExcel.Click += delegate
            {
                ConfigPage.ExportExcel(_grid.DataSource as DataTable,
                    "Audit Trail", "Audit Log", "AuditTrail.xls", this);
            };

            Button btnCsv = ConfigPage.MakeToolbarButton("CSV", ConfigPage.IconExport(), 85);
            btnCsv.Size = new Size(70, 30);
            btnCsv.BackColor = Color.FromArgb(100, 80, 60);
            btnCsv.Click += delegate
            {
                ConfigPage.ExportCsv(_grid.DataSource as DataTable,
                    "AuditTrail.csv", this);
            };

            Button btnPrint = ConfigPage.MakeToolbarButton("Print", ConfigPage.IconPrint(), 165);
            btnPrint.Size = new Size(75, 30);
            btnPrint.BackColor = Color.FromArgb(120, 60, 30);
            btnPrint.Click += delegate
            {
                ConfigPage.OpenPrintPreview(_grid.DataSource as DataTable,
                    "Audit Trail", "Audit Log", this);
            };

            _lblStatus = new Label
            {
                Location = new Point(260, 14), AutoSize = true,
                Font = new Font("Tahoma", 9F, FontStyle.Italic),
                ForeColor = Color.FromArgb(120, 80, 50)
            };

            bar.Controls.AddRange(new Control[] { btnExcel, btnCsv, btnPrint, _lblStatus });

            _grid = new DataGridView();
            ConfigPage.ApplyGridStyle(_grid);
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
            _grid.Font = new Font("Tahoma", 8.5F);

            Controls.Add(_grid);
            Controls.Add(bar);
            Controls.Add(filterBar);
            Controls.Add(sep);
            Controls.Add(desc);
            Controls.Add(title);
        }

        private void LoadData()
        {
            string fromDate = _dtFrom.Value.ToString("yyyy-MM-dd") + " 00:00:00";
            string toDate   = _dtTo.Value.ToString("yyyy-MM-dd") + " 23:59:59";
            string action   = (_cmbAction.SelectedIndex > 0) ? _cmbAction.SelectedItem.ToString() : null;
            string search   = _txtSearch.Text.Trim();

            string sql = @"SELECT Id, Timestamp AS 'Date/Time', AdminUser AS 'Admin',
                                  Action, TableName AS 'Table', RecordId AS 'Record',
                                  EmployeeId AS 'Emp ID', Amount,
                                  CASE WHEN PayrollYear IS NOT NULL THEN PayrollYear || '/' || printf('%02d', PayrollMonth) ELSE '' END AS 'Period',
                                  Notes, OldValues AS 'Old', NewValues AS 'New'
                           FROM AuditTrail
                           WHERE Timestamp >= @from AND Timestamp <= @to";

            System.Collections.Generic.List<SQLiteParameter> parms = new System.Collections.Generic.List<SQLiteParameter>();
            parms.Add(new SQLiteParameter("@from", fromDate));
            parms.Add(new SQLiteParameter("@to", toDate));

            if (action != null)
            {
                sql += " AND Action=@act";
                parms.Add(new SQLiteParameter("@act", action));
            }

            if (!string.IsNullOrEmpty(search))
            {
                sql += " AND (Notes LIKE @s OR Action LIKE @s OR TableName LIKE @s OR OldValues LIKE @s OR NewValues LIKE @s)";
                parms.Add(new SQLiteParameter("@s", "%" + search + "%"));
            }

            sql += " ORDER BY Timestamp DESC";

            DataTable dt = DatabaseHelper.Query(sql, parms.ToArray());

            ConfigPage.AddIndexColumn(dt);
            _grid.DataSource = dt;

            if (_grid.Columns.Contains("#"))
            { _grid.Columns["#"].Width = 35; _grid.Columns["#"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None; }
            if (_grid.Columns.Contains("Id"))
                _grid.Columns["Id"].Visible = false;
            if (_grid.Columns.Contains("Amount"))
                _grid.Columns["Amount"].DefaultCellStyle.Format = "N2";

            _lblStatus.Text = dt.Rows.Count + " audit record(s).";
        }
    }
}

