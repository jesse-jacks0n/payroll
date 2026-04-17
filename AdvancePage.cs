using System;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.Windows.Forms;

namespace payroll
{
    /// <summary>
    /// Advance salary management page — issue, track balance, split repayment.
    /// </summary>
    public class AdvancePage : UserControl
    {
        private DataGridView _grid;
        private Label _lblStatus;

        private static readonly Color ClrDark = Color.FromArgb(88, 24, 10);
        private static readonly Color ClrBg   = Color.FromArgb(255, 247, 243);

        public AdvancePage() { Build(); LoadData(); }

        private void Build()
        {
            BackColor = ClrBg;
            Padding   = new Padding(10);

            Label title = new Label
            {
                Text = "Salary Advances", Dock = DockStyle.Fill, Height = 40,
                Font = new Font("Tahoma", 16F, FontStyle.Bold),
                ForeColor = ClrDark, TextAlign = ContentAlignment.BottomLeft
            };

            Button btnHelp = ConfigPage.MakeHelpButton("Salary Advances",
                "Issue and track salary advance payments to employees.\n\n" +
                "BUTTONS:\n" +
                "\u2022 Issue — Give a salary advance to an employee\n" +
                "\u2022 Edit — Modify advance details\n" +
                "\u2022 Delete — Remove an advance record\n" +
                "\u2022 Excel / Print — Export or print the advances list\n\n" +
                "HOW IT WORKS:\n" +
                "\u2022 Advances can be split over multiple repayment months\n" +
                "\u2022 Balance tracking shows amount remaining\n" +
                "\u2022 Advances are deducted from payroll automatically\n" +
                "\u2022 Maximum advance limit is configurable in System Settings");

            Panel titleBar = new Panel { Dock = DockStyle.Top, Height = 40 };
            titleBar.Controls.Add(title);
            titleBar.Controls.Add(btnHelp);

            Label desc = new Label
            {
                Text = "Issue salary advances with automatic repayment tracking. Split repayment over multiple months.",
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(100, 60, 40),
                Dock = DockStyle.Top, Height = 24
            };

            Panel sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(140, 42, 18) };
            Panel bar = new Panel { Dock = DockStyle.Top, Height = 45 };

            Button btnAdd = ConfigPage.MakeToolbarButton("Issue", ConfigPage.IconPlus(), 0);
            btnAdd.Size = new Size(95, 30);
            btnAdd.Click += delegate { DoAdd(); };

            Button btnEdit = ConfigPage.MakeToolbarButton("Edit", ConfigPage.IconPencil(), 100);
            btnEdit.Click += delegate { DoEdit(); };

            Button btnExcel = ConfigPage.MakeToolbarButton("Excel", ConfigPage.IconExcel(), 190);
            btnExcel.Size = new Size(75, 30);
            btnExcel.BackColor = Color.FromArgb(33, 115, 70);
            btnExcel.Click += delegate
            {
                ConfigPage.ExportExcel(_grid.DataSource as DataTable,
                    "Advances Report", "All Advances", "Advances.xls", this);
            };

            Button btnHistory = ConfigPage.MakeToolbarButton("Payments", ConfigPage.IconDoc(), 270);
            btnHistory.Size = new Size(105, 30);
            btnHistory.BackColor = Color.FromArgb(100, 80, 60);
            btnHistory.Click += delegate { DoViewPayments(); };

            _lblStatus = new Label
            {
                Location = new Point(400, 14), AutoSize = true,
                Font = new Font("Tahoma", 9F, FontStyle.Italic),
                ForeColor = Color.FromArgb(120, 80, 50)
            };

            bar.Controls.AddRange(new Control[] { btnAdd, btnEdit, btnExcel, btnHistory, _lblStatus });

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
                @"SELECT a.Id, p.PersonName AS 'Employee', e.StaffNo AS 'Staff No',
                         a.Amount AS 'Original', a.BalanceRemaining AS 'Balance',
                         a.RepayMonths AS 'Months', a.MonthlyDeduction AS 'Monthly Ded',
                         CASE WHEN a.MonthlyDeduction > 0 AND a.BalanceRemaining > 0
                              THEN CAST(CEIL(a.BalanceRemaining / a.MonthlyDeduction) AS INTEGER)
                              ELSE 0 END AS 'Remaining',
                         a.IssueDate AS 'Issued', a.Status, a.Reason,
                         CASE WHEN a.Status='Active' AND a.BalanceRemaining > 0 THEN 'Next payroll' ELSE '—' END AS 'Next Effect'
                  FROM Advances a
                  INNER JOIN Employees e ON a.EmployeeId = e.Id
                  INNER JOIN Persons p ON e.PersonId = p.Id
                  ORDER BY a.Status ASC, a.IssueDate DESC");

            ConfigPage.AddIndexColumn(dt);
            _grid.DataSource = dt;

            if (_grid.Columns.Contains("#"))
            { _grid.Columns["#"].Width = 35; _grid.Columns["#"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None; }
            if (_grid.Columns.Contains("Id"))
                _grid.Columns["Id"].Visible = false;

            string[] fmtCols = { "Original", "Balance", "Monthly Ded" };
            foreach (string col in fmtCols)
                if (_grid.Columns.Contains(col))
                    _grid.Columns[col].DefaultCellStyle.Format = "N2";

            _lblStatus.Text = dt.Rows.Count + " advance record(s).";
        }

        private void DoAdd()
        {
            using (AdvanceForm f = new AdvanceForm())
                if (f.ShowDialog(FindForm()) == DialogResult.OK) LoadData();
        }

        private void DoEdit()
        {
            if (_grid.CurrentRow == null) return;
            int id = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            using (AdvanceForm f = new AdvanceForm(id))
                if (f.ShowDialog(FindForm()) == DialogResult.OK) LoadData();
        }

        private void DoViewPayments()
        {
            if (_grid.CurrentRow == null) return;
            int id = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            string emp = _grid.CurrentRow.Cells["Employee"].Value.ToString();

            DataTable dt = DatabaseHelper.Query(
                @"SELECT ap.Id, ap.Amount, ap.BalanceAfter AS 'Balance After',
                         ap.PaymentDate AS 'Date', ap.PaymentType AS 'Type', ap.Notes
                  FROM AdvancePayments ap
                  WHERE ap.AdvanceId=@aid
                  ORDER BY ap.PaymentDate DESC",
                new SQLiteParameter("@aid", id));

            if (dt.Rows.Count == 0)
            {
                MessageBox.Show("No payment history found for this advance.", "Info",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            ConfigPage.AddIndexColumn(dt);

            Form dlg = new Form
            {
                Text = "Advance Payment History — " + emp,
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
                ConfigPage.ExportExcel(dt, "Advance Payments", emp,
                    "AdvancePayments_" + emp.Replace(" ", "_") + ".xls", dlg);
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
    //  ADVANCE FORM — Issue/Edit salary advance
    // ═══════════════════════════════════════════════════════════
    public class AdvanceForm : Form
    {
        private ComboBox _cmbEmployee;
        private TextBox _txtAmount, _txtReason;
        private NumericUpDown _nudMonths;
        private Label _lblMonthlyDed;
        private readonly int _editId = -1;

        private static readonly Color ClrDark = Color.FromArgb(88, 24, 10);

        public AdvanceForm() { Build(); }
        public AdvanceForm(int id) { _editId = id; Build(); LoadRecord(); Text = "Edit Advance"; }

        private void Build()
        {
            Text = "Issue Salary Advance";
            Size = new Size(480, 340);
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

            Lbl(content, "Amount *", lx, y);
            _txtAmount = new TextBox { Location = new Point(cx, y), Width = 150, Text = "0" };
            _txtAmount.TextChanged += delegate { UpdateMonthlyDed(); };
            content.Controls.Add(_txtAmount);
            y += rh;

            Lbl(content, "Repay Months *", lx, y);
            _nudMonths = new NumericUpDown { Location = new Point(cx, y), Width = 80, Minimum = 1, Maximum = 24, Value = 1 };
            _nudMonths.ValueChanged += delegate { UpdateMonthlyDed(); };
            content.Controls.Add(_nudMonths);
            y += rh;

            Lbl(content, "Monthly Deduction", lx, y);
            _lblMonthlyDed = new Label
            {
                Location = new Point(cx, y + 3), AutoSize = true,
                Font = new Font("Tahoma", 10F, FontStyle.Bold),
                ForeColor = Color.FromArgb(180, 60, 40)
            };
            content.Controls.Add(_lblMonthlyDed);
            y += rh;

            Lbl(content, "Reason", lx, y);
            _txtReason = new TextBox { Location = new Point(cx, y), Width = cw, Height = 45, Multiline = true };
            content.Controls.Add(_txtReason);

            Controls.Add(content);
            UpdateMonthlyDed();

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

        private void UpdateMonthlyDed()
        {
            double amt;
            if (double.TryParse(_txtAmount.Text.Trim(), out amt) && amt > 0 && _nudMonths.Value > 0)
                _lblMonthlyDed.Text = (amt / (double)_nudMonths.Value).ToString("N2") + " / month";
            else
                _lblMonthlyDed.Text = "0.00 / month";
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
                "SELECT * FROM Advances WHERE Id=@id", new SQLiteParameter("@id", _editId));
            if (dt.Rows.Count == 0) return;
            DataRow r = dt.Rows[0];

            int empId = Convert.ToInt32(r["EmployeeId"]);
            for (int i = 0; i < _cmbEmployee.Items.Count; i++)
            {
                CItem ci = _cmbEmployee.Items[i] as CItem;
                if (ci != null && ci.Id == empId) { _cmbEmployee.SelectedIndex = i; break; }
            }

            _txtAmount.Text = Convert.ToDouble(r["Amount"]).ToString("0.##");
            _nudMonths.Value = Convert.ToInt32(r["RepayMonths"]);
            _txtReason.Text = r["Reason"].ToString();
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            CItem sel = _cmbEmployee.SelectedItem as CItem;
            if (sel == null || sel.Id == 0)
            { MessageBox.Show("Please select an employee.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            double amount;
            if (!double.TryParse(_txtAmount.Text.Trim(), out amount) || amount <= 0)
            { MessageBox.Show("Amount must be a positive number.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            int months = (int)_nudMonths.Value;
            double monthlyDed = Math.Round(amount / months, 2);

            // Validate max advance
            double maxPct = DatabaseHelper.GetSetting("PayrollConfig", "AdvanceMaxPercent", 0.30);
            object basicObj = DatabaseHelper.Scalar("SELECT BasicSalary FROM Employees WHERE Id=@id",
                new SQLiteParameter("@id", sel.Id));
            double basicSalary = (basicObj != null && basicObj != DBNull.Value) ? Convert.ToDouble(basicObj) : 0;

            // Check total outstanding advances
            object outstandingObj = DatabaseHelper.Scalar(
                "SELECT COALESCE(SUM(BalanceRemaining), 0) FROM Advances WHERE EmployeeId=@eid AND Status='Active'",
                new SQLiteParameter("@eid", sel.Id));
            double outstanding = (outstandingObj != null && outstandingObj != DBNull.Value) ? Convert.ToDouble(outstandingObj) : 0;

            if (basicSalary > 0 && (outstanding + amount) > basicSalary * maxPct)
            {
                MessageBox.Show("Total advances would exceed maximum (" + (maxPct * 100) + "% of basic salary).\n" +
                    "Current outstanding: " + outstanding.ToString("N2") + "\nMax allowed: " + (basicSalary * maxPct).ToString("N2"),
                    "Limit Exceeded", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                if (_editId < 0)
                {
                    DatabaseHelper.NonQuery(
                        @"INSERT INTO Advances (EmployeeId, Amount, BalanceRemaining, IssueDate, RepayMonths,
                          MonthlyDeduction, Reason, AppliedBy, Status, CreatedAt)
                          VALUES(@eid, @amt, @bal, @dt, @mo, @md, @reason, @admin, 'Active', @now)",
                        new SQLiteParameter("@eid", sel.Id),
                        new SQLiteParameter("@amt", amount),
                        new SQLiteParameter("@bal", amount),
                        new SQLiteParameter("@dt", DateTime.Now.ToString("yyyy-MM-dd")),
                        new SQLiteParameter("@mo", months),
                        new SQLiteParameter("@md", monthlyDed),
                        new SQLiteParameter("@reason", _txtReason.Text.Trim()),
                        new SQLiteParameter("@admin", "Admin"),
                        new SQLiteParameter("@now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")));

                    DatabaseHelper.LogAudit("AdvanceIssued", "Advances", null, sel.Id, amount, null, null,
                        null, "Months=" + months + ",Monthly=" + monthlyDed, _txtReason.Text.Trim());
                }
                else
                {
                    DatabaseHelper.NonQuery(
                        @"UPDATE Advances SET Amount=@amt, BalanceRemaining=@bal, RepayMonths=@mo,
                          MonthlyDeduction=@md, Reason=@reason WHERE Id=@id",
                        new SQLiteParameter("@amt", amount),
                        new SQLiteParameter("@bal", amount),
                        new SQLiteParameter("@mo", months),
                        new SQLiteParameter("@md", monthlyDed),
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

