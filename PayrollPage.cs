using System;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.Windows.Forms;

namespace payroll
{
    /// <summary>
    /// Payroll processing page for a given year/month.
    /// Shows payroll grid, generates payroll with Kenyan 2026 tax calculations.
    /// </summary>
    public class PayrollPage : UserControl
    {
        private readonly int _year;
        private readonly int _month;
        private readonly string _monthName;
        private DataGridView _grid;
        private Label _lblStatus;
        private Button _btnGenerate;
        private Button _btnApprove;
        private Button _btnBankExport;

        private static readonly Color ClrDark = Color.FromArgb(88, 24, 10);
        private static readonly Color ClrBg   = Color.FromArgb(255, 247, 243);

        public PayrollPage(int year, string monthName)
        {
            _year      = year;
            _monthName = monthName;
            _month     = MonthIndex(monthName);
            Build();
            LoadExisting();
        }

        // ================================================================
        //  UI
        // ================================================================
        private void Build()
        {
            BackColor = ClrBg;
            Padding   = new Padding(10);

            Label title = new Label
            {
                Text = "Payroll \u2014 " + _monthName + " " + _year,
                Dock = DockStyle.Fill, Height = 40,
                Font = new Font("Tahoma", 16F, FontStyle.Bold),
                ForeColor = ClrDark, TextAlign = ContentAlignment.BottomLeft
            };

            Button btnHelp = ConfigPage.MakeHelpButton("Payroll",
                "Generate and manage monthly payroll for all active employees.\n\n" +
                "BUTTONS:\n" +
                "\u2022 Generate Payroll â€” Calculate PAYE, NSSF, SHIF" + (DatabaseHelper.IsHousingLevyEnabled() ? ", Housing Levy" : "") + ", and net pay\n" +
                "\u2022 Excel / Word / CSV â€” Export the payroll report\n" +
                "\u2022 Print â€” Print preview of the payroll summary\n" +
                "\u2022 Approve â€” Lock this payroll run (cannot be regenerated after approval)\n" +
                "\u2022 Bank Export â€” Generate a bank payment file (CSV)\n\n" +
                "HOW IT WORKS:\n" +
                "\u2022 Calculations use Kenya 2025/2026 statutory rates\n" +
                "\u2022 PAYE uses graduated tax bands with personal relief\n" +
                "\u2022 NSSF split into Tier I (up to 7,000) and Tier II (7,001\u201336,000)\n" +
                "\u2022 SHIF at 2.75% of gross\n" +
                (DatabaseHelper.IsHousingLevyEnabled() ? "\u2022 Housing Levy at 1.5% of gross (employee portion)\n" : "") +
                "\u2022 Voluntary deductions are capped to ensure minimum net pay");

            Panel titleBar = new Panel { Dock = DockStyle.Top, Height = 40 };
            titleBar.Controls.Add(title);
            titleBar.Controls.Add(btnHelp);

            Label desc = new Label
            {
                Text = "Generate, review, approve and export payroll for this period.",
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(100, 60, 40),
                Dock = DockStyle.Top, Height = 24
            };

            Panel sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(140, 42, 18) };

            Panel bar = new Panel { Dock = DockStyle.Top, Height = 45 };

            _btnGenerate = new Button
            {
                Text = "Generate Payroll", Location = new Point(0, 8), Size = new Size(140, 30),
                FlatStyle = FlatStyle.Flat, BackColor = ClrDark, ForeColor = Color.White,
                Font = new Font("Tahoma", 9F, FontStyle.Bold), Cursor = Cursors.Hand
            };
            _btnGenerate.FlatAppearance.BorderSize = 0;
            _btnGenerate.Click += delegate { GeneratePayroll(); };

            string period = _monthName + " " + _year;
            string fileBase = "Payroll_" + _year + "_" + _monthName;

            Button btnExcel = ConfigPage.MakeToolbarButton("Excel", ConfigPage.IconExcel(), 145);
            btnExcel.Size = new Size(75, 30);
            btnExcel.BackColor = Color.FromArgb(33, 115, 70);
            btnExcel.Click += delegate
            {
                ConfigPage.ExportExcel(_grid.DataSource as DataTable,
                    "Payroll Report", period, fileBase + ".xls", this);
            };

            Button btnWord = ConfigPage.MakeToolbarButton("Word", ConfigPage.IconWord(), 225);
            btnWord.Size = new Size(80, 30);
            btnWord.BackColor = Color.FromArgb(43, 87, 151);
            btnWord.Click += delegate
            {
                ConfigPage.ExportWord(_grid.DataSource as DataTable,
                    "Payroll Report", period, fileBase + ".doc", this);
            };

            Button btnCsv = ConfigPage.MakeToolbarButton("CSV", ConfigPage.IconExport(), 310);
            btnCsv.Size = new Size(70, 30);
            btnCsv.BackColor = Color.FromArgb(100, 80, 60);
            btnCsv.Click += delegate
            {
                ConfigPage.ExportCsv(_grid.DataSource as DataTable,
                    fileBase + ".csv", this);
            };

            Button btnPrint = ConfigPage.MakeToolbarButton("Print", ConfigPage.IconPrint(), 385);
            btnPrint.Size = new Size(75, 30);
            btnPrint.BackColor = Color.FromArgb(120, 60, 30);
            btnPrint.Click += delegate
            {
                ConfigPage.OpenPrintPreview(_grid.DataSource as DataTable,
                    "Payroll Report", period, this);
            };

            _btnApprove = ConfigPage.MakeToolbarButton("Approve", ConfigPage.IconPencil(), 465);
            _btnApprove.Size = new Size(95, 30);
            _btnApprove.BackColor = Color.FromArgb(46, 125, 50);
            _btnApprove.Visible = false;
            _btnApprove.Click += delegate { ApprovePayroll(); };

            _btnBankExport = ConfigPage.MakeToolbarButton("Bank File", ConfigPage.IconExport(), 565);
            _btnBankExport.Size = new Size(100, 30);
            _btnBankExport.BackColor = Color.FromArgb(43, 87, 151);
            _btnBankExport.Visible = false;
            _btnBankExport.Click += delegate { ExportBankFile(); };

            Button btnCalculator = ConfigPage.MakeToolbarButton("\u26A0 Preview Calc", ConfigPage.IconPencil(), 670);
            btnCalculator.Size = new Size(115, 30);
            btnCalculator.BackColor = Color.FromArgb(110, 50, 20);
            btnCalculator.Click += delegate { OpenStatutoryCalculator(); };

            Button btnDetails = ConfigPage.MakeToolbarButton("Details", ConfigPage.IconDoc(), 790);
            btnDetails.Size = new Size(85, 30);
            btnDetails.BackColor = Color.FromArgb(60, 110, 140);
            btnDetails.Click += delegate { ShowCategoryBreakdown(); };

            Button btnTrace = ConfigPage.MakeToolbarButton("Trace", ConfigPage.IconDoc(), 880);
            btnTrace.Size = new Size(75, 30);
            btnTrace.BackColor = Color.FromArgb(120, 80, 160);
            btnTrace.Click += delegate { ShowCalculationTrace(); };

            Button btnPayeExplain = ConfigPage.MakeToolbarButton("PAYE Detail", ConfigPage.IconDoc(), 960);
            btnPayeExplain.Size = new Size(95, 30);
            btnPayeExplain.BackColor = Color.FromArgb(43, 87, 151);
            btnPayeExplain.Click += delegate { ShowPAYEExplanation(); };

            _lblStatus = new Label
            {
                Location = new Point(1060, 14), AutoSize = true,
                Font = new Font("Tahoma", 9F, FontStyle.Italic),
                ForeColor = Color.FromArgb(120, 80, 50)
            };

            bar.Controls.AddRange(new Control[] { _btnGenerate, btnExcel, btnWord, btnCsv, btnPrint,
                _btnApprove, _btnBankExport, btnCalculator, btnDetails, btnTrace, btnPayeExplain, _lblStatus });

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

        // ================================================================
        //  LOAD EXISTING RUN
        // ================================================================
        private void LoadExisting()
        {
            DataTable runDt = DatabaseHelper.Query(
                "SELECT Id, Status FROM PayrollRuns WHERE Year=@y AND Month=@m",
                new SQLiteParameter("@y", _year),
                new SQLiteParameter("@m", _month));

            if (runDt.Rows.Count > 0)
            {
                int runId = Convert.ToInt32(runDt.Rows[0]["Id"]);
                string status = runDt.Rows[0]["Status"].ToString();
                LoadGrid(runId);

                bool isApproved = status == "Approved";
                _btnApprove.Visible = !isApproved;
                _btnBankExport.Visible = true;

                if (isApproved)
                {
                    _lblStatus.Text = "Payroll APPROVED. Locked from re-generation.";
                    _lblStatus.ForeColor = Color.FromArgb(46, 125, 50);
                    _btnGenerate.Enabled = false;
                }
                else
                {
                    _lblStatus.Text = "Payroll generated (not yet approved). Click Generate to recalculate.";
                }
            }
            else
            {
                _lblStatus.Text = "No payroll generated yet for this period.";
                _btnApprove.Visible = false;
                _btnBankExport.Visible = false;
            }
        }

        private void LoadGrid(int runId)
        {
            DataTable dt = DatabaseHelper.Query(
                @"SELECT d.Id, p.PersonName AS 'Employee',
                    d.Basic, d.Overtime, d.HouseAllow AS 'H/Allow',
                    d.LeaveAllow AS 'L/Allow', d.MedAllow AS 'Med Allow',
                    d.OtherAllow AS 'Other Allow', d.Bonus,
                    d.Gross,
                    d.NSSF, d.PAYE, d.SHIF, d.HousingLevy AS 'H/Levy',
                    d.Advance AS 'Adv', d.ElecWater AS 'E&W',
                    d.Loan, d.StaffUnion AS 'Staff Union',
                    d.OtherDed AS 'Other Ded', d.TotalDed AS 'T Deds',
                    d.NetSalary AS 'Net Salary'
                  FROM PayrollDetails d
                  INNER JOIN Employees e ON d.EmployeeId = e.Id
                  INNER JOIN Persons p ON e.PersonId = p.Id
                  WHERE d.PayrollRunId = @rid
                  ORDER BY p.PersonName",
                new SQLiteParameter("@rid", runId));

            ConfigPage.AddIndexColumn(dt);
            ConfigPage.AddTotalsRow(dt);
            _grid.DataSource = dt;

            if (_grid.Columns.Contains("#"))
            { _grid.Columns["#"].Width = 35; _grid.Columns["#"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None; }
            if (_grid.Columns.Contains("Id"))
                _grid.Columns["Id"].Visible = false;

            // Hide Housing Levy column when feature flag is OFF
            if (!DatabaseHelper.IsHousingLevyEnabled() && _grid.Columns.Contains("H/Levy"))
                _grid.Columns["H/Levy"].Visible = false;

            // Right-align all numeric columns
            for (int i = 0; i < _grid.Columns.Count; i++)
            {
                if (_grid.Columns[i].ValueType == typeof(double) || _grid.Columns[i].ValueType == typeof(decimal))
                    _grid.Columns[i].DefaultCellStyle.Format = "N2";
            }

            // Bold totals row
            if (_grid.Rows.Count > 1)
                _grid.Rows[_grid.Rows.Count - 1].DefaultCellStyle.Font = new Font("Tahoma", 8.5F, FontStyle.Bold);
        }

        // ================================================================
        //  GENERATE PAYROLL
        // ================================================================
        private void GeneratePayroll()
        {
            // â”€â”€ Block generation for months too far in the future â”€â”€
            int nowYear = DateTime.Now.Year;
            int nowMonth = DateTime.Now.Month;
            if (_year > nowYear || (_year == nowYear && _month > nowMonth + 1))
            {
                MessageBox.Show("Cannot generate payroll for " + _monthName + " " + _year + ".\n" +
                    "You can only generate payroll up to one month ahead of the current month.",
                    "Future Month", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // â”€â”€ Check if payroll is already approved â”€â”€
            object existingStatus = DatabaseHelper.Scalar(
                "SELECT Status FROM PayrollRuns WHERE Year=@y AND Month=@m",
                new SQLiteParameter("@y", _year),
                new SQLiteParameter("@m", _month));
            if (existingStatus != null && existingStatus != DBNull.Value && existingStatus.ToString() == "Approved")
            {
                MessageBox.Show("Payroll for " + _monthName + " " + _year + " has been approved and is locked.\r\n" +
                    "You must un-approve the payroll before regenerating.", "Locked",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // â”€â”€ Check for employees with missing bank data â”€â”€
            DataTable missingBank = DatabaseHelper.Query(
                @"SELECT p.PersonName, e.StaffNo
                  FROM Employees e
                  INNER JOIN Persons p ON e.PersonId = p.Id
                  WHERE e.EmployeeStatus='Active'
                    AND (e.BankAccNo IS NULL OR e.BankAccNo='' OR e.BankNameId IS NULL)
                  ORDER BY p.PersonName");
            if (missingBank.Rows.Count > 0)
            {
                string list = "";
                foreach (DataRow r in missingBank.Rows)
                    list += "\r\n  \u2022 " + r["PersonName"] + " (" + r["StaffNo"] + ")";
                DialogResult dr = MessageBox.Show(
                    "The following employees have missing bank data:" + list +
                    "\r\n\r\nPayroll can still be generated, but bank export will be incomplete.\r\nContinue?",
                    "Missing Bank Data", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (dr != DialogResult.Yes) return;
            }

            if (MessageBox.Show(
                "Generate payroll for " + _monthName + " " + _year + "?\r\n" +
                "This will recalculate all employee salaries.",
                "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            // â”€â”€ Payroll Health Check â€” validate prerequisites â”€â”€
            try
            {
                using (SQLiteConnection hcConn = DatabaseHelper.GetConnection())
                {
                    PayrollHealthCheckResult hc = PayrollHealthCheck.Validate(hcConn, _year, _month);

                    if (!hc.CanGenerate)
                    {
                        string errMsg = "Payroll generation is blocked:\r\n\r\n";
                        foreach (string e in hc.Errors) errMsg += "  âœ— " + e + "\r\n";
                        if (hc.Warnings.Count > 0)
                        {
                            errMsg += "\r\nWarnings:\r\n";
                            foreach (string w in hc.Warnings) errMsg += "  âš  " + w + "\r\n";
                        }
                        MessageBox.Show(errMsg, "Health Check Failed",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }

                    if (hc.HasIssues)
                    {
                        string warnMsg = "Payroll Health Check â€” " + hc.ActiveEmployeeCount + " employee(s), " +
                            hc.TaxBandCount + " tax band(s)\r\n" +
                            (hc.RuleVersionInfo != null ? "Rules: " + hc.RuleVersionInfo + "\r\n" : "") +
                            "\r\n";
                        foreach (string w in hc.Warnings) warnMsg += "  âš  " + w + "\r\n";
                        foreach (string e in hc.Errors) warnMsg += "  âœ— " + e + "\r\n";
                        warnMsg += "\r\nContinue with payroll generation?";

                        if (MessageBox.Show(warnMsg, "Health Check Warnings",
                                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                            return;
                    }
                }
            }
            catch (Exception hcEx)
            {
                // Health check failure should not block â€” proceed with warning
                if (MessageBox.Show("Health check encountered an error: " + hcEx.Message +
                        "\r\n\r\nContinue with payroll generation anyway?",
                        "Warning", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    return;
            }

            try
            {
                using (SQLiteConnection conn = DatabaseHelper.GetConnection())
                using (SQLiteTransaction tx = conn.BeginTransaction())
                {
                    // â”€â”€ Reverse previous balance changes before regenerating â”€â”€
                    ReversePreviousBalances(conn, _year, _month);

                    // Delete existing run for this period
                    long oldRunId = -1;
                    using (SQLiteCommand cmd = new SQLiteCommand(
                        "SELECT Id FROM PayrollRuns WHERE Year=@y AND Month=@m", conn))
                    {
                        cmd.Parameters.Add(new SQLiteParameter("@y", _year));
                        cmd.Parameters.Add(new SQLiteParameter("@m", _month));
                        object val = cmd.ExecuteScalar();
                        if (val != null && val != DBNull.Value) oldRunId = Convert.ToInt64(val);
                    }
                    if (oldRunId > 0)
                    {
                        Exec(conn, "DELETE FROM PayrollAdjustmentLog WHERE PayrollRunId=@rid",
                            new SQLiteParameter("@rid", oldRunId));
                        Exec(conn, "DELETE FROM AdvancePayments WHERE PayrollRunId=@rid",
                            new SQLiteParameter("@rid", oldRunId));
                        Exec(conn, "DELETE FROM LoanPayments WHERE PayrollRunId=@rid",
                            new SQLiteParameter("@rid", oldRunId));
                    }
                    Exec(conn, "DELETE FROM PayrollDetailCategories WHERE PayrollDetailId IN (SELECT Id FROM PayrollDetails WHERE PayrollRunId IN (SELECT Id FROM PayrollRuns WHERE Year=@y AND Month=@m))",
                        new SQLiteParameter("@y", _year), new SQLiteParameter("@m", _month));
                    Exec(conn, "DELETE FROM PayrollDetails WHERE PayrollRunId IN (SELECT Id FROM PayrollRuns WHERE Year=@y AND Month=@m)",
                        new SQLiteParameter("@y", _year), new SQLiteParameter("@m", _month));
                    Exec(conn, "DELETE FROM PayrollRuns WHERE Year=@y AND Month=@m",
                        new SQLiteParameter("@y", _year), new SQLiteParameter("@m", _month));

                    // â”€â”€ Auto-generate recurring bonus entries for this period â”€â”€
                    AutoApplyRecurringBonuses(conn, _year, _month);

                    // Create new run
                    Exec(conn, "INSERT INTO PayrollRuns (Year,Month,RunDate,Status) VALUES(@y,@m,@d,'Generated')",
                        new SQLiteParameter("@y", _year),
                        new SQLiteParameter("@m", _month),
                        new SQLiteParameter("@d", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")));

                    long runId;
                    using (SQLiteCommand cmd = new SQLiteCommand("SELECT last_insert_rowid()", conn))
                        runId = (long)cmd.ExecuteScalar();

                    // Get all active employees
                    DataTable emps;
                    using (SQLiteCommand cmd = new SQLiteCommand(
                        "SELECT Id, BasicSalary, IsResident FROM Employees WHERE EmployeeStatus='Active'", conn))
                    using (SQLiteDataAdapter da = new SQLiteDataAdapter(cmd))
                    { emps = new DataTable(); da.Fill(emps); }

                    // â”€â”€ Load configurable statutory rates via Rules Engine â”€â”€
                    StatutoryRuleSet ruleSet = StatutoryRulesEngine.LoadForPeriod(conn, _year, _month);

                    int negNetCount = 0;

                    // â”€â”€ Build current period string for adjustment ledger matching â”€â”€
                    string currentPeriod = _year + "/" + _month.ToString("D2");

                    foreach (DataRow emp in emps.Rows)
                    {
                        int empId   = Convert.ToInt32(emp["Id"]);
                        double basic = Convert.ToDouble(emp["BasicSalary"]);
                        bool isResident = emp["IsResident"] != DBNull.Value && Convert.ToInt32(emp["IsResident"]) == 1;

                        // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
                        //  Use Unified Payroll Component Engine
                        // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
                        PayrollContext ctx = new PayrollContext
                        {
                            EmployeeId = empId,
                            BasicSalary = basic,
                            IsResident = isResident,
                            HourlyRate = basic / 176, // ~22 days * 8 hours
                            DaysWorked = 22,
                            OvertimeHours = 0
                        };

                        // Load department/position/group for tier resolution
                        using (SQLiteCommand eCmd = new SQLiteCommand(
                            "SELECT DepartmentId, PositionId, EmploymentType, GroupId FROM Employees WHERE Id=@id", conn))
                        {
                            eCmd.Parameters.Add(new SQLiteParameter("@id", empId));
                            using (SQLiteDataReader eRdr = eCmd.ExecuteReader())
                            {
                                if (eRdr.Read())
                                {
                                    ctx.DepartmentId = eRdr["DepartmentId"] != DBNull.Value
                                        ? (int?)Convert.ToInt32(eRdr["DepartmentId"]) : null;
                                    ctx.PositionId = eRdr["PositionId"] != DBNull.Value
                                        ? (int?)Convert.ToInt32(eRdr["PositionId"]) : null;
                                    ctx.EmploymentType = eRdr["EmploymentType"] != DBNull.Value
                                        ? eRdr["EmploymentType"].ToString() : "Permanent";
                                    ctx.GroupId = eRdr["GroupId"] != DBNull.Value
                                        ? (int?)Convert.ToInt32(eRdr["GroupId"]) : null;
                                }
                            }
                        }

                        PayrollResult pr = PayrollComponentEngine.CalculateEmployee(
                            conn, ctx, ruleSet, _year, _month, runId);

                        // Check if min-net-pay capping applied
                        double origNet = pr.Gross - (ruleSet.CalcNSSF(pr.Gross) + ruleSet.CalcPAYE(pr.Gross, ruleSet.CalcNSSF(pr.Gross), 0)
                                          + ruleSet.CalcSHIF(pr.Gross) + ruleSet.CalcHousingLevy(pr.Gross));
                        if (pr.NetSalary > origNet - 0.01) { /* no capping */ }
                        else negNetCount++;

                        // â”€â”€ Insert detail row â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
                        Exec(conn,
                            @"INSERT INTO PayrollDetails
                              (PayrollRunId,EmployeeId,Basic,Overtime,HouseAllow,LeaveAllow,MedAllow,
                               OtherAllow,Bonus,Gross,NSSF,PAYE,SHIF,HousingLevy,Advance,ElecWater,Loan,StaffUnion,
                               OtherDed,TotalDed,NetSalary)
                              VALUES(@rid,@eid,@basic,@ot,@ha,@la,@ma,@oa,@bonus,@gross,
                                     @nssf,@paye,@shif,@hl,@adv,@ew,@loan,@su,@od,@td,@net)",
                            new SQLiteParameter("@rid",   runId),
                            new SQLiteParameter("@eid",   empId),
                            new SQLiteParameter("@basic", pr.Basic),
                            new SQLiteParameter("@ot",    pr.Overtime),
                            new SQLiteParameter("@ha",    pr.HouseAllow),
                            new SQLiteParameter("@la",    pr.LeaveAllow),
                            new SQLiteParameter("@ma",    pr.MedAllow),
                            new SQLiteParameter("@oa",    pr.OtherAllow),
                            new SQLiteParameter("@bonus", pr.Bonus),
                            new SQLiteParameter("@gross", pr.Gross),
                            new SQLiteParameter("@nssf",  pr.NSSF),
                            new SQLiteParameter("@paye",  pr.PAYE),
                            new SQLiteParameter("@shif",  pr.SHIF),
                            new SQLiteParameter("@hl",    pr.HousingLevy),
                            new SQLiteParameter("@adv",   pr.Advance),
                            new SQLiteParameter("@ew",    pr.ElecWater),
                            new SQLiteParameter("@loan",  pr.Loan),
                            new SQLiteParameter("@su",    pr.StaffUnion),
                            new SQLiteParameter("@od",    pr.OtherDed),
                            new SQLiteParameter("@td",    pr.TotalDed),
                            new SQLiteParameter("@net",   pr.NetSalary));

                        // â”€â”€ Store per-category breakdown for audit trail â”€â”€
                        long detailId;
                        using (SQLiteCommand dIdCmd = new SQLiteCommand("SELECT last_insert_rowid()", conn))
                            detailId = (long)dIdCmd.ExecuteScalar();

                        // Earnings breakdown
                        foreach (ResolvedComponent rc in pr.EarningsBreakdown)
                        {
                            Exec(conn,
                                @"INSERT INTO PayrollDetailCategories
                                  (PayrollDetailId, CategoryId, CategoryType, CategoryName, Amount, SourceTable, SourceId, ResolutionSource, FormulaTrace)
                                  VALUES(@pdid, @cid, @ctype, @cname, @amt, @src, @sid, @rsrc, @trace)",
                                new SQLiteParameter("@pdid", detailId),
                                new SQLiteParameter("@cid", rc.CategoryId),
                                new SQLiteParameter("@ctype", rc.CategoryType),
                                new SQLiteParameter("@cname", rc.Name + " [" + rc.CalcMode + "]"),
                                new SQLiteParameter("@amt", rc.Amount),
                                new SQLiteParameter("@src", rc.SourceTable ?? (object)DBNull.Value),
                                new SQLiteParameter("@sid", rc.SourceId.HasValue ? (object)rc.SourceId.Value : DBNull.Value),
                                new SQLiteParameter("@rsrc", rc.ResolutionSource ?? (object)DBNull.Value),
                                new SQLiteParameter("@trace", rc.FormulaExplanation ?? (object)DBNull.Value));
                        }

                        // Deduction breakdown
                        foreach (ResolvedComponent rc in pr.DeductionBreakdown)
                        {
                            Exec(conn,
                                @"INSERT INTO PayrollDetailCategories
                                  (PayrollDetailId, CategoryId, CategoryType, CategoryName, Amount, SourceTable, SourceId, ResolutionSource, FormulaTrace)
                                  VALUES(@pdid, @cid, @ctype, @cname, @amt, @src, @sid, @rsrc, @trace)",
                                new SQLiteParameter("@pdid", detailId),
                                new SQLiteParameter("@cid", rc.CategoryId),
                                new SQLiteParameter("@ctype", rc.CategoryType),
                                new SQLiteParameter("@cname", rc.Name + " [" + rc.CalcMode + "]"),
                                new SQLiteParameter("@amt", rc.Amount),
                                new SQLiteParameter("@src", rc.SourceTable ?? (object)DBNull.Value),
                                new SQLiteParameter("@sid", rc.SourceId.HasValue ? (object)rc.SourceId.Value : DBNull.Value),
                                new SQLiteParameter("@rsrc", rc.ResolutionSource ?? (object)DBNull.Value),
                                new SQLiteParameter("@trace", rc.FormulaExplanation ?? (object)DBNull.Value));
                        }

                        // Also record statutory deductions + financial items in breakdown
                        if (pr.NSSF > 0)
                            Exec(conn, @"INSERT INTO PayrollDetailCategories (PayrollDetailId, CategoryType, CategoryName, Amount, SourceTable)
                                         VALUES(@pdid, 'Statutory', 'NSSF', @amt, 'StatutoryRules')",
                                new SQLiteParameter("@pdid", detailId), new SQLiteParameter("@amt", pr.NSSF));
                        if (pr.PAYE > 0)
                            Exec(conn, @"INSERT INTO PayrollDetailCategories (PayrollDetailId, CategoryType, CategoryName, Amount, SourceTable)
                                         VALUES(@pdid, 'Statutory', 'PAYE', @amt, 'StatutoryRules')",
                                new SQLiteParameter("@pdid", detailId), new SQLiteParameter("@amt", pr.PAYE));
                        if (pr.SHIF > 0)
                            Exec(conn, @"INSERT INTO PayrollDetailCategories (PayrollDetailId, CategoryType, CategoryName, Amount, SourceTable)
                                         VALUES(@pdid, 'Statutory', 'SHIF', @amt, 'StatutoryRules')",
                                new SQLiteParameter("@pdid", detailId), new SQLiteParameter("@amt", pr.SHIF));
                        if (pr.HousingLevy > 0)
                            Exec(conn, @"INSERT INTO PayrollDetailCategories (PayrollDetailId, CategoryType, CategoryName, Amount, SourceTable)
                                         VALUES(@pdid, 'Statutory', 'Housing Levy', @amt, 'StatutoryRules')",
                                new SQLiteParameter("@pdid", detailId), new SQLiteParameter("@amt", pr.HousingLevy));
                        if (pr.Advance > 0)
                            Exec(conn, @"INSERT INTO PayrollDetailCategories (PayrollDetailId, CategoryType, CategoryName, Amount, SourceTable)
                                         VALUES(@pdid, 'Deduction', 'Advance', @amt, 'Advances')",
                                new SQLiteParameter("@pdid", detailId), new SQLiteParameter("@amt", pr.Advance));
                        if (pr.Loan > 0)
                            Exec(conn, @"INSERT INTO PayrollDetailCategories (PayrollDetailId, CategoryType, CategoryName, Amount, SourceTable)
                                         VALUES(@pdid, 'Deduction', 'Loan', @amt, 'Loans')",
                                new SQLiteParameter("@pdid", detailId), new SQLiteParameter("@amt", pr.Loan));
                        if (pr.Bonus > 0)
                            Exec(conn, @"INSERT INTO PayrollDetailCategories (PayrollDetailId, CategoryType, CategoryName, Amount, SourceTable)
                                         VALUES(@pdid, 'Bonus', 'Bonus Total', @amt, 'Bonuses')",
                                new SQLiteParameter("@pdid", detailId), new SQLiteParameter("@amt", pr.Bonus));
                    }

                    // â”€â”€ Audit trail â”€â”€
                    DatabaseHelper.LogAudit(conn, "PayrollGenerated", "PayrollRuns", (int)runId,
                        null, null, _year, _month, null, null,
                        "Generated payroll for " + emps.Rows.Count + " employee(s)");

                    tx.Commit();
                    LoadGrid((int)runId);
                    _lblStatus.Text = "Payroll generated for " + emps.Rows.Count + " employee(s).";

                    if (negNetCount > 0)
                    {
                        MessageBox.Show(negNetCount + " employee(s) had voluntary deductions capped to ensure minimum net pay (" +
                            (ruleSet.MinNetPayPercent * 100) + "% of gross).\n\nReview payroll details for accuracy.",
                            "Deduction Cap Applied", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error generating payroll:\r\n" + ex.Message, "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ================================================================
        //  CONFIGURABLE TAX CALCULATIONS
        // ================================================================

        /// <summary>NSSF: Tier I (rate of first tier1Cap) + Tier II (rate of next up to tier2Cap).</summary>
        public static double CalcNSSF(double gross, double tier1Cap, double tier2Cap, double rate)
        {
            double tier1 = Math.Min(gross, tier1Cap) * rate;
            double tier2 = Math.Max(0, Math.Min(gross, tier2Cap) - tier1Cap) * rate;
            return Math.Round(tier1 + tier2, 2);
        }

        public static double CalcNSSFTier1(double gross, double tier1Cap, double rate)
        {
            return Math.Round(Math.Min(gross, tier1Cap) * rate, 2);
        }

        public static double CalcNSSFTier2(double gross, double tier1Cap, double tier2Cap, double rate)
        {
            return Math.Round(Math.Max(0, Math.Min(gross, tier2Cap) - tier1Cap) * rate, 2);
        }

        /// <summary>SHIF: rate * gross pay.</summary>
        public static double CalcSHIF(double gross, double rate)
        {
            return Math.Round(gross * rate, 2);
        }

        /// <summary>
        /// PAYE: Taxable = Gross - NSSF. Apply progressive bands, then subtract personal relief.
        /// </summary>
        public static double CalcPAYE(double gross, double nssf, double[] bandWidths, double[] bandRates, double relief)
        {
            double taxable = gross - nssf;
            if (taxable <= 0) return 0;

            double tax = 0;
            double remaining = taxable;
            for (int i = 0; i < bandRates.Length; i++)
            {
                if (remaining <= 0) break;
                double bandAmt = (i < bandWidths.Length) ? bandWidths[i] : remaining;
                double slice   = Math.Min(remaining, bandAmt);
                tax += slice * bandRates[i];
                remaining -= slice;
            }

            tax -= relief;
            if (tax < 0) tax = 0;
            return Math.Round(tax, 2);
        }

        /// <summary>Calculates tax using PAYE bands WITHOUT subtracting personal relief.</summary>
        public static double CalcTaxBeforeRelief(double taxableIncome, double[] bandWidths, double[] bandRates)
        {
            if (taxableIncome <= 0) return 0;
            double tax = 0;
            double remaining = taxableIncome;
            for (int i = 0; i < bandRates.Length; i++)
            {
                if (remaining <= 0) break;
                double bandAmt = (i < bandWidths.Length) ? bandWidths[i] : remaining;
                double slice   = Math.Min(remaining, bandAmt);
                tax += slice * bandRates[i];
                remaining -= slice;
            }
            return Math.Round(tax, 2);
        }

        /// <summary>Calculates NHIF contribution from graduated scale brackets.</summary>
        public static double CalcNHIF(double gross, double[] bracketUpTo, double[] bracketAmount)
        {
            for (int i = 0; i < bracketUpTo.Length; i++)
            {
                if (gross <= bracketUpTo[i])
                    return bracketAmount[i];
            }
            return bracketAmount.Length > 0 ? bracketAmount[bracketAmount.Length - 1] : 0;
        }

        /// <summary>Loads PAYE band widths from SystemSettings.</summary>
        public static double[] LoadPayeBandWidths()
        {
            return new double[] {
                DatabaseHelper.GetSetting("PAYE", "Band1Width", 24000),
                DatabaseHelper.GetSetting("PAYE", "Band2Width", 8333),
                DatabaseHelper.GetSetting("PAYE", "Band3Width", 467667),
                DatabaseHelper.GetSetting("PAYE", "Band4Width", 300000)
            };
        }

        /// <summary>Loads PAYE band rates from SystemSettings.</summary>
        public static double[] LoadPayeBandRates()
        {
            return new double[] {
                DatabaseHelper.GetSetting("PAYE", "Band1Rate", 0.10),
                DatabaseHelper.GetSetting("PAYE", "Band2Rate", 0.25),
                DatabaseHelper.GetSetting("PAYE", "Band3Rate", 0.30),
                DatabaseHelper.GetSetting("PAYE", "Band4Rate", 0.325),
                DatabaseHelper.GetSetting("PAYE", "Band5Rate", 0.35)
            };
        }

        /// <summary>Loads NHIF graduated scale from SystemSettings.</summary>
        public static void LoadNHIFScale(out double[] upTo, out double[] amount)
        {
            System.Collections.Generic.List<double> uList = new System.Collections.Generic.List<double>();
            System.Collections.Generic.List<double> aList = new System.Collections.Generic.List<double>();
            for (int i = 1; i <= 30; i++)
            {
                string num = i.ToString("D2");
                double u = DatabaseHelper.GetSetting("NHIF", "Scale" + num + "_UpTo", -1);
                double a = DatabaseHelper.GetSetting("NHIF", "Scale" + num + "_Amount", -1);
                if (u < 0 || a < 0) break;
                uList.Add(u);
                aList.Add(a);
            }
            upTo   = uList.ToArray();
            amount = aList.ToArray();
        }

        // ================================================================
        //  CATEGORY AMOUNT HELPERS
        // ================================================================

        /// <summary>
        /// Gets the total amount for an employee's assigned categories of a given type.
        /// If itemName is null, returns total for all items of that type.
        /// If itemName is specified, returns only that item's amount.
        /// Falls back to PresumedValue for SelectedByDefault categories if employee has no override.
        /// </summary>
        private static double GetCategorySum(SQLiteConnection conn, int empId, string catType, string itemName)
        {
            string sql;
            SQLiteParameter[] parms;

            if (itemName != null)
            {
                // Specific category item â€” check EmployeeCategories first, then fall back to default
                sql = @"SELECT COALESCE(
                          (SELECT ec.Amount FROM EmployeeCategories ec
                           INNER JOIN PayrollCategories pc ON ec.CategoryId = pc.Id
                           WHERE ec.EmployeeId=@eid AND pc.CategoryType=@ct AND pc.Name=@n AND pc.Discontinued=0),
                          (SELECT pc.PresumedValue FROM PayrollCategories pc
                           WHERE pc.CategoryType=@ct AND pc.Name=@n AND pc.SelectedByDefault=1 AND pc.Discontinued=0),
                          0)";
                parms = new[]
                {
                    new SQLiteParameter("@eid", empId),
                    new SQLiteParameter("@ct", catType),
                    new SQLiteParameter("@n", itemName)
                };
            }
            else
            {
                // Total for all items of this type
                sql = @"SELECT COALESCE(
                          (SELECT SUM(COALESCE(ec.Amount, pc.PresumedValue))
                           FROM PayrollCategories pc
                           LEFT JOIN EmployeeCategories ec ON ec.CategoryId = pc.Id AND ec.EmployeeId=@eid
                           WHERE pc.CategoryType=@ct AND pc.Discontinued=0
                             AND (ec.Id IS NOT NULL OR pc.SelectedByDefault=1)),
                          0)";
                parms = new[]
                {
                    new SQLiteParameter("@eid", empId),
                    new SQLiteParameter("@ct", catType)
                };
            }

            using (SQLiteCommand cmd = new SQLiteCommand(sql, conn))
            {
                cmd.Parameters.AddRange(parms);
                object result = cmd.ExecuteScalar();
                return (result != null && result != DBNull.Value) ? Convert.ToDouble(result) : 0;
            }
        }

        // â”€â”€ SQL exec helper using existing connection â”€â”€â”€â”€â”€â”€
        private static void Exec(SQLiteConnection conn, string sql, params SQLiteParameter[] parms)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(sql, conn))
            {
                if (parms != null) cmd.Parameters.AddRange(parms);
                cmd.ExecuteNonQuery();
            }
        }

        // ================================================================
        //  REVERSE PREVIOUS BALANCES (safe regeneration)
        // ================================================================
        /// <summary>
        /// Reverses advance and loan balance changes from a previous payroll run
        /// for the same period, preventing double-deduction on regeneration.
        /// </summary>
        private static void ReversePreviousBalances(SQLiteConnection conn, int year, int month)
        {
            // Find previous run ID for this period
            long prevRunId = -1;
            using (SQLiteCommand cmd = new SQLiteCommand(
                "SELECT Id FROM PayrollRuns WHERE Year=@y AND Month=@m", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@y", year));
                cmd.Parameters.Add(new SQLiteParameter("@m", month));
                object val = cmd.ExecuteScalar();
                if (val != null && val != DBNull.Value) prevRunId = Convert.ToInt64(val);
            }
            if (prevRunId < 0) return;

            // Reverse advance payments â€” restore balances
            using (SQLiteCommand cmd = new SQLiteCommand(
                "SELECT AdvanceId, Amount FROM AdvancePayments WHERE PayrollRunId=@rid", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@rid", prevRunId));
                using (SQLiteDataReader rdr = cmd.ExecuteReader())
                {
                    while (rdr.Read())
                    {
                        int advId = Convert.ToInt32(rdr["AdvanceId"]);
                        double amt = Convert.ToDouble(rdr["Amount"]);
                        Exec(conn, "UPDATE Advances SET BalanceRemaining = BalanceRemaining + @amt, Status='Active' WHERE Id=@id",
                            new SQLiteParameter("@amt", amt),
                            new SQLiteParameter("@id", advId));
                    }
                }
            }

            // Reverse loan payments â€” restore balances
            using (SQLiteCommand cmd = new SQLiteCommand(
                "SELECT LoanId, Amount FROM LoanPayments WHERE PayrollRunId=@rid", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@rid", prevRunId));
                using (SQLiteDataReader rdr = cmd.ExecuteReader())
                {
                    while (rdr.Read())
                    {
                        int loanId = Convert.ToInt32(rdr["LoanId"]);
                        double amt = Convert.ToDouble(rdr["Amount"]);
                        Exec(conn, "UPDATE Loans SET BalanceRemaining = BalanceRemaining + @amt, Status='Active' WHERE Id=@id",
                            new SQLiteParameter("@amt", amt),
                            new SQLiteParameter("@id", loanId));
                    }
                }
            }

            // Delete recurring bonus entries that were auto-generated for this period
            Exec(conn, @"DELETE FROM Bonuses WHERE Year=@y AND Month=@m AND AppliedBy='RecurringAuto'",
                new SQLiteParameter("@y", year),
                new SQLiteParameter("@m", month));

            // Reverse ledger-based loan/advance balance changes
            string periodStr = year + "/" + month.ToString("D2");
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"SELECT SourceId, Amount FROM PayrollAdjustmentLog
                  WHERE PayrollRunId=@rid AND SourceTable='EmployeePayrollAdjustments'
                    AND (AdjustmentType='Ledger_Loan' OR AdjustmentType='Ledger_Advance')", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@rid", prevRunId));
                using (SQLiteDataReader rdr = cmd.ExecuteReader())
                {
                    while (rdr.Read())
                    {
                        int adjId = Convert.ToInt32(rdr["SourceId"]);
                        double amt = Convert.ToDouble(rdr["Amount"]);
                        Exec(conn,
                            "UPDATE EmployeePayrollAdjustments SET RemainingBalance = RemainingBalance + @amt, Active=1 WHERE Id=@id",
                            new SQLiteParameter("@amt", amt),
                            new SQLiteParameter("@id", adjId));
                    }
                }
            }
        }

        // ================================================================
        //  AUTO-APPLY RECURRING BONUSES
        // ================================================================
        /// <summary>
        /// Creates one-time Bonus entries for each applicable recurring bonus schedule.
        /// </summary>
        private static void AutoApplyRecurringBonuses(SQLiteConnection conn, int year, int month)
        {
            // Get all active recurring bonuses that are due for this period
            DataTable recurring;
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"SELECT * FROM RecurringBonuses
                  WHERE Status='Active'
                    AND (NextEffectiveYear < @y OR (NextEffectiveYear = @y AND NextEffectiveMonth <= @m))
                    AND (EndYear IS NULL OR EndYear > @y OR (EndYear = @y AND EndMonth >= @m))", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@y", year));
                cmd.Parameters.Add(new SQLiteParameter("@m", month));
                using (SQLiteDataAdapter da = new SQLiteDataAdapter(cmd))
                { recurring = new DataTable(); da.Fill(recurring); }
            }

            foreach (DataRow rb in recurring.Rows)
            {
                int recId = Convert.ToInt32(rb["Id"]);
                bool allStaff = Convert.ToInt32(rb["AllStaff"]) == 1;
                double amount = Convert.ToDouble(rb["Amount"]);
                string bonusType = rb["BonusType"].ToString();
                string reason = rb["Reason"] != DBNull.Value ? rb["Reason"].ToString() : "Recurring bonus";
                int? empId = rb["EmployeeId"] != DBNull.Value ? (int?)Convert.ToInt32(rb["EmployeeId"]) : null;

                if (allStaff)
                {
                    // Apply to all active employees
                    DataTable emps;
                    using (SQLiteCommand eCmd = new SQLiteCommand(
                        "SELECT Id, BasicSalary FROM Employees WHERE EmployeeStatus='Active'", conn))
                    using (SQLiteDataAdapter da = new SQLiteDataAdapter(eCmd))
                    { emps = new DataTable(); da.Fill(emps); }

                    foreach (DataRow emp in emps.Rows)
                    {
                        int eid = Convert.ToInt32(emp["Id"]);
                        double bonusAmt = amount;
                        if (bonusType == "Percentage")
                            bonusAmt = Math.Round(Convert.ToDouble(emp["BasicSalary"]) * amount / 100.0, 2);

                        InsertRecurringBonusEntry(conn, eid, bonusType, bonusAmt, reason, year, month, recId);
                    }
                }
                else if (empId.HasValue)
                {
                    double bonusAmt = amount;
                    if (bonusType == "Percentage")
                    {
                        object basicObj;
                        using (SQLiteCommand sCmd = new SQLiteCommand("SELECT BasicSalary FROM Employees WHERE Id=@id", conn))
                        {
                            sCmd.Parameters.Add(new SQLiteParameter("@id", empId.Value));
                            basicObj = sCmd.ExecuteScalar();
                        }
                        double basic = (basicObj != null && basicObj != DBNull.Value) ? Convert.ToDouble(basicObj) : 0;
                        bonusAmt = Math.Round(basic * amount / 100.0, 2);
                    }

                    InsertRecurringBonusEntry(conn, empId.Value, bonusType, bonusAmt, reason, year, month, recId);
                }

                // Advance next effective period
                AdvanceNextRecurringPeriod(conn, recId, rb["Frequency"].ToString(), year, month);
            }
        }

        private static void InsertRecurringBonusEntry(SQLiteConnection conn, int empId, string bonusType,
            double amount, string reason, int year, int month, int recurringId)
        {
            // Check for existing entry (avoid duplicates)
            using (SQLiteCommand chk = new SQLiteCommand(
                @"SELECT Id FROM Bonuses WHERE EmployeeId=@eid AND Year=@yr AND Month=@mo AND AppliedBy='RecurringAuto'", conn))
            {
                chk.Parameters.Add(new SQLiteParameter("@eid", empId));
                chk.Parameters.Add(new SQLiteParameter("@yr", year));
                chk.Parameters.Add(new SQLiteParameter("@mo", month));
                object dup = chk.ExecuteScalar();
                if (dup != null && dup != DBNull.Value) return;
            }

            Exec(conn,
                @"INSERT INTO Bonuses (EmployeeId, BonusType, Amount, Reason, Year, Month, BonusDate,
                  ScheduledDate, Approved, AppliedBy, CreatedAt)
                  VALUES(@eid, @bt, @amt, @reason, @yr, @mo, @dt, @sd, 1, 'RecurringAuto', @now)",
                new SQLiteParameter("@eid", empId),
                new SQLiteParameter("@bt", bonusType),
                new SQLiteParameter("@amt", amount),
                new SQLiteParameter("@reason", reason + " (Recurring #" + recurringId + ")"),
                new SQLiteParameter("@yr", year),
                new SQLiteParameter("@mo", month),
                new SQLiteParameter("@dt", DateTime.Now.ToString("yyyy-MM-dd")),
                new SQLiteParameter("@sd", year + "-" + month.ToString("D2") + "-01"),
                new SQLiteParameter("@now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")));
        }

        private static void AdvanceNextRecurringPeriod(SQLiteConnection conn, int recId, string frequency, int curYear, int curMonth)
        {
            int nextYear = curYear;
            int nextMonth = curMonth;

            switch (frequency)
            {
                case "Monthly":
                    nextMonth++;
                    if (nextMonth > 12) { nextMonth = 1; nextYear++; }
                    break;
                case "Quarterly":
                    nextMonth += 3;
                    if (nextMonth > 12) { nextMonth -= 12; nextYear++; }
                    break;
                case "Yearly":
                    nextYear++;
                    break;
                default:
                    nextMonth++;
                    if (nextMonth > 12) { nextMonth = 1; nextYear++; }
                    break;
            }

            // Check if past end date â€” deactivate
            Exec(conn,
                @"UPDATE RecurringBonuses SET NextEffectiveYear=@ny, NextEffectiveMonth=@nm,
                  Status = CASE WHEN EndYear IS NOT NULL AND (@ny > EndYear OR (@ny = EndYear AND @nm > EndMonth)) THEN 'Completed' ELSE Status END
                  WHERE Id=@id",
                new SQLiteParameter("@ny", nextYear),
                new SQLiteParameter("@nm", nextMonth),
                new SQLiteParameter("@id", recId));
        }

        // ================================================================
        //  CATEGORY BREAKDOWN DETAIL
        // ================================================================
        private void ShowCategoryBreakdown()
        {
            if (_grid.CurrentRow == null)
            {
                MessageBox.Show("Please select an employee row first.", "Info",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            object detailIdObj = _grid.CurrentRow.Cells["Id"].Value;
            if (detailIdObj == null || detailIdObj == DBNull.Value) return;
            int detailId = Convert.ToInt32(detailIdObj);

            string empName = _grid.CurrentRow.Cells.Count > 1
                ? (_grid.CurrentRow.Cells["Employee"].Value != null ? _grid.CurrentRow.Cells["Employee"].Value.ToString() : "")
                : "";

            DataTable dt = DatabaseHelper.Query(
                @"SELECT CategoryType AS 'Type', CategoryName AS 'Category',
                         Amount,
                         COALESCE(ResolutionSource, '') AS 'Source Layer',
                         COALESCE(FormulaTrace, '') AS 'Formula',
                         COALESCE(SourceTable, 'PayrollCategories') AS 'Source Table'
                  FROM PayrollDetailCategories
                  WHERE PayrollDetailId = @did
                  ORDER BY CategoryType, CategoryName",
                new SQLiteParameter("@did", detailId));

            if (dt.Rows.Count == 0)
            {
                MessageBox.Show("No category breakdown available for this record.\n" +
                    "Regenerate payroll to capture per-category details.", "Info",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            Form dlg = new Form
            {
                Text = "Payroll Breakdown â€” " + empName,
                Size = new Size(620, 400),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.Sizable,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = new Font("Tahoma", 9F)
            };

            DataGridView grd = new DataGridView { Dock = DockStyle.Fill };
            ConfigPage.ApplyGridStyle(grd);
            grd.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
            grd.Font = new Font("Tahoma", 9F);
            grd.DataSource = dt;

            if (grd.Columns.Contains("Amount"))
                grd.Columns["Amount"].DefaultCellStyle.Format = "N2";

            Panel btnBar = new Panel { Dock = DockStyle.Bottom, Height = 45 };
            Button btnExport = new Button
            {
                Text = "Export Excel", Location = new Point(10, 8), Size = new Size(100, 30),
                FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(33, 115, 70),
                ForeColor = Color.White, Font = new Font("Tahoma", 9F, FontStyle.Bold)
            };
            btnExport.FlatAppearance.BorderSize = 0;
            btnExport.Click += delegate
            {
                ConfigPage.ExportExcel(dt, "Payroll Breakdown", empName,
                    "Breakdown_" + empName.Replace(" ", "_") + ".xls", dlg);
            };
            Button btnClose = new Button
            {
                Text = "Close", DialogResult = DialogResult.Cancel,
                Location = new Point(500, 8), Size = new Size(80, 30), FlatStyle = FlatStyle.Flat
            };
            btnBar.Controls.AddRange(new Control[] { btnExport, btnClose });

            dlg.Controls.Add(grd);
            dlg.Controls.Add(btnBar);
            dlg.CancelButton = btnClose;
            dlg.ShowDialog(FindForm());
        }

        // ================================================================
        //  CALCULATION TRACE (per-employee debugging view)
        // ================================================================
        private void ShowCalculationTrace()
        {
            if (_grid.CurrentRow == null)
            {
                MessageBox.Show("Please select an employee row first.", "Info",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            object detailIdObj = _grid.CurrentRow.Cells["Id"].Value;
            if (detailIdObj == null || detailIdObj == DBNull.Value) return;
            int detailId = Convert.ToInt32(detailIdObj);

            string empName = _grid.CurrentRow.Cells.Count > 1
                ? (_grid.CurrentRow.Cells["Employee"].Value != null ? _grid.CurrentRow.Cells["Employee"].Value.ToString() : "")
                : "";

            DataTable dt = DatabaseHelper.Query(
                @"SELECT CategoryType AS 'Type',
                         CategoryName AS 'Component',
                         Amount AS 'Resolved',
                         COALESCE(ResolutionSource, '-') AS 'Source',
                         COALESCE(FormulaTrace, '-') AS 'Calculation Trace',
                         COALESCE(SourceTable, '-') AS 'Source Table'
                  FROM PayrollDetailCategories
                  WHERE PayrollDetailId = @did
                  ORDER BY CategoryType, Amount DESC, CategoryName",
                new SQLiteParameter("@did", detailId));

            if (dt.Rows.Count == 0)
            {
                MessageBox.Show("No trace data available.\nRegenerate payroll to capture calculation traces.", "Info",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            Form dlg = new Form
            {
                Text = "Calculation Breakdown \u2014 " + empName,
                Size = new Size(900, 520),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.Sizable,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = new Font("Tahoma", 9F)
            };

            // Header label explaining what this view shows
            Label lblInfo = new Label
            {
                Text = "This trace shows exactly where each component value comes from.\n" +
                       "Source: Employee Package = per-employee override | Group Rule = payroll group | Category Default = system template",
                Dock = DockStyle.Top, Height = 40,
                Font = new Font("Tahoma", 8.5F),
                ForeColor = Color.FromArgb(80, 60, 40),
                Padding = new Padding(8, 4, 8, 4),
                BackColor = Color.FromArgb(255, 250, 240)
            };

            DataGridView grd = new DataGridView { Dock = DockStyle.Fill };
            ConfigPage.ApplyGridStyle(grd);
            grd.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
            grd.Font = new Font("Tahoma", 8.5F);
            grd.DataSource = dt;

            if (grd.Columns.Contains("Resolved"))
                grd.Columns["Resolved"].DefaultCellStyle.Format = "N2";

            // Color-code by source
            grd.CellFormatting += delegate(object s, DataGridViewCellFormattingEventArgs e)
            {
                if (grd.Columns[e.ColumnIndex].Name == "Source" && e.Value != null)
                {
                    string val = e.Value.ToString();
                    if (val.Contains("Employee"))
                    {
                        e.CellStyle.ForeColor = Color.FromArgb(46, 125, 50);
                        e.CellStyle.Font = new Font("Tahoma", 8.5F, FontStyle.Bold);
                    }
                    else if (val.Contains("Group"))
                    {
                        e.CellStyle.ForeColor = Color.FromArgb(43, 87, 151);
                        e.CellStyle.Font = new Font("Tahoma", 8.5F, FontStyle.Bold);
                    }
                    else if (val.Contains("Category"))
                    {
                        e.CellStyle.ForeColor = Color.FromArgb(120, 80, 50);
                    }
                }
                // Highlight zero values in red
                if (grd.Columns[e.ColumnIndex].Name == "Resolved" && e.Value != null)
                {
                    double amt;
                    if (double.TryParse(e.Value.ToString(), out amt) && amt == 0)
                    {
                        e.CellStyle.ForeColor = Color.FromArgb(180, 60, 40);
                        e.CellStyle.Font = new Font("Tahoma", 8.5F, FontStyle.Italic);
                    }
                }
            };

            Panel btnBar = new Panel { Dock = DockStyle.Bottom, Height = 45 };
            Button btnExport = new Button
            {
                Text = "Export Excel", Location = new Point(10, 8), Size = new Size(100, 30),
                FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(33, 115, 70),
                ForeColor = Color.White, Font = new Font("Tahoma", 9F, FontStyle.Bold)
            };
            btnExport.FlatAppearance.BorderSize = 0;
            btnExport.Click += delegate
            {
                ConfigPage.ExportExcel(dt, "Calculation Trace", empName,
                    "Trace_" + empName.Replace(" ", "_") + ".xls", dlg);
            };
            Button btnClose = new Button
            {
                Text = "Close", DialogResult = DialogResult.Cancel,
                Location = new Point(780, 8), Size = new Size(80, 30), FlatStyle = FlatStyle.Flat
            };
            btnBar.Controls.AddRange(new Control[] { btnExport, btnClose });

            dlg.Controls.Add(grd);
            dlg.Controls.Add(lblInfo);
            dlg.Controls.Add(btnBar);
            dlg.CancelButton = btnClose;
            dlg.ShowDialog(FindForm());
        }

        // ================================================================
        //  APPROVE PAYROLL
        // ================================================================
        private void ApprovePayroll()
        {
            if (MessageBox.Show(
                "Approve payroll for " + _monthName + " " + _year + "?\r\n\r\n" +
                "Once approved, the payroll will be locked and cannot be regenerated without un-approving.\r\n" +
                "A snapshot of all statutory rules will be frozen for audit purposes.",
                "Confirm Approval", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            try
            {
                using (SQLiteConnection conn = DatabaseHelper.GetConnection())
                {
                    // Get run ID
                    object runIdObj = null;
                    using (SQLiteCommand cmd = new SQLiteCommand(
                        "SELECT Id FROM PayrollRuns WHERE Year=@y AND Month=@m", conn))
                    {
                        cmd.Parameters.Add(new SQLiteParameter("@y", _year));
                        cmd.Parameters.Add(new SQLiteParameter("@m", _month));
                        runIdObj = cmd.ExecuteScalar();
                    }

                    if (runIdObj == null || runIdObj == DBNull.Value)
                    {
                        MessageBox.Show("No payroll run found for this period.", "Error",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }

                    long runId = Convert.ToInt64(runIdObj);

                    // Approve
                    using (SQLiteCommand cmd = new SQLiteCommand(
                        "UPDATE PayrollRuns SET Status='Approved' WHERE Id=@id", conn))
                    {
                        cmd.Parameters.Add(new SQLiteParameter("@id", runId));
                        cmd.ExecuteNonQuery();
                    }

                    // â”€â”€ Snapshot: freeze all statutory rules used for this payroll â”€â”€
                    StatutoryRuleSet ruleSet = StatutoryRulesEngine.LoadForPeriod(conn, _year, _month);
                    StatutoryRulesEngine.SaveSnapshot(conn, runId, ruleSet);

                    // Freeze the version used (mark as Frozen so it cannot be edited)
                    using (SQLiteCommand cmd = new SQLiteCommand(
                        @"UPDATE StatutoryRuleVersions SET Status='Frozen', ApprovedBy=@user, ApprovedAt=@ts
                          WHERE Id=@id AND Status<>'Frozen'", conn))
                    {
                        cmd.Parameters.Add(new SQLiteParameter("@user", AppSession.DisplayName));
                        cmd.Parameters.Add(new SQLiteParameter("@ts", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")));
                        cmd.Parameters.Add(new SQLiteParameter("@id", ruleSet.VersionId));
                        cmd.ExecuteNonQuery();
                    }

                    // â”€â”€ Auto-create Active version for next period â”€â”€
                    // This prevents the "no Active version" gap that caused PAYE=0
                    try
                    {
                        int nextMonth = _month + 1;
                        int nextYear = _year;
                        if (nextMonth > 12) { nextMonth = 1; nextYear++; }
                        string nextPeriod = nextYear + "/" + nextMonth.ToString("D2");

                        // Check if an Active version already exists for the next period
                        object existingActive = null;
                        using (SQLiteCommand chkCmd = new SQLiteCommand(
                            "SELECT Id FROM StatutoryRuleVersions WHERE Status='Active' LIMIT 1", conn))
                        {
                            existingActive = chkCmd.ExecuteScalar();
                        }

                        if (existingActive == null || existingActive == DBNull.Value)
                        {
                            StatutoryRulesEngine.CloneVersion(conn, ruleSet.VersionId, nextPeriod,
                                "Active", "Auto carry-forward after approval of " + _monthName + " " + _year);
                        }
                    }
                    catch { /* non-critical â€” will be handled on next LoadForPeriod */ }

                    DatabaseHelper.LogAudit(conn, "PayrollApproved", "PayrollRuns", (int)runId,
                        null, null, _year, _month, null,
                        "RuleVersion=" + ruleSet.VersionId,
                        "Approved payroll for " + _monthName + " " + _year + ". Rules snapshot saved.",
                        AppSession.DisplayName);
                }

                _btnGenerate.Enabled = false;
                _btnApprove.Visible = false;
                _lblStatus.Text = "Payroll APPROVED. Locked from re-generation. Rules snapshot saved.";
                _lblStatus.ForeColor = Color.FromArgb(46, 125, 50);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error approving payroll:\r\n" + ex.Message, "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ================================================================
        //  STATUTORY CALCULATOR
        // ================================================================
        private void OpenStatutoryCalculator()
        {
            using (StatutoryCalculatorForm form = new StatutoryCalculatorForm(_year, _month))
                form.ShowDialog(this.FindForm());
        }

        // ================================================================
        //  BANK FILE EXPORT
        // ================================================================
        private void ExportBankFile()
        {
            object runId = DatabaseHelper.Scalar(
                "SELECT Id FROM PayrollRuns WHERE Year=@y AND Month=@m",
                new SQLiteParameter("@y", _year),
                new SQLiteParameter("@m", _month));
            if (runId == null || runId == DBNull.Value)
            {
                MessageBox.Show("No payroll generated for this period.", "Info",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            BankExportHelper.ExportBankFile(Convert.ToInt32(runId), _year, _monthName, this);
        }

        private static int MonthIndex(string name)
        {
            string[] months = { "January","February","March","April","May","June",
                                "July","August","September","October","November","December" };
            for (int i = 0; i < months.Length; i++)
                if (months[i].Equals(name, StringComparison.OrdinalIgnoreCase)) return i + 1;
            return 1;
        }

        // ================================================================
        //  PAYE EXPLANATION (band-by-band transparency)
        // ================================================================
        private void ShowPAYEExplanation()
        {
            if (_grid.CurrentRow == null)
            {
                MessageBox.Show("Please select an employee row first.", "Info",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            object detailIdObj = _grid.CurrentRow.Cells["Id"].Value;
            if (detailIdObj == null || detailIdObj == DBNull.Value) return;

            string empName = _grid.CurrentRow.Cells.Count > 1
                ? (_grid.CurrentRow.Cells["Employee"].Value != null ? _grid.CurrentRow.Cells["Employee"].Value.ToString() : "")
                : "";

            // Read the stored gross and NSSF for this employee
            DataTable detail = DatabaseHelper.Query(
                "SELECT Gross, NSSF, PAYE, HouseAllow, LeaveAllow, MedAllow, OtherAllow, Overtime, Basic, Bonus FROM PayrollDetails WHERE Id=@id",
                new SQLiteParameter("@id", Convert.ToInt32(detailIdObj)));

            if (detail.Rows.Count == 0) return;

            double gross = Convert.ToDouble(detail.Rows[0]["Gross"]);
            double nssf = Convert.ToDouble(detail.Rows[0]["NSSF"]);
            double paye = Convert.ToDouble(detail.Rows[0]["PAYE"]);
            double basic = Convert.ToDouble(detail.Rows[0]["Basic"]);
            double houseAllow = Convert.ToDouble(detail.Rows[0]["HouseAllow"]);
            double leaveAllow = Convert.ToDouble(detail.Rows[0]["LeaveAllow"]);
            double medAllow = Convert.ToDouble(detail.Rows[0]["MedAllow"]);
            double otherAllow = Convert.ToDouble(detail.Rows[0]["OtherAllow"]);
            double overtime = Convert.ToDouble(detail.Rows[0]["Overtime"]);
            double bonus = Convert.ToDouble(detail.Rows[0]["Bonus"]);

            // Build comprehensive explanation
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine("â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•");
            sb.AppendLine("  PAYROLL CALCULATION BREAKDOWN â€” " + empName);
            sb.AppendLine("  Period: " + _monthName + " " + _year);
            sb.AppendLine("â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•");
            sb.AppendLine();

            sb.AppendLine("â”€â”€ EARNINGS â”€â”€");
            sb.AppendLine("  Basic Salary:         " + basic.ToString("N2"));
            if (houseAllow > 0) sb.AppendLine("  House Allowance:      " + houseAllow.ToString("N2"));
            if (leaveAllow > 0) sb.AppendLine("  Leave Allowance:      " + leaveAllow.ToString("N2"));
            if (medAllow > 0)   sb.AppendLine("  Medical Allowance:    " + medAllow.ToString("N2"));
            if (otherAllow > 0) sb.AppendLine("  Other Allowances:     " + otherAllow.ToString("N2"));
            if (overtime > 0)   sb.AppendLine("  Overtime:             " + overtime.ToString("N2"));
            if (bonus > 0)      sb.AppendLine("  Bonus:                " + bonus.ToString("N2"));
            sb.AppendLine("                        â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€");
            sb.AppendLine("  GROSS EARNINGS:       " + gross.ToString("N2"));
            sb.AppendLine();

            // PAYE band-by-band breakdown
            sb.AppendLine(KenyanPayrollDefaults.FormatPAYEExplanation(gross, nssf));
            sb.AppendLine();

            sb.AppendLine("â”€â”€ STORED VALUE â”€â”€");
            sb.AppendLine("  PAYE (as generated):  " + paye.ToString("N2"));
            double expectedPaye = KenyanPayrollDefaults.CalcPAYE(gross, nssf);
            if (Math.Abs(paye - expectedPaye) > 0.01)
            {
                sb.AppendLine("  PAYE (expected):      " + expectedPaye.ToString("N2"));
                sb.AppendLine("  âš  DISCREPANCY DETECTED â€” regenerate payroll to fix");
            }
            else
            {
                sb.AppendLine("  âœ“ PAYE matches expected calculation");
            }

            // Show in dialog
            Form dlg = new Form
            {
                Text = "PAYE Calculation Detail â€” " + empName,
                Size = new Size(600, 620),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.Sizable,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = new Font("Tahoma", 9F)
            };

            TextBox txt = new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ReadOnly = true,
                ScrollBars = ScrollBars.Both, Font = new Font("Consolas", 9.5F),
                BackColor = Color.FromArgb(252, 250, 248),
                ForeColor = Color.FromArgb(40, 20, 5),
                WordWrap = false,
                Text = sb.ToString()
            };

            Panel btnBar = new Panel { Dock = DockStyle.Bottom, Height = 45 };
            Button btnClose = new Button
            {
                Text = "Close", DialogResult = DialogResult.Cancel,
                Location = new Point(490, 8), Size = new Size(80, 30), FlatStyle = FlatStyle.Flat
            };
            btnBar.Controls.Add(btnClose);

            dlg.Controls.Add(txt);
            dlg.Controls.Add(btnBar);
            dlg.CancelButton = btnClose;
            dlg.ShowDialog(FindForm());
        }
    }
}

