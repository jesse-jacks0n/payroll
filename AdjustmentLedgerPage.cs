using System;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.Windows.Forms;

namespace payroll
{
    /// <summary>
    /// Unified Payroll Adjustment Ledger — view, create, edit, deactivate
    /// period-based employee adjustments (bonuses, allowances, deductions, loans, advances).
    /// This is the single source of truth for all future payroll modifications.
    /// </summary>
    public class AdjustmentLedgerPage : UserControl
    {
        private DataGridView _grid;
        private Label _lblStatus;
        private ComboBox _cmbFilter;

        private static readonly Color ClrDark = Color.FromArgb(88, 24, 10);
        private static readonly Color ClrBg   = Color.FromArgb(255, 247, 243);

        public AdjustmentLedgerPage() { Build(); LoadData(); }

        private void Build()
        {
            BackColor = ClrBg;
            Padding   = new Padding(10);

            Label title = new Label
            {
                Text = "Payroll Adjustment Ledger", Dock = DockStyle.Fill, Height = 40,
                Font = new Font("Tahoma", 16F, FontStyle.Bold),
                ForeColor = ClrDark, TextAlign = ContentAlignment.BottomLeft
            };

            Button btnHelp = ConfigPage.MakeHelpButton("Payroll Adjustment Ledger",
                "Unified ledger for all employee payroll adjustments.\n\n" +
                "CATEGORIES:\n" +
                "\u2022 Bonus — Increases gross pay for specified periods\n" +
                "\u2022 Allowance — Temporary allowance added to gross\n" +
                "\u2022 Deduction — Deducted from net pay\n" +
                "\u2022 Loan — Installment deduction with balance tracking\n" +
                "\u2022 Advance — Salary advance with balance tracking\n\n" +
                "APPLY MODES:\n" +
                "\u2022 Once — Apply to a single payroll period only\n" +
                "\u2022 Monthly — Repeat every month until end period\n" +
                "\u2022 Quarterly — Repeat every 3 months\n\n" +
                "HOW IT WORKS:\n" +
                "\u2022 All entries here are automatically merged into payroll generation\n" +
                "\u2022 For loans/advances, the remaining balance is tracked and auto-closed when zero\n" +
                "\u2022 Recurring entries repeat automatically until end period or deactivation\n" +
                "\u2022 Changes appear as: 'This adjustment will affect payroll from [start period]'");

            Panel titleBar = new Panel { Dock = DockStyle.Top, Height = 40 };
            titleBar.Controls.Add(title);
            titleBar.Controls.Add(btnHelp);

            Label desc = new Label
            {
                Text = "Create and manage period-based payroll adjustments. All entries here flow into payroll generation automatically.",
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(100, 60, 40),
                Dock = DockStyle.Top, Height = 24
            };

            Panel sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(140, 42, 18) };
            Panel bar = new Panel { Dock = DockStyle.Top, Height = 45 };

            Button btnAdd = ConfigPage.MakeToolbarButton("Add", ConfigPage.IconPlus(), 0);
            btnAdd.Click += delegate { DoAdd(); };

            Button btnEdit = ConfigPage.MakeToolbarButton("Edit", ConfigPage.IconPencil(), 90);
            btnEdit.Click += delegate { DoEdit(); };

            Button btnDeactivate = ConfigPage.MakeToolbarButton("Deactivate", ConfigPage.IconTrash(), 180);
            btnDeactivate.Size = new Size(105, 30);
            btnDeactivate.BackColor = Color.FromArgb(180, 60, 40);
            btnDeactivate.Click += delegate { DoDeactivate(); };

            // Filter combo
            Label lblFilter = new Label
            {
                Text = "Filter:", Location = new Point(300, 14), AutoSize = true,
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(80, 40, 20)
            };
            _cmbFilter = new ComboBox
            {
                Location = new Point(345, 10), Width = 140,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cmbFilter.Items.AddRange(new object[] { "All", "Active Only", "Bonus", "Allowance", "Deduction", "Loan", "Advance" });
            _cmbFilter.SelectedIndex = 1;
            _cmbFilter.SelectedIndexChanged += delegate { LoadData(); };

            Button btnExcel = ConfigPage.MakeToolbarButton("Excel", ConfigPage.IconExcel(), 500);
            btnExcel.Size = new Size(75, 30);
            btnExcel.BackColor = Color.FromArgb(33, 115, 70);
            btnExcel.Click += delegate
            {
                ConfigPage.ExportExcel(_grid.DataSource as DataTable,
                    "Adjustment Ledger", "All Adjustments", "AdjustmentLedger.xls", this);
            };

            _lblStatus = new Label
            {
                Location = new Point(590, 14), AutoSize = true,
                Font = new Font("Tahoma", 9F, FontStyle.Italic),
                ForeColor = Color.FromArgb(120, 80, 50)
            };

            bar.Controls.AddRange(new Control[] { btnAdd, btnEdit, btnDeactivate, lblFilter, _cmbFilter, btnExcel, _lblStatus });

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
            string filter = _cmbFilter.SelectedItem != null ? _cmbFilter.SelectedItem.ToString() : "All";
            string whereClause = "";
            switch (filter)
            {
                case "Active Only": whereClause = " AND a.Active=1"; break;
                case "Bonus":       whereClause = " AND a.Category='Bonus'"; break;
                case "Allowance":   whereClause = " AND a.Category='Allowance'"; break;
                case "Deduction":   whereClause = " AND a.Category='Deduction'"; break;
                case "Loan":        whereClause = " AND a.Category='Loan'"; break;
                case "Advance":     whereClause = " AND a.Category='Advance'"; break;
            }

            DataTable dt = DatabaseHelper.Query(
                @"SELECT a.Id, p.PersonName AS 'Employee', e.StaffNo AS 'Staff No',
                         a.AdjustmentType AS 'Type', a.Category,
                         a.Amount, a.CalculationMode AS 'Mode',
                         CASE a.Recurring WHEN 1 THEN 'Yes' ELSE 'No' END AS 'Recurring',
                         a.StartPeriod AS 'Start', COALESCE(a.EndPeriod, 'Ongoing') AS 'End',
                         a.Frequency,
                         CASE WHEN a.RemainingBalance IS NOT NULL THEN printf('%.2f', a.RemainingBalance) ELSE '—' END AS 'Balance',
                         CASE a.Active WHEN 1 THEN 'Active' ELSE 'Inactive' END AS 'Status',
                         a.Notes, a.CreatedBy AS 'By', a.CreatedAt AS 'Created'
                  FROM EmployeePayrollAdjustments a
                  INNER JOIN Employees e ON a.EmployeeId = e.Id
                  INNER JOIN Persons p ON e.PersonId = p.Id
                  WHERE 1=1" + whereClause + @"
                  ORDER BY a.Active DESC, a.StartPeriod DESC, p.PersonName");

            ConfigPage.AddIndexColumn(dt);
            _grid.DataSource = dt;

            if (_grid.Columns.Contains("#"))
            { _grid.Columns["#"].Width = 35; _grid.Columns["#"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None; }
            if (_grid.Columns.Contains("Id"))
                _grid.Columns["Id"].Visible = false;
            if (_grid.Columns.Contains("Amount"))
                _grid.Columns["Amount"].DefaultCellStyle.Format = "N2";

            _lblStatus.Text = dt.Rows.Count + " adjustment(s).";
        }

        private void DoAdd()
        {
            using (AdjustmentEntryForm f = new AdjustmentEntryForm())
                if (f.ShowDialog(FindForm()) == DialogResult.OK) LoadData();
        }

        private void DoEdit()
        {
            if (_grid.CurrentRow == null) return;
            int id = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            using (AdjustmentEntryForm f = new AdjustmentEntryForm(id))
                if (f.ShowDialog(FindForm()) == DialogResult.OK) LoadData();
        }

        private void DoDeactivate()
        {
            if (_grid.CurrentRow == null) return;
            int id = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            string emp = _grid.CurrentRow.Cells["Employee"].Value.ToString();
            string cat = _grid.CurrentRow.Cells["Category"].Value.ToString();

            if (MessageBox.Show("Deactivate " + cat + " adjustment for '" + emp + "'?\n\n" +
                    "This will stop this adjustment from being applied to future payroll.",
                    "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                DatabaseHelper.NonQuery("UPDATE EmployeePayrollAdjustments SET Active=0 WHERE Id=@id",
                    new SQLiteParameter("@id", id));
                DatabaseHelper.LogAudit("AdjustmentDeactivated", "EmployeePayrollAdjustments", id,
                    null, null, null, null, null, null, "Deactivated " + cat + " for " + emp);
                LoadData();
            }
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  ADJUSTMENT ENTRY FORM — Add/Edit a ledger entry
    // ═══════════════════════════════════════════════════════════
    public class AdjustmentEntryForm : Form
    {
        private ComboBox _cmbEmployee, _cmbCategory, _cmbCalcMode, _cmbFrequency;
        private TextBox _txtAmount, _txtNotes, _txtType;
        private NumericUpDown _nudStartYear, _nudStartMonth, _nudEndYear, _nudEndMonth;
        private CheckBox _chkRecurring, _chkHasEnd;
        private Label _lblEffectInfo;
        private readonly int _editId = -1;

        private static readonly Color ClrDark = Color.FromArgb(88, 24, 10);

        public AdjustmentEntryForm() { Build(); UpdateEffectInfo(); }
        public AdjustmentEntryForm(int id) { _editId = id; Build(); LoadRecord(); UpdateEffectInfo(); Text = "Edit Adjustment"; }

        private void Build()
        {
            Text = "Create Payroll Adjustment";
            Size = new Size(560, 560);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            BackColor = Color.White;
            Font = new Font("Tahoma", 9.5F);

            Panel content = new Panel { Dock = DockStyle.Fill, Padding = new Padding(15), AutoScroll = true };
            int y = 10, lx = 10, cx = 155, cw = 340, rh = 32;

            Lbl(content, "Employee *", lx, y);
            _cmbEmployee = new ComboBox { Location = new Point(cx, y), Width = cw, DropDownStyle = ComboBoxStyle.DropDownList };
            FillEmployees();
            content.Controls.Add(_cmbEmployee);
            y += rh;

            Lbl(content, "Category *", lx, y);
            _cmbCategory = new ComboBox { Location = new Point(cx, y), Width = 180, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbCategory.Items.AddRange(new object[] { "Bonus", "Allowance", "Deduction", "Loan", "Advance" });
            _cmbCategory.SelectedIndex = 0;
            _cmbCategory.SelectedIndexChanged += delegate { UpdateEffectInfo(); };
            content.Controls.Add(_cmbCategory);
            y += rh;

            Lbl(content, "Adjustment Type *", lx, y);
            _txtType = new TextBox { Location = new Point(cx, y), Width = cw };
            // Watermark hint (PlaceholderText not available in .NET 4.0)
            _txtType.Text = "";
            content.Controls.Add(_txtType);
            y += rh;

            Lbl(content, "Amount *", lx, y);
            _txtAmount = new TextBox { Location = new Point(cx, y), Width = 150, Text = "0" };
            content.Controls.Add(_txtAmount);
            y += rh;

            Lbl(content, "Calculation Mode", lx, y);
            _cmbCalcMode = new ComboBox { Location = new Point(cx, y), Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbCalcMode.Items.AddRange(new object[] { "Fixed", "Percentage" });
            _cmbCalcMode.SelectedIndex = 0;
            content.Controls.Add(_cmbCalcMode);
            y += rh;

            Lbl(content, "Start Period *", lx, y);
            _nudStartYear = new NumericUpDown { Location = new Point(cx, y), Width = 80, Minimum = 2020, Maximum = 2050, Value = DateTime.Now.Year };
            content.Controls.Add(_nudStartYear);
            _nudStartMonth = new NumericUpDown { Location = new Point(cx + 90, y), Width = 60, Minimum = 1, Maximum = 12, Value = DateTime.Now.Month };
            content.Controls.Add(_nudStartMonth);
            _nudStartYear.ValueChanged += delegate { UpdateEffectInfo(); };
            _nudStartMonth.ValueChanged += delegate { UpdateEffectInfo(); };
            y += rh;

            _chkRecurring = new CheckBox { Text = "Recurring (repeats each period)", Location = new Point(cx, y), AutoSize = true };
            _chkRecurring.CheckedChanged += delegate
            {
                _cmbFrequency.Enabled = _chkRecurring.Checked;
                _chkHasEnd.Enabled = _chkRecurring.Checked;
                if (!_chkRecurring.Checked)
                {
                    _chkHasEnd.Checked = false;
                    _nudEndYear.Enabled = false;
                    _nudEndMonth.Enabled = false;
                }
                UpdateEffectInfo();
            };
            Lbl(content, "Recurring", lx, y);
            content.Controls.Add(_chkRecurring);
            y += rh;

            Lbl(content, "Frequency", lx, y);
            _cmbFrequency = new ComboBox { Location = new Point(cx, y), Width = 150, DropDownStyle = ComboBoxStyle.DropDownList, Enabled = false };
            _cmbFrequency.Items.AddRange(new object[] { "Monthly", "Quarterly" });
            _cmbFrequency.SelectedIndex = 0;
            content.Controls.Add(_cmbFrequency);
            y += rh;

            _chkHasEnd = new CheckBox { Text = "Set end period", Location = new Point(cx, y), AutoSize = true, Enabled = false };
            _chkHasEnd.CheckedChanged += delegate
            {
                _nudEndYear.Enabled = _chkHasEnd.Checked;
                _nudEndMonth.Enabled = _chkHasEnd.Checked;
                UpdateEffectInfo();
            };
            Lbl(content, "End Period", lx, y);
            content.Controls.Add(_chkHasEnd);
            y += rh;

            _nudEndYear = new NumericUpDown { Location = new Point(cx, y), Width = 80, Minimum = 2020, Maximum = 2060, Value = DateTime.Now.Year + 1, Enabled = false };
            content.Controls.Add(_nudEndYear);
            _nudEndMonth = new NumericUpDown { Location = new Point(cx + 90, y), Width = 60, Minimum = 1, Maximum = 12, Value = 12, Enabled = false };
            content.Controls.Add(_nudEndMonth);
            y += rh;

            Lbl(content, "Notes", lx, y);
            _txtNotes = new TextBox { Location = new Point(cx, y), Width = cw, Height = 45, Multiline = true };
            content.Controls.Add(_txtNotes);
            y += 52;

            // Effect info label — communicates impact to user
            _lblEffectInfo = new Label
            {
                Location = new Point(lx, y), Size = new Size(500, 38),
                Font = new Font("Tahoma", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(46, 125, 50),
                BackColor = Color.FromArgb(232, 245, 233),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 0, 0),
                BorderStyle = BorderStyle.FixedSingle
            };
            content.Controls.Add(_lblEffectInfo);

            Controls.Add(content);

            Panel bar = new Panel { Dock = DockStyle.Bottom, Height = 50, BackColor = Color.FromArgb(245, 240, 235) };
            Button btnSave = new Button
            {
                Text = "Save", Size = new Size(90, 32), Location = new Point(330, 9),
                FlatStyle = FlatStyle.Flat, BackColor = ClrDark, ForeColor = Color.White,
                Font = new Font("Tahoma", 9.5F, FontStyle.Bold)
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += BtnSave_Click;
            Button btnCancel = new Button
            {
                Text = "Cancel", Size = new Size(90, 32), Location = new Point(430, 9),
                FlatStyle = FlatStyle.Flat, DialogResult = DialogResult.Cancel
            };
            bar.Controls.AddRange(new Control[] { btnSave, btnCancel });
            Controls.Add(bar);
            AcceptButton = btnSave;
            CancelButton = btnCancel;
        }

        private void UpdateEffectInfo()
        {
            string startPeriod = _nudStartYear.Value + "/" + ((int)_nudStartMonth.Value).ToString("D2");
            string cat = _cmbCategory.SelectedItem != null ? _cmbCategory.SelectedItem.ToString() : "adjustment";

            if (_chkRecurring != null && _chkRecurring.Checked)
            {
                if (_chkHasEnd != null && _chkHasEnd.Checked)
                    _lblEffectInfo.Text = "\u2139 This " + cat.ToLower() + " will affect payroll from " + startPeriod +
                        " until " + _nudEndYear.Value + "/" + ((int)_nudEndMonth.Value).ToString("D2");
                else
                    _lblEffectInfo.Text = "\u2139 This recurring " + cat.ToLower() + " will affect payroll from " + startPeriod + " (ongoing)";
            }
            else
            {
                _lblEffectInfo.Text = "\u2139 This " + cat.ToLower() + " will affect payroll for " + startPeriod + " only (one-time)";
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
                "SELECT * FROM EmployeePayrollAdjustments WHERE Id=@id", new SQLiteParameter("@id", _editId));
            if (dt.Rows.Count == 0) return;
            DataRow r = dt.Rows[0];

            int empId = Convert.ToInt32(r["EmployeeId"]);
            for (int i = 0; i < _cmbEmployee.Items.Count; i++)
            {
                CItem ci = _cmbEmployee.Items[i] as CItem;
                if (ci != null && ci.Id == empId) { _cmbEmployee.SelectedIndex = i; break; }
            }

            _cmbCategory.Text = r["Category"].ToString();
            _txtType.Text = r["AdjustmentType"].ToString();
            _txtAmount.Text = Convert.ToDouble(r["Amount"]).ToString("0.##");
            _cmbCalcMode.Text = r["CalculationMode"].ToString();

            // Parse start period (yyyy/mm)
            string startPeriod = r["StartPeriod"].ToString();
            if (startPeriod.Length >= 7)
            {
                _nudStartYear.Value = int.Parse(startPeriod.Substring(0, 4));
                _nudStartMonth.Value = int.Parse(startPeriod.Substring(5, 2));
            }

            _chkRecurring.Checked = Convert.ToInt32(r["Recurring"]) == 1;
            _cmbFrequency.Text = r["Frequency"].ToString();

            string endPeriod = r["EndPeriod"] != DBNull.Value ? r["EndPeriod"].ToString() : "";
            if (endPeriod.Length >= 7)
            {
                _chkHasEnd.Checked = true;
                _nudEndYear.Value = int.Parse(endPeriod.Substring(0, 4));
                _nudEndMonth.Value = int.Parse(endPeriod.Substring(5, 2));
            }

            _txtNotes.Text = r["Notes"] != DBNull.Value ? r["Notes"].ToString() : "";
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            CItem sel = _cmbEmployee.SelectedItem as CItem;
            if (sel == null || sel.Id == 0)
            { MessageBox.Show("Please select an employee.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            if (_txtType.Text.Trim().Length == 0)
            { MessageBox.Show("Please enter an adjustment type/description.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            double amount;
            if (!double.TryParse(_txtAmount.Text.Trim(), out amount) || amount <= 0)
            { MessageBox.Show("Amount must be a positive number.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            string category = _cmbCategory.Text;
            string startPeriod = _nudStartYear.Value + "/" + ((int)_nudStartMonth.Value).ToString("D2");
            string endPeriod = null;
            if (_chkRecurring.Checked && _chkHasEnd.Checked)
                endPeriod = _nudEndYear.Value + "/" + ((int)_nudEndMonth.Value).ToString("D2");
            else if (!_chkRecurring.Checked)
                endPeriod = startPeriod; // one-time: end = start

            // For loans/advances, set remaining balance = amount
            double? remainingBalance = null;
            if (category == "Loan" || category == "Advance")
                remainingBalance = amount;

            try
            {
                if (_editId < 0)
                {
                    DatabaseHelper.NonQuery(
                        @"INSERT INTO EmployeePayrollAdjustments
                          (EmployeeId, AdjustmentType, Category, Amount, CalculationMode,
                           Recurring, StartPeriod, EndPeriod, Frequency, RemainingBalance,
                           Active, Notes, CreatedBy, CreatedAt)
                          VALUES(@eid, @type, @cat, @amt, @mode, @rec, @sp, @ep, @freq, @bal,
                                 1, @notes, @by, @now)",
                        new SQLiteParameter("@eid", sel.Id),
                        new SQLiteParameter("@type", _txtType.Text.Trim()),
                        new SQLiteParameter("@cat", category),
                        new SQLiteParameter("@amt", amount),
                        new SQLiteParameter("@mode", _cmbCalcMode.Text),
                        new SQLiteParameter("@rec", _chkRecurring.Checked ? 1 : 0),
                        new SQLiteParameter("@sp", startPeriod),
                        new SQLiteParameter("@ep", endPeriod != null ? (object)endPeriod : DBNull.Value),
                        new SQLiteParameter("@freq", _cmbFrequency.Text),
                        new SQLiteParameter("@bal", remainingBalance.HasValue ? (object)remainingBalance.Value : DBNull.Value),
                        new SQLiteParameter("@notes", _txtNotes.Text.Trim()),
                        new SQLiteParameter("@by", "Admin"),
                        new SQLiteParameter("@now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")));

                    DatabaseHelper.LogAudit("AdjustmentCreated", "EmployeePayrollAdjustments", null,
                        sel.Id, amount, (int)_nudStartYear.Value, (int)_nudStartMonth.Value,
                        null, "Category=" + category + ",Type=" + _txtType.Text.Trim(),
                        "Created " + category.ToLower() + " adjustment");
                }
                else
                {
                    DatabaseHelper.NonQuery(
                        @"UPDATE EmployeePayrollAdjustments SET
                          EmployeeId=@eid, AdjustmentType=@type, Category=@cat, Amount=@amt,
                          CalculationMode=@mode, Recurring=@rec, StartPeriod=@sp, EndPeriod=@ep,
                          Frequency=@freq, RemainingBalance=@bal, Notes=@notes
                          WHERE Id=@id",
                        new SQLiteParameter("@eid", sel.Id),
                        new SQLiteParameter("@type", _txtType.Text.Trim()),
                        new SQLiteParameter("@cat", category),
                        new SQLiteParameter("@amt", amount),
                        new SQLiteParameter("@mode", _cmbCalcMode.Text),
                        new SQLiteParameter("@rec", _chkRecurring.Checked ? 1 : 0),
                        new SQLiteParameter("@sp", startPeriod),
                        new SQLiteParameter("@ep", endPeriod != null ? (object)endPeriod : DBNull.Value),
                        new SQLiteParameter("@freq", _cmbFrequency.Text),
                        new SQLiteParameter("@bal", remainingBalance.HasValue ? (object)remainingBalance.Value : DBNull.Value),
                        new SQLiteParameter("@notes", _txtNotes.Text.Trim()),
                        new SQLiteParameter("@id", _editId));

                    DatabaseHelper.LogAudit("AdjustmentUpdated", "EmployeePayrollAdjustments", _editId,
                        sel.Id, amount, (int)_nudStartYear.Value, (int)_nudStartMonth.Value,
                        null, "Category=" + category, "Updated adjustment");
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

