using System;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.Windows.Forms;

namespace payroll
{
    /// <summary>
    /// P9A Annual Tax Certificate report — shows annual PAYE summary per employee
    /// for KRA filing purposes. Aggregates all 12 months of a given year.
    /// </summary>
    public class P9AReportPage : UserControl
    {
        private readonly int _year;
        private DataGridView _grid;
        private Label _lblStatus;

        private static readonly Color ClrDark     = Color.FromArgb(88, 24, 10);
        private static readonly Color ClrSelected = Color.FromArgb(140, 42, 18);
        private static readonly Color ClrBg       = Color.FromArgb(255, 247, 243);

        public P9AReportPage(int year)
        {
            _year = year;
            Build();
            LoadData();
        }

        private void Build()
        {
            BackColor = ClrBg;
            Padding   = new Padding(10);

            Label title = new Label
            {
                Text = "P9A Tax Certificate \u2014 " + _year,
                Dock = DockStyle.Fill, Height = 40,
                Font = new Font("Tahoma", 16F, FontStyle.Bold),
                ForeColor = ClrDark, TextAlign = ContentAlignment.BottomLeft
            };

            Button btnHelp = ConfigPage.MakeHelpButton("P9A Tax Certificate",
                "Annual PAYE tax deduction card for KRA filing.\n\n" +
                "BUTTONS:\n" +
                "\u2022 CSV / Excel / Word — Export the P9A certificate\n" +
                "\u2022 Print — Print preview for filing\n\n" +
                "COLUMNS:\n" +
                "\u2022 Employee name, KRA PIN\n" +
                "\u2022 Annual totals: gross pay, NSSF, taxable pay\n" +
                "\u2022 Tax charged, personal relief, PAYE payable\n" +
                "\u2022 Months worked count\n\n" +
                "This report aggregates all 12 months of the selected year.\n" +
                "Issue to each employee for their annual KRA tax return.");

            Panel titleBar = new Panel { Dock = DockStyle.Top, Height = 40 };
            titleBar.Controls.Add(title);
            titleBar.Controls.Add(btnHelp);

            Label desc = new Label
            {
                Text = "Annual employee tax deduction card for KRA filing (P9A form).",
                Font = new Font("Tahoma", 9F),
                ForeColor = Color.FromArgb(100, 60, 40),
                Dock = DockStyle.Top, Height = 24
            };

            Panel sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = ClrSelected };

            Panel bar = new Panel { Dock = DockStyle.Top, Height = 45 };

            string fileBase = "P9A_" + _year;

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
                    "P9A Tax Certificate", "Year " + _year,
                    fileBase + ".xls", this);
            };

            Button btnWord = ConfigPage.MakeToolbarButton("Word", ConfigPage.IconWord(), 155);
            btnWord.Size = new Size(80, 30);
            btnWord.BackColor = Color.FromArgb(43, 87, 151);
            btnWord.Click += delegate
            {
                ConfigPage.ExportWord(_grid.DataSource as DataTable,
                    "P9A Tax Certificate", "Year " + _year,
                    fileBase + ".doc", this);
            };

            Button btnPrint = ConfigPage.MakeToolbarButton("Print", ConfigPage.IconPrint(), 240);
            btnPrint.Size = new Size(75, 30);
            btnPrint.BackColor = Color.FromArgb(120, 60, 30);
            btnPrint.Click += delegate
            {
                ConfigPage.OpenPrintPreview(_grid.DataSource as DataTable,
                    "P9A Tax Certificate", "Year " + _year, this);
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
            // Check if any payroll runs exist for this year
            object runCount = DatabaseHelper.Scalar(
                "SELECT COUNT(*) FROM PayrollRuns WHERE Year=@y",
                new SQLiteParameter("@y", _year));
            if (runCount == null || runCount == DBNull.Value || Convert.ToInt32(runCount) == 0)
            {
                _lblStatus.Text = "No payroll runs found for " + _year + ".";
                _grid.DataSource = null;
                return;
            }

            // Load personal relief for the year
            double monthlyRelief = DatabaseHelper.GetSetting("PAYE", "PersonalRelief", 2400);

            // Aggregate all PayrollDetails for this year grouped by employee
            DataTable raw = DatabaseHelper.Query(
                @"SELECT p.PersonName, e.StaffNo, e.PinNo, p.NationalId,
                         COUNT(d.Id) AS MonthCount,
                         SUM(d.Basic) AS TotalBasic,
                         SUM(d.Gross) AS TotalGross,
                         SUM(d.NSSF) AS TotalNSSF,
                         SUM(d.SHIF) AS TotalSHIF,
                         SUM(d.HousingLevy) AS TotalHLevy,
                         SUM(d.PAYE) AS TotalPAYE,
                         SUM(d.TotalDed) AS TotalDed,
                         SUM(d.NetSalary) AS TotalNet
                  FROM PayrollDetails d
                  INNER JOIN PayrollRuns r ON d.PayrollRunId = r.Id
                  INNER JOIN Employees e  ON d.EmployeeId   = e.Id
                  INNER JOIN Persons   p  ON e.PersonId     = p.Id
                  WHERE r.Year = @y
                  GROUP BY d.EmployeeId
                  ORDER BY p.PersonName",
                new SQLiteParameter("@y", _year));

            DataTable dt = new DataTable();
            dt.Columns.Add("Employee",          typeof(string));
            dt.Columns.Add("Staff No",          typeof(string));
            dt.Columns.Add("KRA PIN",           typeof(string));
            dt.Columns.Add("National ID",       typeof(string));
            dt.Columns.Add("Months",            typeof(int));
            dt.Columns.Add("Annual Basic",      typeof(double));
            dt.Columns.Add("Annual Gross",      typeof(double));
            dt.Columns.Add("Annual NSSF",       typeof(double));
            dt.Columns.Add("Annual SHIF",       typeof(double));
            dt.Columns.Add("Annual H/Levy",     typeof(double));
            dt.Columns.Add("Taxable Income",    typeof(double));
            dt.Columns.Add("Tax Charged",       typeof(double));
            dt.Columns.Add("Personal Relief",   typeof(double));
            dt.Columns.Add("Net Tax (PAYE)",    typeof(double));
            dt.Columns.Add("Annual Net Pay",    typeof(double));

            double[] bandWidths = PayrollPage.LoadPayeBandWidths();
            double[] bandRates  = PayrollPage.LoadPayeBandRates();

            foreach (DataRow r in raw.Rows)
            {
                int months       = Convert.ToInt32(r["MonthCount"]);
                double totalGross = Convert.ToDouble(r["TotalGross"]);
                double totalNssf  = Convert.ToDouble(r["TotalNSSF"]);
                double totalShif  = Convert.ToDouble(r["TotalSHIF"]);
                double totalHLevy = r["TotalHLevy"] != DBNull.Value ? Convert.ToDouble(r["TotalHLevy"]) : 0;
                double totalPaye  = Convert.ToDouble(r["TotalPAYE"]);
                double totalNet   = Convert.ToDouble(r["TotalNet"]);
                double totalBasic = Convert.ToDouble(r["TotalBasic"]);

                double annualTaxable = totalGross - totalNssf;
                double annualRelief  = monthlyRelief * months;

                // Recalculate total tax before relief for P9A accuracy
                double totalTaxCharged = 0;
                // Sum monthly tax-before-relief from stored data
                // Approximate: totalPAYE + annualRelief (since PAYE = tax - relief)
                totalTaxCharged = totalPaye + annualRelief;
                // Cap: if relief exceeded tax in some months
                if (totalTaxCharged < 0) totalTaxCharged = 0;

                dt.Rows.Add(
                    r["PersonName"],
                    r["StaffNo"]    != DBNull.Value ? r["StaffNo"]    : "",
                    r["PinNo"]      != DBNull.Value ? r["PinNo"]      : "",
                    r["NationalId"] != DBNull.Value ? r["NationalId"] : "",
                    months,
                    totalBasic, totalGross, totalNssf, totalShif, totalHLevy,
                    annualTaxable, totalTaxCharged, annualRelief, totalPaye, totalNet);
            }

            ConfigPage.AddIndexColumn(dt);
            ConfigPage.AddTotalsRow(dt);
            _grid.DataSource = dt;

            if (_grid.Columns.Contains("#"))
            {
                _grid.Columns["#"].Width = 35;
                _grid.Columns["#"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            }

            // Hide Housing Levy column when feature flag is OFF
            if (!DatabaseHelper.IsHousingLevyEnabled() && _grid.Columns.Contains("Annual H/Levy"))
                _grid.Columns["Annual H/Levy"].Visible = false;

            string[] numCols = { "Annual Basic", "Annual Gross", "Annual NSSF", "Annual SHIF",
                                 "Annual H/Levy", "Taxable Income", "Tax Charged",
                                 "Personal Relief", "Net Tax (PAYE)", "Annual Net Pay" };
            foreach (string col in numCols)
                if (_grid.Columns.Contains(col))
                    _grid.Columns[col].DefaultCellStyle.Format = "N2";

            if (_grid.Rows.Count > 1)
                _grid.Rows[_grid.Rows.Count - 1].DefaultCellStyle.Font = new Font("Tahoma", 8.5F, FontStyle.Bold);

            _lblStatus.Text = raw.Rows.Count + " employee(s) found across " +
                Convert.ToInt32(runCount) + " payroll run(s).";
        }
    }
}

