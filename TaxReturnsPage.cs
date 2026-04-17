using System;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.Windows.Forms;

namespace payroll
{
    /// <summary>
    /// Tax Returns (PAYE / P10) report page for a given year/month.
    /// </summary>
    public class TaxReturnsPage : UserControl
    {
        private readonly int _year;
        private readonly int _month;
        private readonly string _monthName;
        private DataGridView _grid;
        private Label _lblStatus;

        private static readonly Color ClrDark     = Color.FromArgb(88, 24, 10);
        private static readonly Color ClrSelected = Color.FromArgb(140, 42, 18);
        private static readonly Color ClrBg       = Color.FromArgb(255, 247, 243);

        public TaxReturnsPage(int year, string monthName)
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
                Text = "Tax Returns \u2014 " + _monthName + " " + _year,
                Dock = DockStyle.Fill, Height = 40,
                Font = new Font("Tahoma", 16F, FontStyle.Bold),
                ForeColor = ClrDark, TextAlign = ContentAlignment.BottomLeft
            };

            Button btnHelp = ConfigPage.MakeHelpButton("Tax Returns",
                "PAYE tax returns report for KRA filing.\n\n" +
                "BUTTONS:\n" +
                "\u2022 CSV / Excel / Word — Export the tax return\n" +
                "\u2022 Print — Print preview for filing\n\n" +
                "COLUMNS:\n" +
                "\u2022 Employee name, KRA PIN, basic pay, allowances, gross pay\n" +
                "\u2022 NSSF, taxable pay, PAYE calculated, personal relief, PAYE payable\n\n" +
                "Use this report to file monthly P10 returns with KRA.");

            Panel titleBar = new Panel { Dock = DockStyle.Top, Height = 40 };
            titleBar.Controls.Add(title);
            titleBar.Controls.Add(btnHelp);

            Label desc = new Label
            {
                Text = "PAYE / P10 tax return report showing taxable income and PAYE deductions.",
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
                    "TaxReturns_" + _year + "_" + _monthName + ".csv", this);
            };

            Button btnExcel = ConfigPage.MakeToolbarButton("Excel", ConfigPage.IconExcel(), 75);
            btnExcel.Size = new Size(75, 30);
            btnExcel.BackColor = Color.FromArgb(33, 115, 70);
            btnExcel.Click += delegate
            {
                ConfigPage.ExportExcel(_grid.DataSource as DataTable,
                    "Tax Returns (PAYE)", _monthName + " " + _year,
                    "TaxReturns_" + _year + "_" + _monthName + ".xls", this);
            };

            Button btnWord = ConfigPage.MakeToolbarButton("Word", ConfigPage.IconWord(), 155);
            btnWord.Size = new Size(80, 30);
            btnWord.BackColor = Color.FromArgb(43, 87, 151);
            btnWord.Click += delegate
            {
                ConfigPage.ExportWord(_grid.DataSource as DataTable,
                    "Tax Returns (PAYE)", _monthName + " " + _year,
                    "TaxReturns_" + _year + "_" + _monthName + ".doc", this);
            };

            Button btnPrint = ConfigPage.MakeToolbarButton("Print", ConfigPage.IconPrint(), 240);
            btnPrint.Size = new Size(75, 30);
            btnPrint.BackColor = Color.FromArgb(120, 60, 30);
            btnPrint.Click += delegate
            {
                ConfigPage.OpenPrintPreview(_grid.DataSource as DataTable,
                    "Tax Returns (PAYE)", _monthName + " " + _year, this);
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

            // Load PAYE settings for tax calculation
            double[] bandWidths = PayrollPage.LoadPayeBandWidths();
            double[] bandRates  = PayrollPage.LoadPayeBandRates();
            double relief       = DatabaseHelper.GetSetting("PAYE", "PersonalRelief", 2400);

            DataTable raw = DatabaseHelper.Query(
                @"SELECT p.PersonName, e.StaffNo, p.NationalId, p.Gender, e.PinNo,
                         d.Gross, d.NSSF, d.PAYE, e.IsResident
                  FROM PayrollDetails d
                  INNER JOIN PayrollRuns r ON d.PayrollRunId = r.Id
                  INNER JOIN Employees e  ON d.EmployeeId   = e.Id
                  INNER JOIN Persons   p  ON e.PersonId     = p.Id
                  WHERE r.Year = @y AND r.Month = @m
                  ORDER BY p.PersonName",
                new SQLiteParameter("@y", _year),
                new SQLiteParameter("@m", _month));

            DataTable dt = new DataTable();
            dt.Columns.Add("Payslip Month",  typeof(string));
            dt.Columns.Add("Emp Name",       typeof(string));
            dt.Columns.Add("Staff No",       typeof(string));
            dt.Columns.Add("National ID",    typeof(string));
            dt.Columns.Add("Gender",         typeof(string));
            dt.Columns.Add("KRA PIN",        typeof(string));
            dt.Columns.Add("Compound",       typeof(string));
            dt.Columns.Add("Gross Salary",   typeof(double));
            dt.Columns.Add("NSSF Amount",    typeof(double));
            dt.Columns.Add("Taxable Income", typeof(double));
            dt.Columns.Add("Total Tax",      typeof(double));
            dt.Columns.Add("Total Relief",   typeof(double));
            dt.Columns.Add("Net Tax",        typeof(double));

            string payslipMonth = _monthName + " " + _year;

            foreach (DataRow r in raw.Rows)
            {
                double gross = Convert.ToDouble(r["Gross"]);
                double nssf  = Convert.ToDouble(r["NSSF"]);
                bool isCompound = r["IsResident"] != DBNull.Value && Convert.ToInt32(r["IsResident"]) == 1;

                double taxableIncome = gross - nssf;
                // Always use resident tax calculation (IsResident = compound, not tax residency)
                double totalTax      = PayrollPage.CalcTaxBeforeRelief(taxableIncome, bandWidths, bandRates);
                double appliedRelief = Math.Min(relief, totalTax);
                double netTax = Math.Max(0, totalTax - appliedRelief);

                dt.Rows.Add(
                    payslipMonth,
                    r["PersonName"],
                    r["StaffNo"]    != DBNull.Value ? r["StaffNo"]    : "",
                    r["NationalId"] != DBNull.Value ? r["NationalId"] : "",
                    r["Gender"],
                    r["PinNo"]      != DBNull.Value ? r["PinNo"]      : "",
                    isCompound ? "Yes" : "No",
                    gross, nssf, taxableIncome, totalTax, appliedRelief, netTax);
            }

            ConfigPage.AddIndexColumn(dt);
            ConfigPage.AddTotalsRow(dt);
            _grid.DataSource = dt;

            if (_grid.Columns.Contains("#"))
            {
                _grid.Columns["#"].Width = 35;
                _grid.Columns["#"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            }

            string[] numCols = { "Gross Salary", "NSSF Amount", "Taxable Income",
                                 "Total Tax", "Total Relief", "Net Tax" };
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

