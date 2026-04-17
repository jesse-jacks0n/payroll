using System;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.Windows.Forms;

namespace payroll
{
    /// <summary>
    /// NSSF Returns report — shows employee and employer NSSF contributions
    /// split into Tier I and Tier II for a given year/month.
    /// </summary>
    public class NSSFReturnsPage : UserControl
    {
        private readonly int _year;
        private readonly int _month;
        private readonly string _monthName;
        private DataGridView _grid;
        private Label _lblStatus;

        private static readonly Color ClrDark     = Color.FromArgb(88, 24, 10);
        private static readonly Color ClrSelected = Color.FromArgb(140, 42, 18);
        private static readonly Color ClrBg       = Color.FromArgb(255, 247, 243);

        public NSSFReturnsPage(int year, string monthName)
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
                Text = "NSSF Returns \u2014 " + _monthName + " " + _year,
                Dock = DockStyle.Fill, Height = 40,
                Font = new Font("Tahoma", 16F, FontStyle.Bold),
                ForeColor = ClrDark, TextAlign = ContentAlignment.BottomLeft
            };

            Button btnHelp = ConfigPage.MakeHelpButton("NSSF Returns",
                "NSSF contributions report for filing with NSSF.\n\n" +
                "BUTTONS:\n" +
                "\u2022 CSV / Excel / Word — Export the NSSF return\n" +
                "\u2022 Print — Print preview\n\n" +
                "COLUMNS:\n" +
                "\u2022 Employee name, NSSF No, gross salary\n" +
                "\u2022 Tier I (employee + employer), Tier II (employee + employer)\n" +
                "\u2022 Total employee contribution, total employer contribution\n\n" +
                "Tier I: 6% of first KES 7,000. Tier II: 6% of KES 7,001\u201336,000.");

            Panel titleBar = new Panel { Dock = DockStyle.Top, Height = 40 };
            titleBar.Controls.Add(title);
            titleBar.Controls.Add(btnHelp);

            Label desc = new Label
            {
                Text = "NSSF Tier I and Tier II employee and employer contributions for this period.",
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(100, 60, 40),
                Dock = DockStyle.Top, Height = 24
            };

            Panel sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = ClrSelected };

            Panel bar = new Panel { Dock = DockStyle.Top, Height = 45 };

            Button btnCsv = ConfigPage.MakeToolbarButton("CSV", ConfigPage.IconExport(), 0);
            btnCsv.Size = new Size(70, 30);
            btnCsv.BackColor = Color.FromArgb(100, 80, 60);
            btnCsv.Click += delegate
            {
                ConfigPage.ExportCsv(_grid.DataSource as DataTable,
                    "NSSFReturns_" + _year + "_" + _monthName + ".csv", this);
            };

            Button btnExcel = ConfigPage.MakeToolbarButton("Excel", ConfigPage.IconExcel(), 75);
            btnExcel.Size = new Size(75, 30);
            btnExcel.BackColor = Color.FromArgb(33, 115, 70);
            btnExcel.Click += delegate
            {
                ConfigPage.ExportExcel(_grid.DataSource as DataTable,
                    "NSSF Returns", _monthName + " " + _year,
                    "NSSFReturns_" + _year + "_" + _monthName + ".xls", this);
            };

            Button btnWord = ConfigPage.MakeToolbarButton("Word", ConfigPage.IconWord(), 155);
            btnWord.Size = new Size(80, 30);
            btnWord.BackColor = Color.FromArgb(43, 87, 151);
            btnWord.Click += delegate
            {
                ConfigPage.ExportWord(_grid.DataSource as DataTable,
                    "NSSF Returns", _monthName + " " + _year,
                    "NSSFReturns_" + _year + "_" + _monthName + ".doc", this);
            };

            Button btnPrint = ConfigPage.MakeToolbarButton("Print", ConfigPage.IconPrint(), 240);
            btnPrint.Size = new Size(75, 30);
            btnPrint.BackColor = Color.FromArgb(120, 60, 30);
            btnPrint.Click += delegate
            {
                ConfigPage.OpenPrintPreview(_grid.DataSource as DataTable,
                    "NSSF Returns", _monthName + " " + _year, this);
            };

            _lblStatus = new Label
            {
                Location = new Point(325, 14), AutoSize = true,
                Font = new Font("Tahoma", 9F, FontStyle.Italic),
                ForeColor = Color.FromArgb(120, 80, 50)
            };

            bar.Controls.AddRange(new Control[] { btnCsv, btnExcel, btnWord, btnPrint, _lblStatus });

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

            // Load NSSF settings for tier split calculation
            double tier1Cap  = DatabaseHelper.GetSetting("NSSF", "Tier1Ceiling", 7000);
            double tier2Cap  = DatabaseHelper.GetSetting("NSSF", "Tier2Ceiling", 36000);
            double empRate   = DatabaseHelper.GetSetting("NSSF", "EmployeeRate", 0.06);
            double erRate    = DatabaseHelper.GetSetting("NSSF", "EmployerRate", 0.06);

            DataTable raw = DatabaseHelper.Query(
                @"SELECT p.PersonName, p.NationalId, e.NssfNo, d.Gross, d.NSSF
                  FROM PayrollDetails d
                  INNER JOIN PayrollRuns r ON d.PayrollRunId = r.Id
                  INNER JOIN Employees e  ON d.EmployeeId   = e.Id
                  INNER JOIN Persons   p  ON e.PersonId     = p.Id
                  WHERE r.Year = @y AND r.Month = @m
                  ORDER BY p.PersonName",
                new SQLiteParameter("@y", _year),
                new SQLiteParameter("@m", _month));

            DataTable dt = new DataTable();
            dt.Columns.Add("Payslip Month",       typeof(string));
            dt.Columns.Add("Employee Name",        typeof(string));
            dt.Columns.Add("National ID",          typeof(string));
            dt.Columns.Add("NSSF No",              typeof(string));
            dt.Columns.Add("Gross Salary",         typeof(double));
            dt.Columns.Add("EE Tier I",            typeof(double));
            dt.Columns.Add("EE Tier II",           typeof(double));
            dt.Columns.Add("Total Employee",       typeof(double));
            dt.Columns.Add("ER Tier I",            typeof(double));
            dt.Columns.Add("ER Tier II",           typeof(double));
            dt.Columns.Add("Total Employer",       typeof(double));
            dt.Columns.Add("Total Contribution",   typeof(double));

            string payslipMonth = _monthName + " " + _year;

            foreach (DataRow r in raw.Rows)
            {
                double gross = Convert.ToDouble(r["Gross"]);

                double eeTier1 = PayrollPage.CalcNSSFTier1(gross, tier1Cap, empRate);
                double eeTier2 = PayrollPage.CalcNSSFTier2(gross, tier1Cap, tier2Cap, empRate);
                double eeTotal = eeTier1 + eeTier2;

                double erTier1 = PayrollPage.CalcNSSFTier1(gross, tier1Cap, erRate);
                double erTier2 = PayrollPage.CalcNSSFTier2(gross, tier1Cap, tier2Cap, erRate);
                double erTotal = erTier1 + erTier2;

                dt.Rows.Add(
                    payslipMonth,
                    r["PersonName"],
                    r["NationalId"] != DBNull.Value ? r["NationalId"] : "",
                    r["NssfNo"]     != DBNull.Value ? r["NssfNo"]     : "",
                    gross,
                    eeTier1, eeTier2, eeTotal,
                    erTier1, erTier2, erTotal,
                    eeTotal + erTotal);
            }

            ConfigPage.AddIndexColumn(dt);
            ConfigPage.AddTotalsRow(dt);
            _grid.DataSource = dt;

            if (_grid.Columns.Contains("#"))
            {
                _grid.Columns["#"].Width = 35;
                _grid.Columns["#"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            }

            string[] numCols = { "Gross Salary", "EE Tier I", "EE Tier II", "Total Employee",
                                 "ER Tier I", "ER Tier II", "Total Employer", "Total Contribution" };
            foreach (string col in numCols)
                if (_grid.Columns.Contains(col))
                    _grid.Columns[col].DefaultCellStyle.Format = "N2";

            if (_grid.Rows.Count > 1)
                _grid.Rows[_grid.Rows.Count - 1].DefaultCellStyle.Font = new Font("Tahoma", 8.5F, FontStyle.Bold);

            _lblStatus.Text = raw.Rows.Count + " employee(s) found.";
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

