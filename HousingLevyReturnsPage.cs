using System;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.Windows.Forms;

namespace payroll
{
    /// <summary>
    /// Housing Levy Returns report — shows employee and employer Housing Levy
    /// contributions for a given year/month (Affordable Housing Levy at 1.5%).
    /// </summary>
    public class HousingLevyReturnsPage : UserControl
    {
        private readonly int _year;
        private readonly int _month;
        private readonly string _monthName;
        private DataGridView _grid;
        private Label _lblStatus;

        private static readonly Color ClrDark     = Color.FromArgb(88, 24, 10);
        private static readonly Color ClrSelected = Color.FromArgb(140, 42, 18);
        private static readonly Color ClrBg       = Color.FromArgb(255, 247, 243);

        public HousingLevyReturnsPage(int year, string monthName)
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
                Text = "Housing Levy Returns \u2014 " + _monthName + " " + _year,
                Dock = DockStyle.Fill, Height = 40,
                Font = new Font("Tahoma", 16F, FontStyle.Bold),
                ForeColor = ClrDark, TextAlign = ContentAlignment.BottomLeft
            };

            Button btnHelp = ConfigPage.MakeHelpButton("Housing Levy Returns",
                "Affordable Housing Levy report for filing.\n\n" +
                "BUTTONS:\n" +
                "\u2022 CSV / Excel / Word — Export the Housing Levy return\n" +
                "\u2022 Print — Print preview\n\n" +
                "COLUMNS:\n" +
                "\u2022 Employee name, National ID, gross salary\n" +
                "\u2022 Employee levy (1.5%), employer levy (1.5%), total\n\n" +
                "Both employee and employer contribute 1.5% of gross salary.");

            Panel titleBar = new Panel { Dock = DockStyle.Top, Height = 40 };
            titleBar.Controls.Add(title);
            titleBar.Controls.Add(btnHelp);

            Label desc = new Label
            {
                Text = "Affordable Housing Levy (1.5%) employee and employer contributions for this period.",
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
                    "HousingLevy_" + _year + "_" + _monthName + ".csv", this);
            };

            Button btnExcel = ConfigPage.MakeToolbarButton("Excel", ConfigPage.IconExcel(), 75);
            btnExcel.Size = new Size(75, 30);
            btnExcel.BackColor = Color.FromArgb(33, 115, 70);
            btnExcel.Click += delegate
            {
                ConfigPage.ExportExcel(_grid.DataSource as DataTable,
                    "Housing Levy Returns", _monthName + " " + _year,
                    "HousingLevy_" + _year + "_" + _monthName + ".xls", this);
            };

            Button btnWord = ConfigPage.MakeToolbarButton("Word", ConfigPage.IconWord(), 155);
            btnWord.Size = new Size(80, 30);
            btnWord.BackColor = Color.FromArgb(43, 87, 151);
            btnWord.Click += delegate
            {
                ConfigPage.ExportWord(_grid.DataSource as DataTable,
                    "Housing Levy Returns", _monthName + " " + _year,
                    "HousingLevy_" + _year + "_" + _monthName + ".doc", this);
            };

            Button btnPrint = ConfigPage.MakeToolbarButton("Print", ConfigPage.IconPrint(), 240);
            btnPrint.Size = new Size(75, 30);
            btnPrint.BackColor = Color.FromArgb(120, 60, 30);
            btnPrint.Click += delegate
            {
                ConfigPage.OpenPrintPreview(_grid.DataSource as DataTable,
                    "Housing Levy Returns", _monthName + " " + _year, this);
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
            // Safety-net: if Housing Levy is disabled, show message
            if (!DatabaseHelper.IsHousingLevyEnabled())
            {
                _lblStatus.Text = "Housing Levy is currently disabled. Enable it in System Settings \u2192 Feature Flags.";
                _grid.DataSource = null;
                return;
            }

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

            double levyRate = DatabaseHelper.GetSetting("HousingLevy", "Rate", 0.015);

            DataTable raw = DatabaseHelper.Query(
                @"SELECT p.PersonName, p.NationalId, e.PinNo, d.Gross, d.HousingLevy
                  FROM PayrollDetails d
                  INNER JOIN PayrollRuns r ON d.PayrollRunId = r.Id
                  INNER JOIN Employees e  ON d.EmployeeId   = e.Id
                  INNER JOIN Persons   p  ON e.PersonId     = p.Id
                  WHERE r.Year = @y AND r.Month = @m
                  ORDER BY p.PersonName",
                new SQLiteParameter("@y", _year),
                new SQLiteParameter("@m", _month));

            DataTable dt = new DataTable();
            dt.Columns.Add("Payslip Month",         typeof(string));
            dt.Columns.Add("Employee Name",          typeof(string));
            dt.Columns.Add("National ID",            typeof(string));
            dt.Columns.Add("KRA PIN",                typeof(string));
            dt.Columns.Add("Gross Salary",           typeof(double));
            dt.Columns.Add("Employee Levy (1.5%)",   typeof(double));
            dt.Columns.Add("Employer Levy (1.5%)",   typeof(double));
            dt.Columns.Add("Total Contribution",     typeof(double));

            string payslipMonth = _monthName + " " + _year;

            foreach (DataRow r in raw.Rows)
            {
                double gross = Convert.ToDouble(r["Gross"]);
                double empLevy = Convert.ToDouble(r["HousingLevy"]);
                // Employer matches the employee contribution
                double erLevy = Math.Round(gross * levyRate, 2);
                double total = empLevy + erLevy;

                dt.Rows.Add(
                    payslipMonth,
                    r["PersonName"],
                    r["NationalId"] != DBNull.Value ? r["NationalId"] : "",
                    r["PinNo"]      != DBNull.Value ? r["PinNo"]      : "",
                    gross, empLevy, erLevy, total);
            }

            ConfigPage.AddIndexColumn(dt);
            ConfigPage.AddTotalsRow(dt);
            _grid.DataSource = dt;

            if (_grid.Columns.Contains("#"))
            {
                _grid.Columns["#"].Width = 35;
                _grid.Columns["#"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            }

            string[] numCols = { "Gross Salary", "Employee Levy (1.5%)", "Employer Levy (1.5%)", "Total Contribution" };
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

