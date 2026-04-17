using System;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.Windows.Forms;

namespace payroll
{
    /// <summary>
    /// Bonus management page — view, add, edit, batch-apply approved bonuses per employee/period.
    /// </summary>
    public class BonusPage : UserControl
    {
        private DataGridView _grid;
        private Label _lblStatus;

        private static readonly Color ClrDark = Color.FromArgb(88, 24, 10);
        private static readonly Color ClrBg   = Color.FromArgb(255, 247, 243);

        public BonusPage() { Build(); LoadData(); }

        private void Build()
        {
            BackColor = ClrBg;
            Padding   = new Padding(10);

            Label title = new Label
            {
                Text = "Bonus Management", Dock = DockStyle.Fill, Height = 40,
                Font = new Font("Tahoma", 16F, FontStyle.Bold),
                ForeColor = ClrDark, TextAlign = ContentAlignment.BottomLeft
            };

            Button btnHelp = ConfigPage.MakeHelpButton("Bonus Management",
                "Award and manage employee bonuses for payroll periods.\n\n" +
                "BUTTONS:\n" +
                "\u2022 Add — Award a bonus to a single employee\n" +
                "\u2022 Edit — Modify an existing bonus record\n" +
                "\u2022 Delete — Remove a bonus entry\n" +
                "\u2022 Batch Award — Award a bonus to all active employees at once\n" +
                "\u2022 Excel / Print — Export or print the bonus list\n\n" +
                "HOW IT WORKS:\n" +
                "\u2022 Bonuses are linked to year/month and included in that payroll\n" +
                "\u2022 Status: Pending, Approved, or Paid\n" +
                "\u2022 Maximum bonus limit is configurable in System Settings");

            Panel titleBar = new Panel { Dock = DockStyle.Top, Height = 40 };
            titleBar.Controls.Add(title);
            titleBar.Controls.Add(btnHelp);

            Label desc = new Label
            {
                Text = "Award bonuses to individual employees or batch-apply to all active staff for a payroll period.",
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(100, 60, 40),
                Dock = DockStyle.Top, Height = 24
            };

            Panel sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(140, 42, 18) };

            Panel bar = new Panel { Dock = DockStyle.Top, Height = 45 };

            Button btnAdd = ConfigPage.MakeToolbarButton("Add", ConfigPage.IconPlus(), 0);
            btnAdd.Click += delegate { DoAdd(); };

            Button btnEdit = ConfigPage.MakeToolbarButton("Edit", ConfigPage.IconPencil(), 90);
            btnEdit.Click += delegate { DoEdit(); };

            Button btnDel = ConfigPage.MakeToolbarButton("Delete", ConfigPage.IconTrash(), 180);
            btnDel.BackColor = Color.FromArgb(180, 60, 40);
            btnDel.Click += delegate { DoDelete(); };

            Button btnBatch = ConfigPage.MakeToolbarButton("Batch", ConfigPage.IconExport(), 270);
            btnBatch.Size = new Size(130, 30);
            btnBatch.BackColor = Color.FromArgb(43, 87, 151);
            btnBatch.Text = "Batch Award";
            btnBatch.Click += delegate { DoBatchBonus(); };

            Button btnRecurring = ConfigPage.MakeToolbarButton("Recurring", ConfigPage.IconTag(), 405);
            btnRecurring.Size = new Size(110, 30);
            btnRecurring.BackColor = Color.FromArgb(155, 89, 50);
            btnRecurring.Text = "Recurring";
            btnRecurring.Click += delegate { DoManageRecurring(); };

            Button btnExcel = ConfigPage.MakeToolbarButton("Excel", ConfigPage.IconExcel(), 520);
            btnExcel.Size = new Size(75, 30);
            btnExcel.BackColor = Color.FromArgb(33, 115, 70);
            btnExcel.Click += delegate
            {
                ConfigPage.ExportExcel(_grid.DataSource as DataTable,
                    "Bonus Report", "All Bonuses", "Bonuses.xls", this);
            };

            _lblStatus = new Label
            {
                Location = new Point(600, 14), AutoSize = true,
                Font = new Font("Tahoma", 9F, FontStyle.Italic),
                ForeColor = Color.FromArgb(120, 80, 50)
            };

            bar.Controls.AddRange(new Control[] { btnAdd, btnEdit, btnDel, btnBatch, btnRecurring, btnExcel, _lblStatus });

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
                @"SELECT b.Id, p.PersonName AS 'Employee', e.StaffNo AS 'Staff No',
                         b.BonusType AS 'Type', b.Amount, b.Reason,
                         b.Year || '/' || printf('%02d', b.Month) AS 'Period',
                         b.BonusDate AS 'Date',
                         CASE b.Approved WHEN 1 THEN 'Yes' ELSE 'No' END AS 'Approved',
                         b.AppliedBy AS 'Applied By'
                  FROM Bonuses b
                  INNER JOIN Employees e ON b.EmployeeId = e.Id
                  INNER JOIN Persons p ON e.PersonId = p.Id
                  ORDER BY b.Year DESC, b.Month DESC, p.PersonName");

            ConfigPage.AddIndexColumn(dt);
            _grid.DataSource = dt;

            if (_grid.Columns.Contains("#"))
            { _grid.Columns["#"].Width = 35; _grid.Columns["#"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None; }
            if (_grid.Columns.Contains("Id"))
                _grid.Columns["Id"].Visible = false;
            if (_grid.Columns.Contains("Amount"))
                _grid.Columns["Amount"].DefaultCellStyle.Format = "N2";

            _lblStatus.Text = (dt.Rows.Count) + " bonus record(s).";
        }

        private void DoAdd()
        {
            using (BonusForm f = new BonusForm())
                if (f.ShowDialog(FindForm()) == DialogResult.OK) LoadData();
        }

        private void DoEdit()
        {
            if (_grid.CurrentRow == null) return;
            int id = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            using (BonusForm f = new BonusForm(id))
                if (f.ShowDialog(FindForm()) == DialogResult.OK) LoadData();
        }

        private void DoDelete()
        {
            if (_grid.CurrentRow == null) return;
            int id = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            string emp = _grid.CurrentRow.Cells["Employee"].Value.ToString();
            if (MessageBox.Show("Delete bonus for '" + emp + "'?", "Confirm",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                DatabaseHelper.NonQuery("DELETE FROM Bonuses WHERE Id=@id",
                    new SQLiteParameter("@id", id));
                DatabaseHelper.LogAudit("BonusDeleted", "Bonuses", id, null, null, null, null,
                    null, null, "Deleted bonus for " + emp);
                LoadData();
            }
        }

        private void DoBatchBonus()
        {
            using (BatchBonusForm f = new BatchBonusForm())
                if (f.ShowDialog(FindForm()) == DialogResult.OK) LoadData();
        }

        private void DoManageRecurring()
        {
            using (RecurringBonusListForm f = new RecurringBonusListForm())
                f.ShowDialog(FindForm());
            LoadData();
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  BONUS FORM — Add/Edit individual bonus
    // ═══════════════════════════════════════════════════════════
    public class BonusForm : Form
    {
        private ComboBox _cmbEmployee, _cmbType;
        private TextBox _txtAmount, _txtReason;
        private NumericUpDown _nudYear, _nudMonth;
        private CheckBox _chkApproved;
        private readonly int _editId = -1;

        private static readonly Color ClrDark = Color.FromArgb(88, 24, 10);

        public BonusForm() { Build(); }
        public BonusForm(int id) { _editId = id; Build(); LoadRecord(); Text = "Edit Bonus"; }

        private void Build()
        {
            Text = "Award Bonus";
            Size = new Size(480, 380);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            BackColor = Color.White;
            Font = new Font("Tahoma", 9.5F);

            Panel content = new Panel { Dock = DockStyle.Fill, Padding = new Padding(15) };
            int y = 10, lx = 10, cx = 130, cw = 290, rh = 32;

            Lbl(content, "Employee *", lx, y);
            _cmbEmployee = new ComboBox { Location = new Point(cx, y), Width = cw, DropDownStyle = ComboBoxStyle.DropDownList };
            FillEmployees();
            content.Controls.Add(_cmbEmployee);
            y += rh;

            Lbl(content, "Bonus Type *", lx, y);
            _cmbType = new ComboBox { Location = new Point(cx, y), Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbType.Items.AddRange(new object[] { "Fixed", "Percentage", "Cash" });
            _cmbType.SelectedIndex = 0;
            content.Controls.Add(_cmbType);
            y += rh;

            Lbl(content, "Amount *", lx, y);
            _txtAmount = new TextBox { Location = new Point(cx, y), Width = 150, Text = "0" };
            content.Controls.Add(_txtAmount);
            y += rh;

            Lbl(content, "Year/Month *", lx, y);
            _nudYear = new NumericUpDown { Location = new Point(cx, y), Width = 80, Minimum = 2020, Maximum = 2050, Value = DateTime.Now.Year };
            content.Controls.Add(_nudYear);
            _nudMonth = new NumericUpDown { Location = new Point(cx + 90, y), Width = 60, Minimum = 1, Maximum = 12, Value = DateTime.Now.Month };
            content.Controls.Add(_nudMonth);
            y += rh;

            Lbl(content, "Reason", lx, y);
            _txtReason = new TextBox { Location = new Point(cx, y), Width = cw, Height = 45, Multiline = true };
            content.Controls.Add(_txtReason);
            y += 52;

            _chkApproved = new CheckBox { Text = "Approved", Location = new Point(cx, y), AutoSize = true };
            content.Controls.Add(_chkApproved);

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
                "SELECT * FROM Bonuses WHERE Id=@id", new SQLiteParameter("@id", _editId));
            if (dt.Rows.Count == 0) return;
            DataRow r = dt.Rows[0];

            int empId = Convert.ToInt32(r["EmployeeId"]);
            for (int i = 0; i < _cmbEmployee.Items.Count; i++)
            {
                CItem ci = _cmbEmployee.Items[i] as CItem;
                if (ci != null && ci.Id == empId) { _cmbEmployee.SelectedIndex = i; break; }
            }

            _cmbType.Text = r["BonusType"].ToString();
            _txtAmount.Text = Convert.ToDouble(r["Amount"]).ToString("0.##");
            _nudYear.Value = Convert.ToInt32(r["Year"]);
            _nudMonth.Value = Convert.ToInt32(r["Month"]);
            _txtReason.Text = r["Reason"].ToString();
            _chkApproved.Checked = Convert.ToInt32(r["Approved"]) == 1;
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            CItem sel = _cmbEmployee.SelectedItem as CItem;
            if (sel == null || sel.Id == 0)
            { MessageBox.Show("Please select an employee.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            double amount;
            if (!double.TryParse(_txtAmount.Text.Trim(), out amount) || amount <= 0)
            { MessageBox.Show("Amount must be a positive number.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            int yr = (int)_nudYear.Value;
            int mo = (int)_nudMonth.Value;

            // Validate max bonus
            double maxPct = DatabaseHelper.GetSetting("PayrollConfig", "BonusMaxPercent", 0.50);
            object basicObj = DatabaseHelper.Scalar("SELECT BasicSalary FROM Employees WHERE Id=@id",
                new SQLiteParameter("@id", sel.Id));
            double basicSalary = (basicObj != null && basicObj != DBNull.Value) ? Convert.ToDouble(basicObj) : 0;
            if (basicSalary > 0 && amount > basicSalary * maxPct)
            {
                MessageBox.Show("Bonus exceeds maximum allowed (" + (maxPct * 100) + "% of basic salary = " +
                    (basicSalary * maxPct).ToString("N2") + ").", "Limit Exceeded",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                if (_editId < 0)
                {
                    // Check duplicate
                    object dup = DatabaseHelper.Scalar(
                        "SELECT Id FROM Bonuses WHERE EmployeeId=@eid AND Year=@yr AND Month=@mo AND BonusType=@bt",
                        new SQLiteParameter("@eid", sel.Id),
                        new SQLiteParameter("@yr", yr),
                        new SQLiteParameter("@mo", mo),
                        new SQLiteParameter("@bt", _cmbType.Text));
                    if (dup != null && dup != DBNull.Value)
                    {
                        MessageBox.Show("A bonus of this type already exists for this employee in this period.\nUse Edit to change it.",
                            "Duplicate", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    DatabaseHelper.NonQuery(
                        @"INSERT INTO Bonuses (EmployeeId, BonusType, Amount, Reason, Year, Month, BonusDate, Approved, AppliedBy, CreatedAt)
                          VALUES(@eid, @bt, @amt, @reason, @yr, @mo, @dt, @appr, @admin, @now)",
                        new SQLiteParameter("@eid", sel.Id),
                        new SQLiteParameter("@bt", _cmbType.Text),
                        new SQLiteParameter("@amt", amount),
                        new SQLiteParameter("@reason", _txtReason.Text.Trim()),
                        new SQLiteParameter("@yr", yr),
                        new SQLiteParameter("@mo", mo),
                        new SQLiteParameter("@dt", DateTime.Now.ToString("yyyy-MM-dd")),
                        new SQLiteParameter("@appr", _chkApproved.Checked ? 1 : 0),
                        new SQLiteParameter("@admin", "Admin"),
                        new SQLiteParameter("@now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")));

                    DatabaseHelper.LogAudit("BonusCreated", "Bonuses", null, sel.Id, amount, yr, mo,
                        null, "Amount=" + amount + ",Type=" + _cmbType.Text, _txtReason.Text.Trim());
                }
                else
                {
                    DatabaseHelper.NonQuery(
                        @"UPDATE Bonuses SET EmployeeId=@eid, BonusType=@bt, Amount=@amt, Reason=@reason,
                          Year=@yr, Month=@mo, Approved=@appr WHERE Id=@id",
                        new SQLiteParameter("@eid", sel.Id),
                        new SQLiteParameter("@bt", _cmbType.Text),
                        new SQLiteParameter("@amt", amount),
                        new SQLiteParameter("@reason", _txtReason.Text.Trim()),
                        new SQLiteParameter("@yr", yr),
                        new SQLiteParameter("@mo", mo),
                        new SQLiteParameter("@appr", _chkApproved.Checked ? 1 : 0),
                        new SQLiteParameter("@id", _editId));

                    DatabaseHelper.LogAudit("BonusUpdated", "Bonuses", _editId, sel.Id, amount, yr, mo,
                        null, "Amount=" + amount, _txtReason.Text.Trim());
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
    //  BATCH BONUS FORM — Apply bonus to all active employees
    // ═══════════════════════════════════════════════════════════
    public class BatchBonusForm : Form
    {
        private ComboBox _cmbType;
        private TextBox _txtAmount, _txtReason;
        private NumericUpDown _nudYear, _nudMonth;
        private CheckBox _chkApproved;

        private static readonly Color ClrDark = Color.FromArgb(88, 24, 10);

        public BatchBonusForm() { Build(); }

        private void Build()
        {
            Text = "Batch Bonus — All Active Employees";
            Size = new Size(460, 340);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            BackColor = Color.White;
            Font = new Font("Tahoma", 9.5F);

            Panel content = new Panel { Dock = DockStyle.Fill, Padding = new Padding(15) };
            int y = 10, lx = 10, cx = 130, rh = 32;

            Lbl(content, "Bonus Type *", lx, y);
            _cmbType = new ComboBox { Location = new Point(cx, y), Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbType.Items.AddRange(new object[] { "Fixed", "Percentage", "Cash" });
            _cmbType.SelectedIndex = 0;
            content.Controls.Add(_cmbType);
            y += rh;

            Lbl(content, "Amount *", lx, y);
            _txtAmount = new TextBox { Location = new Point(cx, y), Width = 150, Text = "0" };
            content.Controls.Add(_txtAmount);
            y += rh;

            Lbl(content, "Year/Month *", lx, y);
            _nudYear = new NumericUpDown { Location = new Point(cx, y), Width = 80, Minimum = 2020, Maximum = 2050, Value = DateTime.Now.Year };
            content.Controls.Add(_nudYear);
            _nudMonth = new NumericUpDown { Location = new Point(cx + 90, y), Width = 60, Minimum = 1, Maximum = 12, Value = DateTime.Now.Month };
            content.Controls.Add(_nudMonth);
            y += rh;

            Lbl(content, "Reason", lx, y);
            _txtReason = new TextBox { Location = new Point(cx, y), Width = 280, Height = 45, Multiline = true };
            content.Controls.Add(_txtReason);
            y += 52;

            _chkApproved = new CheckBox { Text = "Approved", Location = new Point(cx, y), AutoSize = true, Checked = true };
            content.Controls.Add(_chkApproved);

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
            double amount;
            if (!double.TryParse(_txtAmount.Text.Trim(), out amount) || amount <= 0)
            { MessageBox.Show("Amount must be a positive number.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            int yr = (int)_nudYear.Value;
            int mo = (int)_nudMonth.Value;

            DataTable emps = DatabaseHelper.Query(
                "SELECT Id, BasicSalary FROM Employees WHERE EmployeeStatus='Active'");

            if (emps.Rows.Count == 0)
            { MessageBox.Show("No active employees found.", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }

            if (MessageBox.Show("Apply " + _cmbType.Text + " bonus of " + amount.ToString("N2") +
                " to " + emps.Rows.Count + " active employee(s) for " + yr + "/" + mo + "?",
                "Confirm Batch", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            int applied = 0, skipped = 0;
            double maxPct = DatabaseHelper.GetSetting("PayrollConfig", "BonusMaxPercent", 0.50);

            foreach (DataRow emp in emps.Rows)
            {
                int empId = Convert.ToInt32(emp["Id"]);
                double basicSalary = Convert.ToDouble(emp["BasicSalary"]);

                double bonusAmt = amount;
                if (_cmbType.Text == "Percentage")
                    bonusAmt = Math.Round(basicSalary * amount / 100.0, 2);

                if (basicSalary > 0 && bonusAmt > basicSalary * maxPct)
                {
                    skipped++;
                    continue;
                }

                // Skip if duplicate
                object dup = DatabaseHelper.Scalar(
                    "SELECT Id FROM Bonuses WHERE EmployeeId=@eid AND Year=@yr AND Month=@mo",
                    new SQLiteParameter("@eid", empId),
                    new SQLiteParameter("@yr", yr),
                    new SQLiteParameter("@mo", mo));
                if (dup != null && dup != DBNull.Value) { skipped++; continue; }

                DatabaseHelper.NonQuery(
                    @"INSERT INTO Bonuses (EmployeeId, BonusType, Amount, Reason, Year, Month, BonusDate, Approved, AppliedBy, CreatedAt)
                      VALUES(@eid, @bt, @amt, @reason, @yr, @mo, @dt, @appr, @admin, @now)",
                    new SQLiteParameter("@eid", empId),
                    new SQLiteParameter("@bt", _cmbType.Text),
                    new SQLiteParameter("@amt", bonusAmt),
                    new SQLiteParameter("@reason", _txtReason.Text.Trim()),
                    new SQLiteParameter("@yr", yr),
                    new SQLiteParameter("@mo", mo),
                    new SQLiteParameter("@dt", DateTime.Now.ToString("yyyy-MM-dd")),
                    new SQLiteParameter("@appr", _chkApproved.Checked ? 1 : 0),
                    new SQLiteParameter("@admin", "Admin"),
                    new SQLiteParameter("@now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")));
                applied++;
            }

            DatabaseHelper.LogAudit("BatchBonusApplied", "Bonuses", null, null, amount, yr, mo,
                null, "Applied=" + applied + ",Skipped=" + skipped,
                "Batch bonus: " + _cmbType.Text + " " + amount.ToString("N2"));

            MessageBox.Show("Batch bonus applied:\n• " + applied + " employee(s) awarded\n• " +
                skipped + " skipped (duplicate or exceeds limit)", "Done",
                MessageBoxButtons.OK, MessageBoxIcon.Information);

            DialogResult = DialogResult.OK;
            Close();
        }

        private static void Lbl(Panel p, string t, int x, int y)
        { p.Controls.Add(new Label { Text = t, Location = new Point(x, y + 3), AutoSize = true, Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(80, 40, 20) }); }
    }

    // ═══════════════════════════════════════════════════════════
    //  RECURRING BONUS LIST — View/manage all recurring schedules
    // ═══════════════════════════════════════════════════════════
    public class RecurringBonusListForm : Form
    {
        private DataGridView _grid;

        public RecurringBonusListForm() { Build(); LoadData(); }

        private void Build()
        {
            Text = "Recurring Bonus Schedules";
            Size = new Size(900, 500);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            BackColor = Color.White;
            Font = new Font("Tahoma", 9.5F);

            Panel bar = new Panel { Dock = DockStyle.Top, Height = 45 };
            Button btnAdd = new Button
            {
                Text = "Add Schedule", Location = new Point(10, 8), Size = new Size(120, 30),
                FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(88, 24, 10), ForeColor = Color.White,
                Font = new Font("Tahoma", 9F, FontStyle.Bold), Cursor = Cursors.Hand
            };
            btnAdd.FlatAppearance.BorderSize = 0;
            btnAdd.Click += delegate
            {
                using (RecurringBonusForm f = new RecurringBonusForm())
                    if (f.ShowDialog(this) == DialogResult.OK) LoadData();
            };

            Button btnDeactivate = new Button
            {
                Text = "Deactivate", Location = new Point(140, 8), Size = new Size(100, 30),
                FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(180, 60, 40), ForeColor = Color.White,
                Font = new Font("Tahoma", 9F, FontStyle.Bold)
            };
            btnDeactivate.FlatAppearance.BorderSize = 0;
            btnDeactivate.Click += delegate
            {
                if (_grid.CurrentRow == null) return;
                int id = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
                if (MessageBox.Show("Deactivate this recurring bonus schedule?", "Confirm",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    DatabaseHelper.NonQuery("UPDATE RecurringBonuses SET Status='Inactive' WHERE Id=@id",
                        new SQLiteParameter("@id", id));
                    DatabaseHelper.LogAudit("RecurringBonusDeactivated", "RecurringBonuses", id,
                        null, null, null, null, null, null, "Deactivated recurring bonus schedule");
                    LoadData();
                }
            };

            Button btnClose = new Button
            {
                Text = "Close", Location = new Point(780, 8), Size = new Size(80, 30),
                FlatStyle = FlatStyle.Flat, DialogResult = DialogResult.Cancel
            };
            bar.Controls.AddRange(new Control[] { btnAdd, btnDeactivate, btnClose });

            _grid = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells,
                Font = new Font("Tahoma", 9F)
            };
            ConfigPage.ApplyGridStyle(_grid);

            Controls.Add(_grid);
            Controls.Add(bar);
            CancelButton = btnClose;
        }

        private void LoadData()
        {
            DataTable dt = DatabaseHelper.Query(
                @"SELECT rb.Id,
                         CASE WHEN rb.AllStaff=1 THEN '(All Staff)' ELSE COALESCE(p.PersonName, '—') END AS 'Employee',
                         rb.BonusType AS 'Type', rb.Amount, rb.Frequency,
                         rb.StartYear || '/' || printf('%02d', rb.StartMonth) AS 'Start',
                         CASE WHEN rb.EndYear IS NOT NULL THEN rb.EndYear || '/' || printf('%02d', rb.EndMonth) ELSE 'Ongoing' END AS 'End',
                         rb.NextEffectiveYear || '/' || printf('%02d', rb.NextEffectiveMonth) AS 'Next Effect',
                         rb.Status, rb.Reason
                  FROM RecurringBonuses rb
                  LEFT JOIN Employees e ON rb.EmployeeId = e.Id
                  LEFT JOIN Persons p ON e.PersonId = p.Id
                  ORDER BY rb.Status ASC, rb.NextEffectiveYear DESC, rb.NextEffectiveMonth DESC");

            _grid.DataSource = dt;
            if (_grid.Columns.Contains("Id"))
                _grid.Columns["Id"].Visible = false;
            if (_grid.Columns.Contains("Amount"))
                _grid.Columns["Amount"].DefaultCellStyle.Format = "N2";
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  RECURRING BONUS FORM — Create a recurring bonus schedule
    // ═══════════════════════════════════════════════════════════
    public class RecurringBonusForm : Form
    {
        private ComboBox _cmbEmployee, _cmbType, _cmbFrequency;
        private TextBox _txtAmount, _txtReason;
        private NumericUpDown _nudStartYear, _nudStartMonth, _nudEndYear, _nudEndMonth;
        private CheckBox _chkAllStaff, _chkHasEnd;

        private static readonly Color ClrDark = Color.FromArgb(88, 24, 10);

        public RecurringBonusForm() { Build(); }

        private void Build()
        {
            Text = "Create Recurring Bonus Schedule";
            Size = new Size(520, 480);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            BackColor = Color.White;
            Font = new Font("Tahoma", 9.5F);

            Panel content = new Panel { Dock = DockStyle.Fill, Padding = new Padding(15) };
            int y = 10, lx = 10, cx = 150, cw = 300, rh = 32;

            _chkAllStaff = new CheckBox { Text = "Apply to all active employees", Location = new Point(cx, y), AutoSize = true };
            _chkAllStaff.CheckedChanged += delegate { _cmbEmployee.Enabled = !_chkAllStaff.Checked; };
            content.Controls.Add(_chkAllStaff);
            Lbl(content, "Scope", lx, y);
            y += rh;

            Lbl(content, "Employee", lx, y);
            _cmbEmployee = new ComboBox { Location = new Point(cx, y), Width = cw, DropDownStyle = ComboBoxStyle.DropDownList };
            FillEmployees();
            content.Controls.Add(_cmbEmployee);
            y += rh;

            Lbl(content, "Bonus Type *", lx, y);
            _cmbType = new ComboBox { Location = new Point(cx, y), Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbType.Items.AddRange(new object[] { "Fixed", "Percentage" });
            _cmbType.SelectedIndex = 0;
            content.Controls.Add(_cmbType);
            y += rh;

            Lbl(content, "Amount *", lx, y);
            _txtAmount = new TextBox { Location = new Point(cx, y), Width = 150, Text = "0" };
            content.Controls.Add(_txtAmount);
            y += rh;

            Lbl(content, "Frequency *", lx, y);
            _cmbFrequency = new ComboBox { Location = new Point(cx, y), Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbFrequency.Items.AddRange(new object[] { "Monthly", "Quarterly", "Yearly" });
            _cmbFrequency.SelectedIndex = 0;
            content.Controls.Add(_cmbFrequency);
            y += rh;

            Lbl(content, "Start Year/Month *", lx, y);
            _nudStartYear = new NumericUpDown { Location = new Point(cx, y), Width = 80, Minimum = 2020, Maximum = 2050, Value = DateTime.Now.Year };
            content.Controls.Add(_nudStartYear);
            _nudStartMonth = new NumericUpDown { Location = new Point(cx + 90, y), Width = 60, Minimum = 1, Maximum = 12, Value = DateTime.Now.Month };
            content.Controls.Add(_nudStartMonth);
            y += rh;

            _chkHasEnd = new CheckBox { Text = "Set end date", Location = new Point(cx, y), AutoSize = true };
            _chkHasEnd.CheckedChanged += delegate
            {
                _nudEndYear.Enabled = _chkHasEnd.Checked;
                _nudEndMonth.Enabled = _chkHasEnd.Checked;
            };
            content.Controls.Add(_chkHasEnd);
            Lbl(content, "End Date", lx, y);
            y += rh;

            Lbl(content, "End Year/Month", lx, y);
            _nudEndYear = new NumericUpDown { Location = new Point(cx, y), Width = 80, Minimum = 2020, Maximum = 2060, Value = DateTime.Now.Year + 1, Enabled = false };
            content.Controls.Add(_nudEndYear);
            _nudEndMonth = new NumericUpDown { Location = new Point(cx + 90, y), Width = 60, Minimum = 1, Maximum = 12, Value = 12, Enabled = false };
            content.Controls.Add(_nudEndMonth);
            y += rh;

            Lbl(content, "Reason", lx, y);
            _txtReason = new TextBox { Location = new Point(cx, y), Width = cw, Height = 45, Multiline = true };
            content.Controls.Add(_txtReason);

            Controls.Add(content);

            Panel bar = new Panel { Dock = DockStyle.Bottom, Height = 50, BackColor = Color.FromArgb(245, 240, 235) };
            Button btnSave = new Button
            {
                Text = "Create", Size = new Size(100, 32), Location = new Point(280, 9),
                FlatStyle = FlatStyle.Flat, BackColor = ClrDark, ForeColor = Color.White,
                Font = new Font("Tahoma", 9.5F, FontStyle.Bold)
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += BtnSave_Click;
            Button btnCancel = new Button
            {
                Text = "Cancel", Size = new Size(90, 32), Location = new Point(390, 9),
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

        private void BtnSave_Click(object sender, EventArgs e)
        {
            if (!_chkAllStaff.Checked)
            {
                CItem sel = _cmbEmployee.SelectedItem as CItem;
                if (sel == null || sel.Id == 0)
                { MessageBox.Show("Select an employee or check 'Apply to all'.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            }

            double amount;
            if (!double.TryParse(_txtAmount.Text.Trim(), out amount) || amount <= 0)
            { MessageBox.Show("Amount must be a positive number.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            int startYr = (int)_nudStartYear.Value;
            int startMo = (int)_nudStartMonth.Value;
            int? endYr = _chkHasEnd.Checked ? (int?)_nudEndYear.Value : null;
            int? endMo = _chkHasEnd.Checked ? (int?)_nudEndMonth.Value : null;
            int? empId = _chkAllStaff.Checked ? null : (int?)((CItem)_cmbEmployee.SelectedItem).Id;

            try
            {
                DatabaseHelper.NonQuery(
                    @"INSERT INTO RecurringBonuses (EmployeeId, BonusType, Amount, Frequency,
                      StartYear, StartMonth, EndYear, EndMonth, NextEffectiveYear, NextEffectiveMonth,
                      Reason, Status, AllStaff, AppliedBy, CreatedAt)
                      VALUES(@eid, @bt, @amt, @freq, @sy, @sm, @ey, @em, @ny, @nm, @reason, 'Active', @all, @admin, @now)",
                    new SQLiteParameter("@eid", empId.HasValue ? (object)empId.Value : DBNull.Value),
                    new SQLiteParameter("@bt", _cmbType.Text),
                    new SQLiteParameter("@amt", amount),
                    new SQLiteParameter("@freq", _cmbFrequency.Text),
                    new SQLiteParameter("@sy", startYr),
                    new SQLiteParameter("@sm", startMo),
                    new SQLiteParameter("@ey", endYr.HasValue ? (object)endYr.Value : DBNull.Value),
                    new SQLiteParameter("@em", endMo.HasValue ? (object)endMo.Value : DBNull.Value),
                    new SQLiteParameter("@ny", startYr),
                    new SQLiteParameter("@nm", startMo),
                    new SQLiteParameter("@reason", _txtReason.Text.Trim()),
                    new SQLiteParameter("@all", _chkAllStaff.Checked ? 1 : 0),
                    new SQLiteParameter("@admin", "Admin"),
                    new SQLiteParameter("@now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")));

                DatabaseHelper.LogAudit("RecurringBonusCreated", "RecurringBonuses", null, empId, amount, startYr, startMo,
                    null, "Frequency=" + _cmbFrequency.Text + ",AllStaff=" + _chkAllStaff.Checked, _txtReason.Text.Trim());

                MessageBox.Show("Recurring bonus schedule created.\nBonuses will be auto-applied each applicable payroll period.",
                    "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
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

