using System;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.Windows.Forms;

namespace payroll
{
    /// <summary>
    /// Union / SACCO membership management page — opt-in, opt-out, suspend, group operations.
    /// </summary>
    public class UnionPage : UserControl
    {
        private DataGridView _grid;
        private Label _lblStatus;

        private static readonly Color ClrDark = Color.FromArgb(88, 24, 10);
        private static readonly Color ClrBg   = Color.FromArgb(255, 247, 243);

        public UnionPage() { Build(); LoadData(); }

        private void Build()
        {
            BackColor = ClrBg;
            Padding   = new Padding(10);

            Label title = new Label
            {
                Text = "Union / SACCO Memberships", Dock = DockStyle.Fill, Height = 40,
                Font = new Font("Tahoma", 16F, FontStyle.Bold),
                ForeColor = ClrDark, TextAlign = ContentAlignment.BottomLeft
            };

            Button btnHelp = ConfigPage.MakeHelpButton("Union / SACCO Memberships",
                "Manage union and SACCO contribution memberships.\n\n" +
                "BUTTONS:\n" +
                "\u2022 Add — Enroll an employee in a union or SACCO\n" +
                "\u2022 Edit — Modify membership details\n" +
                "\u2022 Suspend — Pause contributions temporarily\n" +
                "\u2022 Opt Out — Remove membership completely\n" +
                "\u2022 Batch — Enroll all active employees at once\n" +
                "\u2022 Excel / Print — Export or print memberships\n\n" +
                "HOW IT WORKS:\n" +
                "\u2022 Supports fixed amount or percentage-based contributions\n" +
                "\u2022 Contributions deducted from payroll as voluntary deductions\n" +
                "\u2022 Suspended memberships skip payroll deduction");

            Panel titleBar = new Panel { Dock = DockStyle.Top, Height = 40 };
            titleBar.Controls.Add(title);
            titleBar.Controls.Add(btnHelp);

            Label desc = new Label
            {
                Text = "Manage union and SACCO contribution memberships. Supports fixed and percentage-based contributions.",
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(100, 60, 40),
                Dock = DockStyle.Top, Height = 24
            };

            Panel sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(140, 42, 18) };
            Panel bar = new Panel { Dock = DockStyle.Top, Height = 45 };

            Button btnAdd = ConfigPage.MakeToolbarButton("Add", ConfigPage.IconPlus(), 0);
            btnAdd.Click += delegate { DoAdd(); };

            Button btnEdit = ConfigPage.MakeToolbarButton("Edit", ConfigPage.IconPencil(), 90);
            btnEdit.Click += delegate { DoEdit(); };

            Button btnSuspend = ConfigPage.MakeToolbarButton("Suspend", ConfigPage.IconTag(), 180);
            btnSuspend.Size = new Size(100, 30);
            btnSuspend.BackColor = Color.FromArgb(230, 126, 34);
            btnSuspend.Click += delegate { DoToggleStatus(); };

            Button btnOptOut = ConfigPage.MakeToolbarButton("Opt Out", ConfigPage.IconTrash(), 285);
            btnOptOut.Size = new Size(100, 30);
            btnOptOut.BackColor = Color.FromArgb(180, 60, 40);
            btnOptOut.Click += delegate { DoOptOut(); };

            Button btnBatch = ConfigPage.MakeToolbarButton("Batch Add", ConfigPage.IconExport(), 390);
            btnBatch.Size = new Size(110, 30);
            btnBatch.BackColor = Color.FromArgb(43, 87, 151);
            btnBatch.Click += delegate { DoBatchAdd(); };

            Button btnExcel = ConfigPage.MakeToolbarButton("Excel", ConfigPage.IconExcel(), 505);
            btnExcel.Size = new Size(75, 30);
            btnExcel.BackColor = Color.FromArgb(33, 115, 70);
            btnExcel.Click += delegate
            {
                ConfigPage.ExportExcel(_grid.DataSource as DataTable,
                    "Union/SACCO Report", "All Memberships", "UnionMemberships.xls", this);
            };

            _lblStatus = new Label
            {
                Location = new Point(600, 14), AutoSize = true,
                Font = new Font("Tahoma", 9F, FontStyle.Italic),
                ForeColor = Color.FromArgb(120, 80, 50)
            };

            bar.Controls.AddRange(new Control[] { btnAdd, btnEdit, btnSuspend, btnOptOut, btnBatch, btnExcel, _lblStatus });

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
                @"SELECT u.Id, p.PersonName AS 'Employee', e.StaffNo AS 'Staff No',
                         u.UnionName AS 'Union/SACCO', u.ContribType AS 'Type',
                         u.MonthlyAmount AS 'Amount', u.Percentage AS 'Pct %',
                         u.StartDate AS 'Start', u.Status,
                         u.SourcePolicy AS 'Policy'
                  FROM UnionMemberships u
                  INNER JOIN Employees e ON u.EmployeeId = e.Id
                  INNER JOIN Persons p ON e.PersonId = p.Id
                  ORDER BY u.Status ASC, u.UnionName, p.PersonName");

            ConfigPage.AddIndexColumn(dt);
            _grid.DataSource = dt;

            if (_grid.Columns.Contains("#"))
            { _grid.Columns["#"].Width = 35; _grid.Columns["#"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None; }
            if (_grid.Columns.Contains("Id"))
                _grid.Columns["Id"].Visible = false;
            if (_grid.Columns.Contains("Amount"))
                _grid.Columns["Amount"].DefaultCellStyle.Format = "N2";

            _lblStatus.Text = dt.Rows.Count + " membership(s).";
        }

        private void DoAdd()
        {
            using (UnionForm f = new UnionForm())
                if (f.ShowDialog(FindForm()) == DialogResult.OK) LoadData();
        }

        private void DoEdit()
        {
            if (_grid.CurrentRow == null) return;
            int id = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            using (UnionForm f = new UnionForm(id))
                if (f.ShowDialog(FindForm()) == DialogResult.OK) LoadData();
        }

        private void DoToggleStatus()
        {
            if (_grid.CurrentRow == null) return;
            int id = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            string status = _grid.CurrentRow.Cells["Status"].Value.ToString();
            string emp = _grid.CurrentRow.Cells["Employee"].Value.ToString();

            string newStatus = status == "Active" ? "Suspended" : "Active";
            if (MessageBox.Show("Set membership for '" + emp + "' to " + newStatus + "?", "Confirm",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                DatabaseHelper.NonQuery("UPDATE UnionMemberships SET Status=@s WHERE Id=@id",
                    new SQLiteParameter("@s", newStatus),
                    new SQLiteParameter("@id", id));
                DatabaseHelper.LogAudit("UnionStatusChanged", "UnionMemberships", id, null, null, null, null,
                    "Status=" + status, "Status=" + newStatus, emp);
                LoadData();
            }
        }

        private void DoOptOut()
        {
            if (_grid.CurrentRow == null) return;
            int id = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            string emp = _grid.CurrentRow.Cells["Employee"].Value.ToString();

            if (MessageBox.Show("Mark '" + emp + "' as opted out?", "Confirm",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                DatabaseHelper.NonQuery(
                    "UPDATE UnionMemberships SET Status='OptedOut', EndDate=@dt WHERE Id=@id",
                    new SQLiteParameter("@dt", DateTime.Now.ToString("yyyy-MM-dd")),
                    new SQLiteParameter("@id", id));
                DatabaseHelper.LogAudit("UnionOptedOut", "UnionMemberships", id, null, null, null, null,
                    null, null, "Opted out: " + emp);
                LoadData();
            }
        }

        private void DoBatchAdd()
        {
            using (BatchUnionForm f = new BatchUnionForm())
                if (f.ShowDialog(FindForm()) == DialogResult.OK) LoadData();
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  UNION FORM — Add/Edit union membership
    // ═══════════════════════════════════════════════════════════
    public class UnionForm : Form
    {
        private ComboBox _cmbEmployee, _cmbType;
        private TextBox _txtUnionName, _txtAmount, _txtPct, _txtPolicy;
        private readonly int _editId = -1;

        private static readonly Color ClrDark = Color.FromArgb(88, 24, 10);

        public UnionForm() { Build(); }
        public UnionForm(int id) { _editId = id; Build(); LoadRecord(); Text = "Edit Membership"; }

        private void Build()
        {
            Text = "Add Union/SACCO Membership";
            Size = new Size(480, 360);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            BackColor = Color.White;
            Font = new Font("Tahoma", 9.5F);

            Panel content = new Panel { Dock = DockStyle.Fill, Padding = new Padding(15) };
            int y = 10, lx = 10, cx = 140, cw = 280, rh = 32;

            Lbl(content, "Employee *", lx, y);
            _cmbEmployee = new ComboBox { Location = new Point(cx, y), Width = cw, DropDownStyle = ComboBoxStyle.DropDownList };
            FillEmployees();
            content.Controls.Add(_cmbEmployee);
            y += rh;

            Lbl(content, "Union/SACCO *", lx, y);
            _txtUnionName = new TextBox { Location = new Point(cx, y), Width = cw };
            content.Controls.Add(_txtUnionName);
            y += rh;

            Lbl(content, "Contribution Type", lx, y);
            _cmbType = new ComboBox { Location = new Point(cx, y), Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbType.Items.AddRange(new object[] { "Fixed", "Percentage" });
            _cmbType.SelectedIndex = 0;
            content.Controls.Add(_cmbType);
            y += rh;

            Lbl(content, "Monthly Amount", lx, y);
            _txtAmount = new TextBox { Location = new Point(cx, y), Width = 120, Text = "0" };
            content.Controls.Add(_txtAmount);
            y += rh;

            Lbl(content, "Percentage (%)", lx, y);
            _txtPct = new TextBox { Location = new Point(cx, y), Width = 80, Text = "0" };
            content.Controls.Add(_txtPct);
            y += rh;

            Lbl(content, "Source Policy", lx, y);
            _txtPolicy = new TextBox { Location = new Point(cx, y), Width = cw };
            content.Controls.Add(_txtPolicy);

            Controls.Add(content);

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
                "SELECT * FROM UnionMemberships WHERE Id=@id", new SQLiteParameter("@id", _editId));
            if (dt.Rows.Count == 0) return;
            DataRow r = dt.Rows[0];

            int empId = Convert.ToInt32(r["EmployeeId"]);
            for (int i = 0; i < _cmbEmployee.Items.Count; i++)
            {
                CItem ci = _cmbEmployee.Items[i] as CItem;
                if (ci != null && ci.Id == empId) { _cmbEmployee.SelectedIndex = i; break; }
            }

            _txtUnionName.Text = r["UnionName"].ToString();
            _cmbType.Text = r["ContribType"].ToString();
            _txtAmount.Text = Convert.ToDouble(r["MonthlyAmount"]).ToString("0.##");
            _txtPct.Text = Convert.ToDouble(r["Percentage"]).ToString("0.##");
            _txtPolicy.Text = r["SourcePolicy"].ToString();
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            CItem sel = _cmbEmployee.SelectedItem as CItem;
            if (sel == null || sel.Id == 0)
            { MessageBox.Show("Please select an employee.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (string.IsNullOrEmpty(_txtUnionName.Text.Trim()))
            { MessageBox.Show("Union/SACCO name is required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            double amount = 0, pct = 0;
            double.TryParse(_txtAmount.Text.Trim(), out amount);
            double.TryParse(_txtPct.Text.Trim(), out pct);

            try
            {
                if (_editId < 0)
                {
                    DatabaseHelper.NonQuery(
                        @"INSERT INTO UnionMemberships (EmployeeId, UnionName, ContribType, MonthlyAmount,
                          Percentage, StartDate, Status, SourcePolicy, AppliedBy, CreatedAt)
                          VALUES(@eid, @name, @ct, @amt, @pct, @dt, 'Active', @pol, @admin, @now)",
                        new SQLiteParameter("@eid", sel.Id),
                        new SQLiteParameter("@name", _txtUnionName.Text.Trim()),
                        new SQLiteParameter("@ct", _cmbType.Text),
                        new SQLiteParameter("@amt", amount),
                        new SQLiteParameter("@pct", pct),
                        new SQLiteParameter("@dt", DateTime.Now.ToString("yyyy-MM-dd")),
                        new SQLiteParameter("@pol", _txtPolicy.Text.Trim()),
                        new SQLiteParameter("@admin", "Admin"),
                        new SQLiteParameter("@now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")));

                    DatabaseHelper.LogAudit("UnionMembershipCreated", "UnionMemberships", null, sel.Id, amount, null, null,
                        null, "Union=" + _txtUnionName.Text.Trim(), null);
                }
                else
                {
                    DatabaseHelper.NonQuery(
                        @"UPDATE UnionMemberships SET UnionName=@name, ContribType=@ct, MonthlyAmount=@amt,
                          Percentage=@pct, SourcePolicy=@pol WHERE Id=@id",
                        new SQLiteParameter("@name", _txtUnionName.Text.Trim()),
                        new SQLiteParameter("@ct", _cmbType.Text),
                        new SQLiteParameter("@amt", amount),
                        new SQLiteParameter("@pct", pct),
                        new SQLiteParameter("@pol", _txtPolicy.Text.Trim()),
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

    // ═══════════════════════════════════════════════════════════
    //  BATCH UNION — Add all active employees to a union/SACCO
    // ═══════════════════════════════════════════════════════════
    public class BatchUnionForm : Form
    {
        private TextBox _txtUnionName, _txtAmount, _txtPolicy;
        private ComboBox _cmbType;

        private static readonly Color ClrDark = Color.FromArgb(88, 24, 10);

        public BatchUnionForm() { Build(); }

        private void Build()
        {
            Text = "Batch Add — All Active Employees";
            Size = new Size(460, 300);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            BackColor = Color.White;
            Font = new Font("Tahoma", 9.5F);

            Panel content = new Panel { Dock = DockStyle.Fill, Padding = new Padding(15) };
            int y = 10, lx = 10, cx = 140, cw = 260, rh = 32;

            Lbl(content, "Union/SACCO *", lx, y);
            _txtUnionName = new TextBox { Location = new Point(cx, y), Width = cw };
            content.Controls.Add(_txtUnionName);
            y += rh;

            Lbl(content, "Contribution Type", lx, y);
            _cmbType = new ComboBox { Location = new Point(cx, y), Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbType.Items.AddRange(new object[] { "Fixed", "Percentage" });
            _cmbType.SelectedIndex = 0;
            content.Controls.Add(_cmbType);
            y += rh;

            Lbl(content, "Monthly Amount", lx, y);
            _txtAmount = new TextBox { Location = new Point(cx, y), Width = 120, Text = "0" };
            content.Controls.Add(_txtAmount);
            y += rh;

            Lbl(content, "Source Policy", lx, y);
            _txtPolicy = new TextBox { Location = new Point(cx, y), Width = cw };
            content.Controls.Add(_txtPolicy);

            Controls.Add(content);

            Panel bar = new Panel { Dock = DockStyle.Bottom, Height = 50, BackColor = Color.FromArgb(245, 240, 235) };
            Button btnApply = new Button
            {
                Text = "Apply to All", Size = new Size(120, 32), Location = new Point(200, 9),
                FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(43, 87, 151), ForeColor = Color.White,
                Font = new Font("Tahoma", 9.5F, FontStyle.Bold)
            };
            btnApply.FlatAppearance.BorderSize = 0;
            btnApply.Click += BtnApply_Click;
            Button btnCancel = new Button
            {
                Text = "Cancel", Size = new Size(90, 32), Location = new Point(330, 9),
                FlatStyle = FlatStyle.Flat, DialogResult = DialogResult.Cancel
            };
            bar.Controls.AddRange(new Control[] { btnApply, btnCancel });
            Controls.Add(bar);
            AcceptButton = btnApply;
            CancelButton = btnCancel;
        }

        private void BtnApply_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(_txtUnionName.Text.Trim()))
            { MessageBox.Show("Union/SACCO name is required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            double amount;
            if (!double.TryParse(_txtAmount.Text.Trim(), out amount) || amount <= 0)
            { MessageBox.Show("Amount must be positive.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            DataTable emps = DatabaseHelper.Query(
                "SELECT Id FROM Employees WHERE EmployeeStatus='Active'");

            if (MessageBox.Show("Add " + emps.Rows.Count + " active employees to '" + _txtUnionName.Text.Trim() + "'?",
                "Confirm Batch", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            int added = 0, skipped = 0;
            string unionName = _txtUnionName.Text.Trim();
            foreach (DataRow emp in emps.Rows)
            {
                int empId = Convert.ToInt32(emp["Id"]);
                // Check duplicate
                object dup = DatabaseHelper.Scalar(
                    "SELECT Id FROM UnionMemberships WHERE EmployeeId=@eid AND UnionName=@un AND Status<>'OptedOut'",
                    new SQLiteParameter("@eid", empId),
                    new SQLiteParameter("@un", unionName));
                if (dup != null && dup != DBNull.Value) { skipped++; continue; }

                DatabaseHelper.NonQuery(
                    @"INSERT INTO UnionMemberships (EmployeeId, UnionName, ContribType, MonthlyAmount,
                      Percentage, StartDate, Status, SourcePolicy, AppliedBy, CreatedAt)
                      VALUES(@eid, @name, @ct, @amt, 0, @dt, 'Active', @pol, @admin, @now)",
                    new SQLiteParameter("@eid", empId),
                    new SQLiteParameter("@name", unionName),
                    new SQLiteParameter("@ct", _cmbType.Text),
                    new SQLiteParameter("@amt", amount),
                    new SQLiteParameter("@dt", DateTime.Now.ToString("yyyy-MM-dd")),
                    new SQLiteParameter("@pol", _txtPolicy.Text.Trim()),
                    new SQLiteParameter("@admin", "Admin"),
                    new SQLiteParameter("@now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")));
                added++;
            }

            DatabaseHelper.LogAudit("BatchUnionAdded", "UnionMemberships", null, null, amount, null, null,
                null, "Added=" + added + ",Skipped=" + skipped, "Batch: " + unionName);

            MessageBox.Show("Batch completed:\n• " + added + " added\n• " + skipped + " skipped (existing)",
                "Done", MessageBoxButtons.OK, MessageBoxIcon.Information);
            DialogResult = DialogResult.OK;
            Close();
        }

        private static void Lbl(Panel p, string t, int x, int y)
        { p.Controls.Add(new Label { Text = t, Location = new Point(x, y + 3), AutoSize = true, Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(80, 40, 20) }); }
    }
}

