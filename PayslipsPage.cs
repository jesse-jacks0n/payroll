using System;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.Windows.Forms;

namespace payroll
{
    /// <summary>
    /// Payslips report page — shows full earnings/deductions breakdown for all employees
    /// for a given year/month. Includes export tools for all employees and single payslip.
    /// </summary>
    public class PayslipsPage : UserControl
    {
        private readonly int _year;
        private readonly int _month;
        private readonly string _monthName;
        private DataGridView _grid;
        private Label _lblStatus;

        private static readonly Color ClrDark     = Color.FromArgb(88, 24, 10);
        private static readonly Color ClrSelected = Color.FromArgb(140, 42, 18);
        private static readonly Color ClrBg       = Color.FromArgb(255, 247, 243);

        public PayslipsPage(int year, string monthName)
        {
            _year      = year;
            _monthName = monthName;
            _month     = MonthIndex(monthName);
            Build();
            LoadData();
        }

        private void Build()
        {
            BackColor = ClrBg;
            Padding   = new Padding(10);

            Label title = new Label
            {
                Text = "Payslips \u2014 " + _monthName + " " + _year,
                Dock = DockStyle.Fill, Height = 40,
                Font = new Font("Tahoma", 16F, FontStyle.Bold),
                ForeColor = ClrDark, TextAlign = ContentAlignment.BottomLeft
            };

            Button btnHelp = ConfigPage.MakeHelpButton("Payslips",
                "View and export payslips showing earnings and deductions breakdown.\n\n" +
                "BUTTONS:\n" +
                "\u2022 CSV / Excel / Word — Export all payslips to file\n" +
                "\u2022 Print All — Print preview of all employees\n" +
                "\u2022 Payslip — Print a single employee payslip (select row first)\n" +
                "\u2022 All Slips — Export individual payslip files for every employee\n\n" +
                "EXPORTS:\n" +
                "\u2022 Excel exports include header with organization name and period\n" +
                "\u2022 Individual payslips show full earnings, statutory, and voluntary deductions");

            Panel titleBar = new Panel { Dock = DockStyle.Top, Height = 40 };
            titleBar.Controls.Add(title);
            titleBar.Controls.Add(btnHelp);

            Label desc = new Label
            {
                Text = "View and export individual or batch payslips for all employees this period.",
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(100, 60, 40),
                Dock = DockStyle.Top, Height = 24
            };

            Panel sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = ClrSelected };

            // ── Toolbar row 1: Export all ──
            Panel bar = new Panel { Dock = DockStyle.Top, Height = 45 };

            string period = _monthName + " " + _year;
            string fileBase = "Payslips_" + _year + "_" + _monthName;

            Button btnCsv = ConfigPage.MakeToolbarButton("CSV", ConfigPage.IconExport(), 0);
            btnCsv.Size = new Size(70, 30);
            btnCsv.BackColor = Color.FromArgb(100, 80, 60);
            btnCsv.Click += delegate
            {
                ConfigPage.ExportCsv(_grid.DataSource as DataTable,
                    fileBase + ".csv", this);
            };

            Button btnExcel = ConfigPage.MakeToolbarButton("Excel", ConfigPage.IconExcel(), 75);
            btnExcel.Size = new Size(75, 30);
            btnExcel.BackColor = Color.FromArgb(33, 115, 70);
            btnExcel.Click += delegate
            {
                ConfigPage.ExportExcel(_grid.DataSource as DataTable,
                    "Payslips Report", period, fileBase + ".xls", this);
            };

            Button btnWord = ConfigPage.MakeToolbarButton("Word", ConfigPage.IconWord(), 155);
            btnWord.Size = new Size(80, 30);
            btnWord.BackColor = Color.FromArgb(43, 87, 151);
            btnWord.Click += delegate
            {
                ConfigPage.ExportWord(_grid.DataSource as DataTable,
                    "Payslips Report", period, fileBase + ".doc", this);
            };

            Button btnPrint = ConfigPage.MakeToolbarButton("Print All", ConfigPage.IconPrint(), 240);
            btnPrint.Size = new Size(95, 30);
            btnPrint.BackColor = Color.FromArgb(120, 60, 30);
            btnPrint.Click += delegate
            {
                ConfigPage.OpenPrintPreview(_grid.DataSource as DataTable,
                    "Payslips Report", period, this);
            };

            // ── Separator & Individual payslip tools ──
            Panel divider = new Panel
            {
                Location = new Point(330, 6), Size = new Size(1, 30),
                BackColor = Color.FromArgb(200, 180, 165)
            };

            Button btnSingle = ConfigPage.MakeToolbarButton("Payslip", ConfigPage.IconPrint(), 340);
            btnSingle.Size = new Size(90, 30);
            btnSingle.BackColor = Color.FromArgb(155, 89, 50);
            btnSingle.Click += delegate
            {
                ConfigPage.OpenSinglePayslip(_grid, period, this);
            };

            Button btnBatch = ConfigPage.MakeToolbarButton("All Slips", ConfigPage.IconExport(), 435);
            btnBatch.Size = new Size(90, 30);
            btnBatch.BackColor = Color.FromArgb(110, 60, 25);
            btnBatch.Click += delegate
            {
                ConfigPage.OpenBatchPayslips(_grid, period, this);
            };

            _lblStatus = new Label
            {
                Location = new Point(540, 14), AutoSize = true,
                Font = new Font("Tahoma", 9F, FontStyle.Italic),
                ForeColor = Color.FromArgb(120, 80, 50)
            };

            bar.Controls.AddRange(new Control[] { btnCsv, btnExcel, btnWord, btnPrint,
                divider, btnSingle, btnBatch, _lblStatus });

            _grid = new DataGridView();
            ConfigPage.ApplyGridStyle(_grid);
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
            _grid.Font = new Font("Tahoma", 8.5F);

            Controls.Add(_grid);
            Controls.Add(bar);
            Controls.Add(sep);
            Controls.Add(desc);
            Controls.Add(titleBar);
        }

        private void LoadData()
        {
            object runId = DatabaseHelper.Scalar(
                "SELECT Id FROM PayrollRuns WHERE Year=@y AND Month=@m",
                new SQLiteParameter("@y", _year),
                new SQLiteParameter("@m", _month));

            if (runId == null || runId == DBNull.Value)
            {
                _lblStatus.Text = "No payroll generated for " + _monthName + " " + _year + ".";
                _grid.DataSource = null;
                return;
            }

            DataTable dt = DatabaseHelper.Query(
                @"SELECT p.PersonName AS 'Employee', e.StaffNo AS 'Staff No',
                    d.Basic, d.Overtime,
                    d.HouseAllow  AS 'H/Allow',
                    d.LeaveAllow  AS 'L/Allow',
                    d.MedAllow    AS 'Med Allow',
                    d.OtherAllow  AS 'Other Allow',
                    d.Gross       AS 'Gross Pay',
                    d.NSSF, d.PAYE, d.SHIF,
                    d.HousingLevy AS 'H/Levy',
                    d.Advance, d.ElecWater AS 'E&W',
                    d.Loan, d.StaffUnion AS 'Staff Union',
                    d.OtherDed  AS 'Other Ded',
                    d.TotalDed  AS 'Total Ded',
                    d.NetSalary AS 'Net Pay'
                  FROM PayrollDetails d
                  INNER JOIN Employees e ON d.EmployeeId = e.Id
                  INNER JOIN Persons   p ON e.PersonId   = p.Id
                  WHERE d.PayrollRunId = @rid
                  ORDER BY p.PersonName",
                new SQLiteParameter("@rid", Convert.ToInt32(runId)));

            ConfigPage.AddIndexColumn(dt);
            ConfigPage.AddTotalsRow(dt);
            _grid.DataSource = dt;

            if (_grid.Columns.Contains("#"))
            {
                _grid.Columns["#"].Width = 35;
                _grid.Columns["#"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            }

            // Hide Housing Levy column when feature flag is OFF
            if (!DatabaseHelper.IsHousingLevyEnabled() && _grid.Columns.Contains("H/Levy"))
                _grid.Columns["H/Levy"].Visible = false;

            // Format numeric columns
            for (int i = 0; i < _grid.Columns.Count; i++)
            {
                if (_grid.Columns[i].ValueType == typeof(double) ||
                    _grid.Columns[i].ValueType == typeof(decimal))
                    _grid.Columns[i].DefaultCellStyle.Format = "N2";
            }

            // Bold totals row
            if (_grid.Rows.Count > 1)
                _grid.Rows[_grid.Rows.Count - 1].DefaultCellStyle.Font = new Font("Tahoma", 8.5F, FontStyle.Bold);

            _lblStatus.Text = (dt.Rows.Count - 1) + " employee(s).  Select a row and click 'Payslip' for individual slip.";
        }

        private static int MonthIndex(string name)
        {
            string[] months = { "January","February","March","April","May","June",
                                "July","August","September","October","November","December" };
            for (int i = 0; i < months.Length; i++)
                if (months[i].Equals(name, StringComparison.OrdinalIgnoreCase)) return i + 1;
            return 1;
        }
    }
}

