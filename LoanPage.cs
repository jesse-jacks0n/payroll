using System;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.Windows.Forms;

namespace payroll
{
    /// <summary>
    /// Loan management page — create loans, track repayment, support prepayment and suspension.
    /// </summary>
    public class LoanPage : UserControl
    {
        private DataGridView _grid;
        private Label _lblStatus;

        private static readonly Color ClrDark = Color.FromArgb(88, 24, 10);
        private static readonly Color ClrBg   = Color.FromArgb(255, 247, 243);

        public LoanPage() { Build(); LoadData(); }

        private void Build()
        {
            BackColor = ClrBg;
            Padding   = new Padding(10);

            Label title = new Label
            {
                Text = "Loan Management", Dock = DockStyle.Fill, Height = 40,
                Font = new Font("Tahoma", 16F, FontStyle.Bold),
                ForeColor = ClrDark, TextAlign = ContentAlignment.BottomLeft
            };

            Button btnHelp = ConfigPage.MakeHelpButton("Loan Management",
                "Manage employee loans with repayment tracking.\n\n" +
                "BUTTONS:\n" +
                "\u2022 Add Loan — Create a new loan for an employee\n" +
                "\u2022 Edit — Modify loan details\n" +
                "\u2022 Suspend — Pause/resume loan deductions\n" +
                "\u2022 Prepay — Make an early payment to reduce the balance\n" +
                "\u2022 Payments — View payment history for the selected loan\n" +
                "\u2022 Excel / Print — Export or print the loan list\n\n" +
                "HOW IT WORKS:\n" +
                "\u2022 Monthly installments deducted automatically from payroll\n" +
                "\u2022 Interest rate applied to original loan amount\n" +
                "\u2022 Suspended loans skip payroll deduction\n" +
                "\u2022 Fully repaid loans marked as Completed");

            Panel titleBar = new Panel { Dock = DockStyle.Top, Height = 40 };
            titleBar.Controls.Add(title);
            titleBar.Controls.Add(btnHelp);

            Label desc = new Label
            {
                Text = "Manage employee loans with repayment schedules, interest, prepayment, and suspension.",
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(100, 60, 40),
                Dock = DockStyle.Top, Height = 24
            };

            Panel sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(140, 42, 18) };
            Panel bar = new Panel { Dock = DockStyle.Top, Height = 45 };

            Button btnAdd = ConfigPage.MakeToolbarButton("Add", ConfigPage.IconPlus(), 0);
            btnAdd.Size = new Size(100, 30);
            btnAdd.Click += delegate { DoAdd(); };

            Button btnEdit = ConfigPage.MakeToolbarButton("Edit", ConfigPage.IconPencil(), 105);
            btnEdit.Click += delegate { DoEdit(); };

            Button btnSuspend = ConfigPage.MakeToolbarButton("Suspend", ConfigPage.IconTag(), 195);
            btnSuspend.Size = new Size(100, 30);
            btnSuspend.BackColor = Color.FromArgb(230, 126, 34);
            btnSuspend.Click += delegate { DoSuspend(); };

            Button btnPrepay = ConfigPage.MakeToolbarButton("Prepay", ConfigPage.IconExport(), 300);
            btnPrepay.Size = new Size(90, 30);
            btnPrepay.BackColor = Color.FromArgb(46, 125, 50);
            btnPrepay.Click += delegate { DoPrepay(); };

            Button btnHistory = ConfigPage.MakeToolbarButton("Payments", ConfigPage.IconDoc(), 395);
            btnHistory.Size = new Size(105, 30);
            btnHistory.BackColor = Color.FromArgb(100, 80, 60);
            btnHistory.Click += delegate { DoViewPayments(); };

            Button btnExcel = ConfigPage.MakeToolbarButton("Excel", ConfigPage.IconExcel(), 505);
            btnExcel.Size = new Size(75, 30);
            btnExcel.BackColor = Color.FromArgb(33, 115, 70);
            btnExcel.Click += delegate
            {
                ConfigPage.ExportExcel(_grid.DataSource as DataTable,
                    "Loans Report", "All Loans", "Loans.xls", this);
            };

            _lblStatus = new Label
            {
                Location = new Point(590, 14), AutoSize = true,
                Font = new Font("Tahoma", 9F, FontStyle.Italic),
                ForeColor = Color.FromArgb(120, 80, 50)
            };

            bar.Controls.AddRange(new Control[] { btnAdd, btnEdit, btnSuspend, btnPrepay, btnHistory, btnExcel, _lblStatus });

            _grid = new DataGridView();
            ConfigPage.ApplyGridStyle(_grid);
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
            _grid.Font = new Font("Tahoma", 9F);
            _grid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            { if (e.RowIndex >= 0) DoEdit(); };

            Controls.Add(_grid);
            Controls.Add(bar);
            Controls.Add(sep);
            Controls.Add(desc);
            Controls.Add(titleBar);
        }

        private void LoadData()
        {
            DataTable dt = DatabaseHelper.Query(
                @"SELECT l.Id, p.PersonName AS 'Employee', e.StaffNo AS 'Staff No',
                         l.PrincipalAmount AS 'Principal', l.InterestRate AS 'Rate %',
                         l.TermMonths AS 'Term', l.MonthlyInstallment AS 'Installment',
                         l.BalanceRemaining AS 'Balance', l.StartDate AS 'Start',
                         CASE WHEN l.MonthlyInstallment > 0 AND l.BalanceRemaining > 0
                              THEN CAST(CEIL(l.BalanceRemaining / l.MonthlyInstallment) AS INTEGER)
                              ELSE 0 END AS 'Months Left',
                         l.Status,
                         CASE l.Suspended WHEN 1 THEN 'Yes' ELSE 'No' END AS 'Suspended',
                         CASE WHEN l.Status='Active' AND l.Suspended=0 AND l.BalanceRemaining > 0 THEN 'Next payroll' ELSE '—' END AS 'Next Effect'
                  FROM Loans l
                  INNER JOIN Employees e ON l.EmployeeId = e.Id
                  INNER JOIN Persons p ON e.PersonId = p.Id
                  ORDER BY l.Status ASC, l.StartDate DESC");

            ConfigPage.AddIndexColumn(dt);
            _grid.DataSource = dt;

            if (_grid.Columns.Contains("#"))
            { _grid.Columns["#"].Width = 35; _grid.Columns["#"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None; }
            if (_grid.Columns.Contains("Id"))
                _grid.Columns["Id"].Visible = false;

            string[] fmtCols = { "Principal", "Installment", "Balance" };
            foreach (string col in fmtCols)
                if (_grid.Columns.Contains(col))
                    _grid.Columns[col].DefaultCellStyle.Format = "N2";

            _lblStatus.Text = dt.Rows.Count + " loan(s).";
        }

        private void DoAdd()
        {
            using (LoanForm f = new LoanForm())
                if (f.ShowDialog(FindForm()) == DialogResult.OK) LoadData();
        }

        private void DoEdit()
        {
            if (_grid.CurrentRow == null) return;
            int id = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            using (LoanForm f = new LoanForm(id))
                if (f.ShowDialog(FindForm()) == DialogResult.OK) LoadData();
        }

        private void DoSuspend()
        {
            if (_grid.CurrentRow == null) return;
            int id = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            string emp = _grid.CurrentRow.Cells["Employee"].Value.ToString();
            string suspended = _grid.CurrentRow.Cells["Suspended"].Value.ToString();

            bool isSuspended = suspended == "Yes";
            string action = isSuspended ? "Resume" : "Suspend";

            if (MessageBox.Show(action + " loan deductions for '" + emp + "'?", "Confirm",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                DatabaseHelper.NonQuery("UPDATE Loans SET Suspended=@s WHERE Id=@id",
                    new SQLiteParameter("@s", isSuspended ? 0 : 1),
                    new SQLiteParameter("@id", id));
                DatabaseHelper.LogAudit("Loan" + action + "d", "Loans", id, null, null, null, null,
                    null, null, action + "d loan for " + emp);
                LoadData();
            }
        }

        private void DoPrepay()
        {
            if (_grid.CurrentRow == null) return;
            int id = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            string emp = _grid.CurrentRow.Cells["Employee"].Value.ToString();
            double balance = Convert.ToDouble(_grid.CurrentRow.Cells["Balance"].Value);

            if (balance <= 0)
            { MessageBox.Show("This loan is fully repaid.", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }

            // Prompt for prepayment amount
            Form dlg = new Form
            {
                Text = "Prepayment — " + emp, Size = new Size(380, 180),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, MinimizeBox = false, BackColor = Color.White
            };

            Label lbl = new Label
            {
                Text = "Remaining balance: " + balance.ToString("N2") + "\nEnter prepayment amount:",
                Location = new Point(15, 15), AutoSize = true, Font = new Font("Tahoma", 9.5F)
            };
            TextBox txt = new TextBox { Location = new Point(15, 55), Width = 200, Text = balance.ToString("0.##") };
            Button ok = new Button
            {
                Text = "Pay", DialogResult = DialogResult.OK,
                Location = new Point(170, 95), Size = new Size(80, 30),
                FlatStyle = FlatStyle.Flat, BackColor = ClrDark, ForeColor = Color.White
            };
            ok.FlatAppearance.BorderSize = 0;
            Button cancel = new Button
            {
                Text = "Cancel", DialogResult = DialogResult.Cancel,
                Location = new Point(260, 95), Size = new Size(80, 30), FlatStyle = FlatStyle.Flat
            };
            dlg.Controls.AddRange(new Control[] { lbl, txt, ok, cancel });
            dlg.AcceptButton = ok; dlg.CancelButton = cancel;

            if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
            {
                double payAmt;
                if (!double.TryParse(txt.Text.Trim(), out payAmt) || payAmt <= 0 || payAmt > balance)
                {
                    MessageBox.Show("Invalid amount. Must be between 0 and " + balance.ToString("N2"),
                        "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                double newBal = balance - payAmt;
                DatabaseHelper.NonQuery(
                    "UPDATE Loans SET BalanceRemaining=@bal, Status=CASE WHEN @bal<=0 THEN 'Repaid' ELSE Status END WHERE Id=@id",
                    new SQLiteParameter("@bal", newBal),
                    new SQLiteParameter("@id", id));
                DatabaseHelper.NonQuery(
                    @"INSERT INTO LoanPayments (LoanId, Amount, BalanceAfter, PaymentDate, PaymentType, Notes)
                      VALUES(@lid, @amt, @bal, @dt, 'Prepayment', 'Manual prepayment')",
                    new SQLiteParameter("@lid", id),
                    new SQLiteParameter("@amt", payAmt),
                    new SQLiteParameter("@bal", newBal),
                    new SQLiteParameter("@dt", DateTime.Now.ToString("yyyy-MM-dd")));

                DatabaseHelper.LogAudit("LoanPrepayment", "Loans", id, null, payAmt, null, null,
                    "Balance=" + balance, "Balance=" + newBal, "Prepayment for " + emp);

                MessageBox.Show("Prepayment of " + payAmt.ToString("N2") + " applied.\nNew balance: " + newBal.ToString("N2"),
                    "Done", MessageBoxButtons.OK, MessageBoxIcon.Information);
                LoadData();
            }
        }

        private void DoViewPayments()
        {
            if (_grid.CurrentRow == null) return;
            int id = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            string emp = _grid.CurrentRow.Cells["Employee"].Value.ToString();

            DataTable dt = DatabaseHelper.Query(
                @"SELECT lp.Id, lp.Amount, lp.BalanceAfter AS 'Balance After',
                         lp.PaymentDate AS 'Date', lp.PaymentType AS 'Type', lp.Notes
                  FROM LoanPayments lp
                  WHERE lp.LoanId=@lid
                  ORDER BY lp.PaymentDate DESC",
                new SQLiteParameter("@lid", id));

            if (dt.Rows.Count == 0)
            {
                MessageBox.Show("No payment history found for this loan.", "Info",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            ConfigPage.AddIndexColumn(dt);

            Form dlg = new Form
            {
                Text = "Payment History — " + emp,
                Size = new Size(700, 420),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.Sizable,
                MinimizeBox = false, BackColor = Color.White
            };

            DataGridView grd = new DataGridView { Dock = DockStyle.Fill };
            ConfigPage.ApplyGridStyle(grd);
            grd.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
            grd.Font = new Font("Tahoma", 9F);
            grd.DataSource = dt;

            if (grd.Columns.Contains("Id"))
                grd.Columns["Id"].Visible = false;
            if (grd.Columns.Contains("Amount"))
                grd.Columns["Amount"].DefaultCellStyle.Format = "N2";
            if (grd.Columns.Contains("Balance After"))
                grd.Columns["Balance After"].DefaultCellStyle.Format = "N2";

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
                ConfigPage.ExportExcel(dt, "Loan Payments", emp, "LoanPayments_" + emp.Replace(" ", "_") + ".xls", dlg);
            };
            Button btnClose = new Button
            {
                Text = "Close", DialogResult = DialogResult.Cancel,
                Location = new Point(580, 8), Size = new Size(80, 30), FlatStyle = FlatStyle.Flat
            };
            btnBar.Controls.AddRange(new Control[] { btnExport, btnClose });

            dlg.Controls.Add(grd);
            dlg.Controls.Add(btnBar);
            dlg.CancelButton = btnClose;
            dlg.ShowDialog(FindForm());
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  LOAN FORM — Create/Edit loan
    // ═══════════════════════════════════════════════════════════
    public class LoanForm : Form
    {
        private ComboBox _cmbEmployee;
        private TextBox _txtPrincipal, _txtRate, _txtReason;
        private NumericUpDown _nudTerm;
        private Label _lblInstallment;
        private readonly int _editId = -1;

        private static readonly Color ClrDark = Color.FromArgb(88, 24, 10);

        public LoanForm() { Build(); }
        public LoanForm(int id) { _editId = id; Build(); LoadRecord(); Text = "Edit Loan"; }

        private void Build()
        {
            Text = "Create Loan";
            Size = new Size(480, 380);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            BackColor = Color.White;
            Font = new Font("Tahoma", 9.5F);

            Panel content = new Panel { Dock = DockStyle.Fill, Padding = new Padding(15) };
            int y = 10, lx = 10, cx = 145, cw = 280, rh = 32;

            Lbl(content, "Employee *", lx, y);
            _cmbEmployee = new ComboBox { Location = new Point(cx, y), Width = cw, DropDownStyle = ComboBoxStyle.DropDownList };
            FillEmployees();
            content.Controls.Add(_cmbEmployee);
            y += rh;

            Lbl(content, "Principal (KES) *", lx, y);
            _txtPrincipal = new TextBox { Location = new Point(cx, y), Width = 150, Text = "0" };
            _txtPrincipal.TextChanged += delegate { CalcInstallment(); };
            content.Controls.Add(_txtPrincipal);
            y += rh;

            Lbl(content, "Interest Rate %", lx, y);
            _txtRate = new TextBox { Location = new Point(cx, y), Width = 80, Text = "0" };
            _txtRate.TextChanged += delegate { CalcInstallment(); };
            content.Controls.Add(_txtRate);
            y += rh;

            Lbl(content, "Term (months) *", lx, y);
            _nudTerm = new NumericUpDown { Location = new Point(cx, y), Width = 80, Minimum = 1, Maximum = 120, Value = 12 };
            _nudTerm.ValueChanged += delegate { CalcInstallment(); };
            content.Controls.Add(_nudTerm);
            y += rh;

            Lbl(content, "Monthly Installment", lx, y);
            _lblInstallment = new Label
            {
                Location = new Point(cx, y + 3), AutoSize = true,
                Font = new Font("Tahoma", 10F, FontStyle.Bold),
                ForeColor = Color.FromArgb(180, 60, 40)
            };
            content.Controls.Add(_lblInstallment);
            y += rh;

            Lbl(content, "Reason", lx, y);
            _txtReason = new TextBox { Location = new Point(cx, y), Width = cw, Height = 45, Multiline = true };
            content.Controls.Add(_txtReason);

            Controls.Add(content);
            CalcInstallment();

            Panel bar = new Panel { Dock = DockStyle.Bottom, Height = 50, BackColor = Color.FromArgb(245, 240, 235) };
            Button btnSave = new Button
            {
                Text = "Save", Size = new Size(90, 32), Location = new Point(260, 9),
                FlatStyle = FlatStyle.Flat, BackColor = ClrDark, ForeColor = Color.White,
                Font = new Font("Tahoma", 9.5F, FontStyle.Bold)
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += BtnSave_Click;
            Button btnCancel = new Button
            {
                Text = "Cancel", Size = new Size(90, 32), Location = new Point(360, 9),
                FlatStyle = FlatStyle.Flat, DialogResult = DialogResult.Cancel
            };
            bar.Controls.AddRange(new Control[] { btnSave, btnCancel });
            Controls.Add(bar);
            AcceptButton = btnSave;
            CancelButton = btnCancel;
        }

        private void CalcInstallment()
        {
            double principal, rate;
            if (double.TryParse(_txtPrincipal.Text.Trim(), out principal) &&
                double.TryParse(_txtRate.Text.Trim(), out rate) &&
                principal > 0 && _nudTerm.Value > 0)
            {
                int term = (int)_nudTerm.Value;
                double totalInterest = principal * (rate / 100.0) * term / 12.0;
                double totalRepay = principal + totalInterest;
                double installment = Math.Round(totalRepay / term, 2);
                _lblInstallment.Text = installment.ToString("N2") + " / month (Total: " + totalRepay.ToString("N2") + ")";
            }
            else
            {
                _lblInstallment.Text = "0.00 / month";
            }
        }

        private void FillEmployees()
        {
            _cmbEmployee.Items.Clear();
            _cmbEmployee.Items.Add(new CItem(0, "-- Select --"));
            DataTable dt = DatabaseHelper.Query(
                @"SELECT e.Id, p.PersonName || ' (' || COALESCE(e.StaffNo,'') || ')' AS Display
                  FROM Employees e INNER JOIN Persons p ON e.PersonId = p.Id
                  WHERE e.EmployeeStatus='Active' ORDER BY p.PersonName");
            foreach (DataRow r in dt.Rows)
                _cmbEmployee.Items.Add(new CItem(Convert.ToInt32(r["Id"]), r["Display"].ToString()));
            _cmbEmployee.SelectedIndex = 0;
        }

        private void LoadRecord()
        {
            DataTable dt = DatabaseHelper.Query(
                "SELECT * FROM Loans WHERE Id=@id", new SQLiteParameter("@id", _editId));
            if (dt.Rows.Count == 0) return;
            DataRow r = dt.Rows[0];

            int empId = Convert.ToInt32(r["EmployeeId"]);
            for (int i = 0; i < _cmbEmployee.Items.Count; i++)
            {
                CItem ci = _cmbEmployee.Items[i] as CItem;
                if (ci != null && ci.Id == empId) { _cmbEmployee.SelectedIndex = i; break; }
            }

            _txtPrincipal.Text = Convert.ToDouble(r["PrincipalAmount"]).ToString("0.##");
            _txtRate.Text = Convert.ToDouble(r["InterestRate"]).ToString("0.##");
            _nudTerm.Value = Convert.ToInt32(r["TermMonths"]);
            _txtReason.Text = r["Reason"].ToString();
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            CItem sel = _cmbEmployee.SelectedItem as CItem;
            if (sel == null || sel.Id == 0)
            { MessageBox.Show("Please select an employee.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            double principal;
            if (!double.TryParse(_txtPrincipal.Text.Trim(), out principal) || principal <= 0)
            { MessageBox.Show("Principal must be a positive number.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            double rate = 0;
            double.TryParse(_txtRate.Text.Trim(), out rate);

            int term = (int)_nudTerm.Value;
            double totalInterest = principal * (rate / 100.0) * term / 12.0;
            double totalRepay = principal + totalInterest;
            double installment = Math.Round(totalRepay / term, 2);

            // Validate max loan repayment percentage
            double maxPct = DatabaseHelper.GetSetting("PayrollConfig", "LoanRepayMaxPercent", 0.40);
            object basicObj = DatabaseHelper.Scalar("SELECT BasicSalary FROM Employees WHERE Id=@id",
                new SQLiteParameter("@id", sel.Id));
            double basicSalary = (basicObj != null && basicObj != DBNull.Value) ? Convert.ToDouble(basicObj) : 0;

            // Check existing active loan installments
            object existInstObj = DatabaseHelper.Scalar(
                "SELECT COALESCE(SUM(MonthlyInstallment), 0) FROM Loans WHERE EmployeeId=@eid AND Status='Active' AND Id<>@xid",
                new SQLiteParameter("@eid", sel.Id),
                new SQLiteParameter("@xid", _editId > 0 ? _editId : -1));
            double existInstallments = (existInstObj != null && existInstObj != DBNull.Value) ? Convert.ToDouble(existInstObj) : 0;

            if (basicSalary > 0 && (existInstallments + installment) > basicSalary * maxPct)
            {
                MessageBox.Show("Total loan repayment would exceed " + (maxPct * 100) + "% of basic salary.\n" +
                    "Existing installments: " + existInstallments.ToString("N2") +
                    "\nMax allowed: " + (basicSalary * maxPct).ToString("N2"),
                    "Limit Exceeded", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                if (_editId < 0)
                {
                    DatabaseHelper.NonQuery(
                        @"INSERT INTO Loans (EmployeeId, PrincipalAmount, InterestRate, InterestType, TermMonths,
                          MonthlyInstallment, BalanceRemaining, StartDate, Status, Reason, AppliedBy, CreatedAt)
                          VALUES(@eid, @prin, @rate, 'Simple', @term, @inst, @bal, @dt, 'Active', @reason, @admin, @now)",
                        new SQLiteParameter("@eid", sel.Id),
                        new SQLiteParameter("@prin", principal),
                        new SQLiteParameter("@rate", rate),
                        new SQLiteParameter("@term", term),
                        new SQLiteParameter("@inst", installment),
                        new SQLiteParameter("@bal", totalRepay),
                        new SQLiteParameter("@dt", DateTime.Now.ToString("yyyy-MM-dd")),
                        new SQLiteParameter("@reason", _txtReason.Text.Trim()),
                        new SQLiteParameter("@admin", "Admin"),
                        new SQLiteParameter("@now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")));

                    DatabaseHelper.LogAudit("LoanCreated", "Loans", null, sel.Id, principal, null, null,
                        null, "Principal=" + principal + ",Rate=" + rate + ",Term=" + term, _txtReason.Text.Trim());
                }
                else
                {
                    DatabaseHelper.NonQuery(
                        @"UPDATE Loans SET PrincipalAmount=@prin, InterestRate=@rate, TermMonths=@term,
                          MonthlyInstallment=@inst, BalanceRemaining=@bal, Reason=@reason WHERE Id=@id",
                        new SQLiteParameter("@prin", principal),
                        new SQLiteParameter("@rate", rate),
                        new SQLiteParameter("@term", term),
                        new SQLiteParameter("@inst", installment),
                        new SQLiteParameter("@bal", totalRepay),
                        new SQLiteParameter("@reason", _txtReason.Text.Trim()),
                        new SQLiteParameter("@id", _editId));
                }

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static void Lbl(Panel p, string t, int x, int y)
        { p.Controls.Add(new Label { Text = t, Location = new Point(x, y + 3), AutoSize = true, Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(80, 40, 20) }); }
    }
}

