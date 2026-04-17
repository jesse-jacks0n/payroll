using System;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.Windows.Forms;

namespace payroll
{
    // ════════════════════════════════════════════════════════════════════
    //  PAYROLL GROUP PAGE — list all payroll groups with management
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Reusable list page for managing payroll groups.
    /// Groups sit between category defaults and employee overrides in the resolution pipeline.
    /// </summary>
    public class PayrollGroupPage : UserControl
    {
        private DataGridView _grid;
        private Label _lblCount;

        private static readonly Color ClrDark = Color.FromArgb(88, 24, 10);
        private static readonly Color ClrBg   = Color.FromArgb(255, 247, 243);

        public PayrollGroupPage()
        {
            Build();
            LoadData();
        }

        private void Build()
        {
            BackColor = ClrBg;
            Padding   = new Padding(10);

            Label title = new Label
            {
                Text = "Payroll Groups", Dock = DockStyle.Fill, Height = 40,
                Font = new Font("Tahoma", 16F, FontStyle.Bold),
                ForeColor = ClrDark, TextAlign = ContentAlignment.BottomLeft
            };

            Button btnHelp = ConfigPage.MakeHelpButton("Payroll Groups",
                "Payroll Groups provide group-level override rules for allowances and deductions.\n\n" +
                "RESOLUTION PRIORITY:\n" +
                "  1. Employee Package (highest priority)\n" +
                "  2. Payroll Group Rule \u2190 managed here\n" +
                "  3. Category System Default (lowest priority)\n\n" +
                "HOW TO USE:\n" +
                "\u2022 Create groups like 'Senior Staff', 'Field Workers', etc.\n" +
                "\u2022 Define per-component rules (fixed amounts, percentages)\n" +
                "\u2022 Assign employees to groups via the Employee form\n\n" +
                "Group rules are applied during payroll generation when an employee\n" +
                "has no personal override for a component.");

            Panel titleBar = new Panel { Dock = DockStyle.Top, Height = 40 };
            titleBar.Controls.Add(title);
            titleBar.Controls.Add(btnHelp);

            Label desc = new Label
            {
                Text = "Define group-level payroll rules. Groups override category defaults but are overridden by employee packages.",
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(100, 60, 40),
                Dock = DockStyle.Top, Height = 24
            };

            Panel sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(140, 42, 18) };

            Panel bar = new Panel { Dock = DockStyle.Top, Height = 45 };

            Button btnAdd = ConfigPage.MakeToolbarButton("Add Group", ConfigPage.IconPlus(), 0);
            btnAdd.Width = 100;
            btnAdd.Click += delegate { DoAdd(); };

            Button btnEdit = ConfigPage.MakeToolbarButton("Edit Rules", ConfigPage.IconPencil(), 105);
            btnEdit.Width = 95;
            btnEdit.Click += delegate { DoEdit(); };

            Button btnDel = ConfigPage.MakeToolbarButton("Delete", ConfigPage.IconTrash(), 205);
            btnDel.BackColor = Color.FromArgb(180, 60, 40);
            btnDel.Click += delegate { DoDelete(); };

            _lblCount = new Label
            {
                Location = new Point(300, 14), AutoSize = true,
                Font = new Font("Tahoma", 8.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(43, 87, 151)
            };

            bar.Controls.AddRange(new Control[] { btnAdd, btnEdit, btnDel, _lblCount });

            _grid = new DataGridView();
            ConfigPage.ApplyGridStyle(_grid);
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
                @"SELECT g.Id, g.Name, g.Description,
                         (SELECT COUNT(*) FROM PayrollGroupRules r WHERE r.GroupId=g.Id AND r.Active=1) AS 'Rules',
                         (SELECT COUNT(*) FROM Employees e WHERE e.GroupId=g.Id) AS 'Employees',
                         CASE g.Active WHEN 1 THEN 'Active' ELSE 'Inactive' END AS 'Status',
                         g.Priority
                  FROM PayrollGroups g
                  ORDER BY g.Priority, g.Name");

            ConfigPage.AddIndexColumn(dt);
            _grid.DataSource = dt;

            if (_grid.Columns.Contains("#"))
            { _grid.Columns["#"].Width = 35; _grid.Columns["#"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None; }
            if (_grid.Columns.Contains("Id"))
                _grid.Columns["Id"].Visible = false;

            _lblCount.Text = dt.Rows.Count + " group(s)";
        }

        private void DoAdd()
        {
            using (PayrollGroupEditForm f = new PayrollGroupEditForm())
                if (f.ShowDialog(FindForm()) == DialogResult.OK) LoadData();
        }

        private void DoEdit()
        {
            if (_grid.CurrentRow == null) return;
            int id = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            using (PayrollGroupEditForm f = new PayrollGroupEditForm(id))
                if (f.ShowDialog(FindForm()) == DialogResult.OK) LoadData();
        }

        private void DoDelete()
        {
            if (_grid.CurrentRow == null) return;
            int id = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            string nm = _grid.CurrentRow.Cells["Name"].Value.ToString();

            // Check if employees are assigned
            object empCount = DatabaseHelper.Scalar(
                "SELECT COUNT(*) FROM Employees WHERE GroupId=@gid",
                new SQLiteParameter("@gid", id));
            int ec = (empCount != null && empCount != DBNull.Value) ? Convert.ToInt32(empCount) : 0;
            if (ec > 0)
            {
                MessageBox.Show("Cannot delete '" + nm + "' — " + ec + " employee(s) are assigned.\n" +
                    "Reassign or remove employees from this group first.",
                    "In Use", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (MessageBox.Show("Delete group '" + nm + "' and all its rules?", "Confirm",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                DatabaseHelper.NonQuery("DELETE FROM PayrollGroupRules WHERE GroupId=@id",
                    new SQLiteParameter("@id", id));
                DatabaseHelper.NonQuery("DELETE FROM PayrollGroups WHERE Id=@id",
                    new SQLiteParameter("@id", id));
                LoadData();
            }
        }
    }

    // ════════════════════════════════════════════════════════════════════
    //  PAYROLL GROUP EDIT FORM — add/edit group + manage rules
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Form to create/edit a payroll group and manage its per-component rules.
    /// </summary>
    public class PayrollGroupEditForm : Form
    {
        private readonly int _editId;
        private TextBox _txtName;
        private TextBox _txtDesc;
        private NumericUpDown _nudPriority;
        private CheckBox _chkActive;
        private DataGridView _rulesGrid;

        private static readonly Color ClrDark = Color.FromArgb(88, 24, 10);

        public PayrollGroupEditForm() : this(-1) { }

        public PayrollGroupEditForm(int editId)
        {
            _editId = editId;
            Build();
            if (_editId > 0) LoadRecord();
        }

        private void Build()
        {
            Text            = _editId > 0 ? "Edit Payroll Group" : "Add Payroll Group";
            Size            = new Size(700, 520);
            StartPosition   = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimumSize     = new Size(600, 420);
            BackColor       = Color.White;
            Font            = new Font("Tahoma", 9.5F);

            // ── Group details panel ──
            Panel top = new Panel { Dock = DockStyle.Top, Height = 120, Padding = new Padding(12) };
            int y = 8, lx = 10, cx = 100, cw = 300;

            top.Controls.Add(new Label { Text = "Name *", Location = new Point(lx, y + 3), AutoSize = true,
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(80, 40, 20) });
            _txtName = new TextBox { Location = new Point(cx, y), Width = cw };
            top.Controls.Add(_txtName);
            y += 30;

            top.Controls.Add(new Label { Text = "Description", Location = new Point(lx, y + 3), AutoSize = true,
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(80, 40, 20) });
            _txtDesc = new TextBox { Location = new Point(cx, y), Width = cw };
            top.Controls.Add(_txtDesc);
            y += 30;

            top.Controls.Add(new Label { Text = "Priority", Location = new Point(lx, y + 3), AutoSize = true,
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(80, 40, 20) });
            _nudPriority = new NumericUpDown { Location = new Point(cx, y), Width = 60,
                Minimum = 0, Maximum = 100, Value = 0 };
            top.Controls.Add(_nudPriority);

            _chkActive = new CheckBox { Text = "Active", Location = new Point(cx + 80, y + 2),
                AutoSize = true, Checked = true };
            top.Controls.Add(_chkActive);

            // ── Rules section ──
            Panel sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(140, 42, 18) };

            Label lblRules = new Label
            {
                Text = "Group Rules — Component overrides applied to members of this group:",
                Dock = DockStyle.Top, Height = 24, Padding = new Padding(12, 4, 0, 0),
                Font = new Font("Tahoma", 9F, FontStyle.Bold), ForeColor = ClrDark,
                BackColor = Color.FromArgb(255, 250, 240)
            };

            Panel rulesBar = new Panel { Dock = DockStyle.Top, Height = 38 };
            Button btnAddRule = ConfigPage.MakeToolbarButton("Add Rule", ConfigPage.IconPlus(), 0);
            btnAddRule.Click += delegate { DoAddRule(); };
            Button btnDelRule = ConfigPage.MakeToolbarButton("Remove", ConfigPage.IconTrash(), 95);
            btnDelRule.BackColor = Color.FromArgb(180, 60, 40);
            btnDelRule.Click += delegate { DoDeleteRule(); };
            rulesBar.Controls.AddRange(new Control[] { btnAddRule, btnDelRule });

            _rulesGrid = new DataGridView();
            ConfigPage.ApplyGridStyle(_rulesGrid);
            _rulesGrid.Font = new Font("Tahoma", 9F);

            // ── Button bar ──
            Panel bar = new Panel { Dock = DockStyle.Bottom, Height = 48, BackColor = Color.FromArgb(245, 240, 235) };
            Button btnSave = new Button
            {
                Text = "Save Group", Size = new Size(100, 30), Location = new Point(460, 9),
                FlatStyle = FlatStyle.Flat, BackColor = ClrDark, ForeColor = Color.White,
                Font = new Font("Tahoma", 9.5F, FontStyle.Bold)
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += BtnSave_Click;

            Button btnCancel = new Button
            {
                Text = "Cancel", Size = new Size(85, 30), Location = new Point(570, 9),
                FlatStyle = FlatStyle.Flat, DialogResult = DialogResult.Cancel
            };
            bar.Controls.AddRange(new Control[] { btnSave, btnCancel });
            CancelButton = btnCancel;

            Controls.Add(_rulesGrid);
            Controls.Add(rulesBar);
            Controls.Add(lblRules);
            Controls.Add(sep);
            Controls.Add(top);
            Controls.Add(bar);
        }

        private void LoadRecord()
        {
            DataTable dt = DatabaseHelper.Query(
                "SELECT Name, Description, Priority, Active FROM PayrollGroups WHERE Id=@id",
                new SQLiteParameter("@id", _editId));
            if (dt.Rows.Count == 0) return;

            _txtName.Text = dt.Rows[0]["Name"].ToString();
            _txtDesc.Text = dt.Rows[0]["Description"] != DBNull.Value ? dt.Rows[0]["Description"].ToString() : "";
            _nudPriority.Value = Convert.ToInt32(dt.Rows[0]["Priority"]);
            _chkActive.Checked = Convert.ToInt32(dt.Rows[0]["Active"]) == 1;

            LoadRules();
        }

        private void LoadRules()
        {
            if (_editId <= 0) return;

            DataTable dt = DatabaseHelper.Query(
                @"SELECT r.Id, pc.Name AS 'Component', pc.CategoryType AS 'Type',
                         r.CalcMode AS 'Calc Mode', r.FixedAmount AS 'Fixed Amt',
                         CASE WHEN r.Percentage > 0 THEN r.Percentage ELSE NULL END AS 'Pct (%)',
                         r.BaseSource AS 'Base',
                         CASE r.Active WHEN 1 THEN 'Active' ELSE 'Inactive' END AS 'Status'
                  FROM PayrollGroupRules r
                  INNER JOIN PayrollCategories pc ON r.CategoryId = pc.Id
                  WHERE r.GroupId = @gid
                  ORDER BY pc.CategoryType, pc.Name",
                new SQLiteParameter("@gid", _editId));

            ConfigPage.AddIndexColumn(dt);
            _rulesGrid.DataSource = dt;

            if (_rulesGrid.Columns.Contains("#"))
            { _rulesGrid.Columns["#"].Width = 35; _rulesGrid.Columns["#"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None; }
            if (_rulesGrid.Columns.Contains("Id"))
                _rulesGrid.Columns["Id"].Visible = false;
            if (_rulesGrid.Columns.Contains("Fixed Amt"))
                _rulesGrid.Columns["Fixed Amt"].DefaultCellStyle.Format = "N2";
        }

        private void DoAddRule()
        {
            if (_editId <= 0)
            {
                MessageBox.Show("Save the group first before adding rules.", "Info",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (GroupRuleEntryForm f = new GroupRuleEntryForm(_editId))
            {
                if (f.ShowDialog(this) == DialogResult.OK)
                    LoadRules();
            }
        }

        private void DoDeleteRule()
        {
            if (_rulesGrid.CurrentRow == null) return;
            int ruleId = Convert.ToInt32(_rulesGrid.CurrentRow.Cells["Id"].Value);
            string comp = _rulesGrid.CurrentRow.Cells["Component"].Value.ToString();

            if (MessageBox.Show("Remove rule for '" + comp + "'?", "Confirm",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                DatabaseHelper.NonQuery("DELETE FROM PayrollGroupRules WHERE Id=@id",
                    new SQLiteParameter("@id", ruleId));
                LoadRules();
            }
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            string name = _txtName.Text.Trim();
            if (string.IsNullOrEmpty(name))
            {
                MessageBox.Show("Group name is required.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtName.Focus();
                return;
            }

            try
            {
                if (_editId <= 0)
                {
                    DatabaseHelper.NonQuery(
                        @"INSERT INTO PayrollGroups (Name, Description, Priority, Active, CreatedAt)
                          VALUES(@n, @d, @p, @a, @ts)",
                        new SQLiteParameter("@n", name),
                        new SQLiteParameter("@d", _txtDesc.Text.Trim()),
                        new SQLiteParameter("@p", (int)_nudPriority.Value),
                        new SQLiteParameter("@a", _chkActive.Checked ? 1 : 0),
                        new SQLiteParameter("@ts", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")));
                }
                else
                {
                    DatabaseHelper.NonQuery(
                        "UPDATE PayrollGroups SET Name=@n, Description=@d, Priority=@p, Active=@a WHERE Id=@id",
                        new SQLiteParameter("@n", name),
                        new SQLiteParameter("@d", _txtDesc.Text.Trim()),
                        new SQLiteParameter("@p", (int)_nudPriority.Value),
                        new SQLiteParameter("@a", _chkActive.Checked ? 1 : 0),
                        new SQLiteParameter("@id", _editId));
                }

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error saving: " + ex.Message, "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    // ════════════════════════════════════════════════════════════════════
    //  GROUP RULE ENTRY FORM — add a single component rule to a group
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Dialog for adding a single component rule to a payroll group.
    /// </summary>
    public class GroupRuleEntryForm : Form
    {
        private readonly int _groupId;
        private ComboBox _cmbCategory;
        private ComboBox _cmbCalcMode;
        private TextBox _txtFixed;
        private TextBox _txtPct;
        private ComboBox _cmbBase;

        private static readonly Color ClrDark = Color.FromArgb(88, 24, 10);

        public GroupRuleEntryForm(int groupId)
        {
            _groupId = groupId;
            Build();
        }

        private void Build()
        {
            Text            = "Add Group Rule";
            Size            = new Size(440, 300);
            StartPosition   = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox     = false;
            MinimizeBox     = false;
            BackColor       = Color.White;
            Font            = new Font("Tahoma", 9.5F);

            Panel content = new Panel { Dock = DockStyle.Fill, Padding = new Padding(15) };
            int y = 8, lx = 10, cx = 120, cw = 260;

            content.Controls.Add(new Label { Text = "Component *", Location = new Point(lx, y + 3), AutoSize = true,
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(80, 40, 20) });
            _cmbCategory = new ComboBox { Location = new Point(cx, y), Width = cw,
                DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbCategory.Items.Add(new CItem(0, "-- Select --"));
            DataTable cats = DatabaseHelper.Query(
                @"SELECT Id, CategoryType || ': ' || Name AS Display
                  FROM PayrollCategories WHERE Discontinued=0
                  ORDER BY CategoryType, Name");
            foreach (DataRow r in cats.Rows)
                _cmbCategory.Items.Add(new CItem(Convert.ToInt32(r["Id"]), r["Display"].ToString()));
            _cmbCategory.SelectedIndex = 0;
            content.Controls.Add(_cmbCategory);
            y += 34;

            content.Controls.Add(new Label { Text = "Calc Mode *", Location = new Point(lx, y + 3), AutoSize = true,
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(80, 40, 20) });
            _cmbCalcMode = new ComboBox { Location = new Point(cx, y), Width = 140,
                DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbCalcMode.Items.AddRange(new object[] { "Fixed", "Percentage", "Hybrid" });
            _cmbCalcMode.SelectedIndex = 0;
            content.Controls.Add(_cmbCalcMode);
            y += 34;

            content.Controls.Add(new Label { Text = "Fixed Amount", Location = new Point(lx, y + 3), AutoSize = true,
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(80, 40, 20) });
            _txtFixed = new TextBox { Location = new Point(cx, y), Width = 140, Text = "0" };
            content.Controls.Add(_txtFixed);
            y += 34;

            content.Controls.Add(new Label { Text = "Percentage", Location = new Point(lx, y + 3), AutoSize = true,
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(80, 40, 20) });
            _txtPct = new TextBox { Location = new Point(cx, y), Width = 80, Text = "0" };
            content.Controls.Add(_txtPct);
            content.Controls.Add(new Label { Text = "% of base", Location = new Point(cx + 85, y + 3), AutoSize = true,
                Font = new Font("Tahoma", 8F, FontStyle.Italic), ForeColor = Color.Gray });
            y += 34;

            content.Controls.Add(new Label { Text = "Base Source", Location = new Point(lx, y + 3), AutoSize = true,
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(80, 40, 20) });
            _cmbBase = new ComboBox { Location = new Point(cx, y), Width = 140,
                DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbBase.Items.AddRange(new object[] { "Basic", "Gross", "Taxable", "HourlyRate" });
            _cmbBase.SelectedIndex = 0;
            content.Controls.Add(_cmbBase);

            Controls.Add(content);

            Panel bar = new Panel { Dock = DockStyle.Bottom, Height = 48, BackColor = Color.FromArgb(245, 240, 235) };
            Button btnSave = new Button
            {
                Text = "Save", Size = new Size(85, 30), Location = new Point(220, 9),
                FlatStyle = FlatStyle.Flat, BackColor = ClrDark, ForeColor = Color.White,
                Font = new Font("Tahoma", 9.5F, FontStyle.Bold)
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += BtnSave_Click;
            Button btnCancel = new Button
            {
                Text = "Cancel", Size = new Size(85, 30), Location = new Point(315, 9),
                FlatStyle = FlatStyle.Flat, DialogResult = DialogResult.Cancel
            };
            bar.Controls.AddRange(new Control[] { btnSave, btnCancel });
            Controls.Add(bar);
            AcceptButton = btnSave;
            CancelButton = btnCancel;
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            CItem sel = _cmbCategory.SelectedItem as CItem;
            if (sel == null || sel.Id == 0)
            {
                MessageBox.Show("Please select a component.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            double fixedAmt;
            if (!double.TryParse(_txtFixed.Text.Trim(), out fixedAmt)) fixedAmt = 0;
            double pct;
            if (!double.TryParse(_txtPct.Text.Trim(), out pct)) pct = 0;

            string calcMode = _cmbCalcMode.SelectedItem.ToString();
            string baseSrc = _cmbBase.SelectedItem.ToString();

            try
            {
                // Check for duplicate rule
                object existing = DatabaseHelper.Scalar(
                    "SELECT Id FROM PayrollGroupRules WHERE GroupId=@gid AND CategoryId=@cid",
                    new SQLiteParameter("@gid", _groupId),
                    new SQLiteParameter("@cid", sel.Id));
                if (existing != null && existing != DBNull.Value)
                {
                    // Update existing
                    DatabaseHelper.NonQuery(
                        "UPDATE PayrollGroupRules SET CalcMode=@cm, FixedAmount=@fa, Percentage=@pct, BaseSource=@bs, Active=1 WHERE Id=@id",
                        new SQLiteParameter("@cm", calcMode),
                        new SQLiteParameter("@fa", fixedAmt),
                        new SQLiteParameter("@pct", pct),
                        new SQLiteParameter("@bs", baseSrc),
                        new SQLiteParameter("@id", Convert.ToInt32(existing)));
                }
                else
                {
                    DatabaseHelper.NonQuery(
                        @"INSERT INTO PayrollGroupRules (GroupId, CategoryId, CalcMode, FixedAmount, Percentage, BaseSource, Active)
                          VALUES(@gid, @cid, @cm, @fa, @pct, @bs, 1)",
                        new SQLiteParameter("@gid", _groupId),
                        new SQLiteParameter("@cid", sel.Id),
                        new SQLiteParameter("@cm", calcMode),
                        new SQLiteParameter("@fa", fixedAmt),
                        new SQLiteParameter("@pct", pct),
                        new SQLiteParameter("@bs", baseSrc));
                }

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error saving rule: " + ex.Message, "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}

