using System;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.Windows.Forms;

namespace payroll
{
    /// <summary>
    /// Dialog to manage per-employee payroll category assignments
    /// (allowances, deductions, bonuses, etc.) with specific amounts.
    /// </summary>
    public class EmployeeCategoriesForm : Form
    {
        private readonly int _empId;
        private DataGridView _grid;
        private Label _lblEmpName;

        private static readonly Color ClrDark = Color.FromArgb(88, 24, 10);

        public EmployeeCategoriesForm(int employeeId)
        {
            _empId = employeeId;
            Build();
            LoadData();
        }

        private void Build()
        {
            Text            = "Employee Allowances & Deductions";
            Size            = new Size(700, 500);
            StartPosition   = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimumSize     = new Size(600, 400);
            BackColor       = Color.White;
            Font            = new Font("Tahoma", 9F);

            // ── Employee name header ──────────────────────────
            _lblEmpName = new Label
            {
                Dock = DockStyle.Top, Height = 35,
                Font = new Font("Tahoma", 11F, FontStyle.Bold),
                ForeColor = ClrDark, BackColor = Color.FromArgb(252, 248, 244),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(12, 0, 0, 0)
            };

            // Fetch employee name
            DataTable dtEmp = DatabaseHelper.Query(
                @"SELECT p.PersonName, e.StaffNo FROM Employees e
                  INNER JOIN Persons p ON e.PersonId = p.Id WHERE e.Id=@id",
                new SQLiteParameter("@id", _empId));
            if (dtEmp.Rows.Count > 0)
            {
                string name = dtEmp.Rows[0]["PersonName"].ToString();
                string staff = dtEmp.Rows[0]["StaffNo"].ToString();
                _lblEmpName.Text = name + (staff.Length > 0 ? "  (" + staff + ")" : "");
            }

            Panel sep = new Panel { Dock = DockStyle.Top, Height = 2, BackColor = Color.FromArgb(140, 42, 18) };

            // ── Toolbar ──────────────────────────────────────
            Panel bar = new Panel { Dock = DockStyle.Top, Height = 42 };

            Button btnAdd = ConfigPage.MakeToolbarButton("Add", ConfigPage.IconPlus(), 0);
            btnAdd.Click += delegate { DoAdd(); };

            Button btnEdit = ConfigPage.MakeToolbarButton("Edit", ConfigPage.IconPencil(), 90);
            btnEdit.Click += delegate { DoEdit(); };

            Button btnDel = ConfigPage.MakeToolbarButton("Delete", ConfigPage.IconTrash(), 180);
            btnDel.BackColor = Color.FromArgb(180, 60, 40);
            btnDel.Click += delegate { DoDelete(); };

            bar.Controls.AddRange(new Control[] { btnAdd, btnEdit, btnDel });

            // ── Grid ─────────────────────────────────────────
            _grid = new DataGridView();
            ConfigPage.ApplyGridStyle(_grid);
            _grid.Font = new Font("Tahoma", 9F);
            _grid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            { if (e.RowIndex >= 0) DoEdit(); };

            // ── Close button ─────────────────────────────────
            Panel bottomBar = new Panel { Dock = DockStyle.Bottom, Height = 45, BackColor = Color.FromArgb(245, 240, 235) };
            Button btnClose = new Button
            {
                Text = "Close", Size = new Size(90, 30), Location = new Point(10, 8),
                FlatStyle = FlatStyle.Flat, DialogResult = DialogResult.Cancel
            };
            bottomBar.Controls.Add(btnClose);
            CancelButton = btnClose;

            Controls.Add(_grid);
            Controls.Add(bar);
            Controls.Add(sep);
            Controls.Add(_lblEmpName);
            Controls.Add(bottomBar);
        }

        private void LoadData()
        {
            DataTable dt = DatabaseHelper.Query(
                @"SELECT ec.Id, pc.CategoryType AS 'Type', pc.Name AS 'Category',
                         ec.Amount,
                         CASE WHEN ec.CalcMode IS NOT NULL AND ec.CalcMode <> '' THEN ec.CalcMode ELSE pc.CalcMode END AS 'Calc Mode',
                         CASE WHEN ec.Percentage > 0 THEN ec.Percentage
                              WHEN pc.Percentage > 0 THEN pc.Percentage ELSE NULL END AS 'Pct (%)',
                         COALESCE(pc.BaseSource, 'Basic') AS 'Base',
                         'Employee Package' AS 'Source'
                  FROM EmployeeCategories ec
                  INNER JOIN PayrollCategories pc ON ec.CategoryId = pc.Id
                  WHERE ec.EmployeeId = @eid
                  ORDER BY pc.CategoryType, pc.Name",
                new SQLiteParameter("@eid", _empId));

            ConfigPage.AddIndexColumn(dt);
            _grid.DataSource = dt;

            if (_grid.Columns.Contains("#"))
            { _grid.Columns["#"].Width = 35; _grid.Columns["#"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None; }
            if (_grid.Columns.Contains("Id"))
                _grid.Columns["Id"].Visible = false;
            if (_grid.Columns.Contains("Amount"))
                _grid.Columns["Amount"].DefaultCellStyle.Format = "N2";
        }

        // ─────────────────────────────────────────────────────
        //  ADD — pick a category and enter amount
        // ─────────────────────────────────────────────────────
        private void DoAdd()
        {
            using (EmployeeCategoryEntryForm f = new EmployeeCategoryEntryForm(_empId))
            {
                if (f.ShowDialog(this) == DialogResult.OK)
                    LoadData();
            }
        }

        // ─────────────────────────────────────────────────────
        //  EDIT — change amount of existing assignment
        // ─────────────────────────────────────────────────────
        private void DoEdit()
        {
            if (_grid.CurrentRow == null) return;
            int ecId = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            using (EmployeeCategoryEntryForm f = new EmployeeCategoryEntryForm(_empId, ecId))
            {
                if (f.ShowDialog(this) == DialogResult.OK)
                    LoadData();
            }
        }

        // ─────────────────────────────────────────────────────
        //  DELETE
        // ─────────────────────────────────────────────────────
        private void DoDelete()
        {
            if (_grid.CurrentRow == null) return;
            int ecId = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            string catName = _grid.CurrentRow.Cells["Category"].Value.ToString();
            if (MessageBox.Show("Remove '" + catName + "' assignment?", "Confirm",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                DatabaseHelper.NonQuery("DELETE FROM EmployeeCategories WHERE Id=@id",
                    new SQLiteParameter("@id", ecId));
                LoadData();
            }
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  ENTRY FORM — add/edit a single employee–category link
    // ═══════════════════════════════════════════════════════════
    /// <summary>
    /// Small dialog for adding or editing a single employee-category assignment.
    /// Supports full CalcMode/Percentage/Amount override.
    /// </summary>
    public class EmployeeCategoryEntryForm : Form
    {
        private readonly int _empId;
        private readonly int _editId;   // EmployeeCategories.Id (-1 = add)
        private ComboBox _cmbCategory;
        private ComboBox _cmbCalcMode;
        private TextBox _txtAmount;
        private TextBox _txtPercentage;
        private Label _lblPctHint;

        private static readonly Color ClrDark = Color.FromArgb(88, 24, 10);

        public EmployeeCategoryEntryForm(int empId) : this(empId, -1) { }

        public EmployeeCategoryEntryForm(int empId, int editId)
        {
            _empId  = empId;
            _editId = editId;
            Build();
            if (_editId > 0) LoadRecord();
        }

        private void Build()
        {
            Text            = _editId > 0 ? "Edit Assignment" : "Add Category Assignment";
            Size            = new Size(440, 280);
            StartPosition   = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox     = false;
            MinimizeBox     = false;
            BackColor       = Color.White;
            Font            = new Font("Tahoma", 9.5F);

            Panel content = new Panel { Dock = DockStyle.Fill, Padding = new Padding(15) };
            int y = 12, lx = 10, cx = 120, cw = 260;

            content.Controls.Add(new Label
            {
                Text = "Category *", Location = new Point(lx, y + 3), AutoSize = true,
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(80, 40, 20)
            });

            _cmbCategory = new ComboBox
            {
                Location = new Point(cx, y), Width = cw,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            FillCategories();
            content.Controls.Add(_cmbCategory);
            y += 34;

            content.Controls.Add(new Label
            {
                Text = "Calc Mode", Location = new Point(lx, y + 3), AutoSize = true,
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(80, 40, 20)
            });

            _cmbCalcMode = new ComboBox
            {
                Location = new Point(cx, y), Width = 140,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cmbCalcMode.Items.AddRange(new object[] { "(Use Category Default)", "Fixed", "Percentage", "Hybrid" });
            _cmbCalcMode.SelectedIndex = 0;
            _cmbCalcMode.SelectedIndexChanged += delegate { UpdatePctVisibility(); };
            content.Controls.Add(_cmbCalcMode);
            y += 34;

            content.Controls.Add(new Label
            {
                Text = "Amount *", Location = new Point(lx, y + 3), AutoSize = true,
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(80, 40, 20)
            });

            _txtAmount = new TextBox { Location = new Point(cx, y), Width = 140, Text = "0" };
            content.Controls.Add(_txtAmount);
            y += 34;

            content.Controls.Add(new Label
            {
                Text = "Percentage", Location = new Point(lx, y + 3), AutoSize = true,
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(80, 40, 20)
            });

            _txtPercentage = new TextBox { Location = new Point(cx, y), Width = 80, Text = "0" };
            content.Controls.Add(_txtPercentage);

            _lblPctHint = new Label
            {
                Text = "% of base", Location = new Point(cx + 85, y + 3), AutoSize = true,
                Font = new Font("Tahoma", 8F, FontStyle.Italic), ForeColor = Color.Gray
            };
            content.Controls.Add(_lblPctHint);

            UpdatePctVisibility();

            Controls.Add(content);

            // ── Button bar ───────────────────────────────────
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

        private void UpdatePctVisibility()
        {
            string mode = _cmbCalcMode.SelectedItem != null ? _cmbCalcMode.SelectedItem.ToString() : "";
            bool showPct = mode == "Percentage" || mode == "Hybrid";
            _txtPercentage.Enabled = showPct;
            _lblPctHint.Visible = showPct;
        }

        private void FillCategories()
        {
            _cmbCategory.Items.Clear();
            _cmbCategory.Items.Add(new CItem(0, "-- Select --"));

            // Show all active categories (allowances, deductions, bonuses, relief)
            DataTable dt = DatabaseHelper.Query(
                @"SELECT Id, CategoryType || ': ' || Name AS Display
                  FROM PayrollCategories
                  WHERE Discontinued = 0
                  ORDER BY CategoryType, Name");

            foreach (DataRow r in dt.Rows)
                _cmbCategory.Items.Add(new CItem(Convert.ToInt32(r["Id"]), r["Display"].ToString()));

            _cmbCategory.SelectedIndex = 0;
        }

        private void LoadRecord()
        {
            DataTable dt = DatabaseHelper.Query(
                "SELECT CategoryId, Amount, CalcMode, Percentage FROM EmployeeCategories WHERE Id=@id",
                new SQLiteParameter("@id", _editId));
            if (dt.Rows.Count == 0) return;

            int catId = Convert.ToInt32(dt.Rows[0]["CategoryId"]);
            double amt = Convert.ToDouble(dt.Rows[0]["Amount"]);
            string cm = dt.Rows[0]["CalcMode"] != DBNull.Value ? dt.Rows[0]["CalcMode"].ToString() : "";
            double pct = dt.Rows[0]["Percentage"] != DBNull.Value ? Convert.ToDouble(dt.Rows[0]["Percentage"]) : 0;

            // Select category in combo
            for (int i = 0; i < _cmbCategory.Items.Count; i++)
            {
                CItem ci = _cmbCategory.Items[i] as CItem;
                if (ci != null && ci.Id == catId) { _cmbCategory.SelectedIndex = i; break; }
            }
            _txtAmount.Text = amt.ToString("0.##");

            // Set CalcMode
            if (!string.IsNullOrEmpty(cm))
            {
                for (int i = 0; i < _cmbCalcMode.Items.Count; i++)
                {
                    if (_cmbCalcMode.Items[i].ToString() == cm)
                    { _cmbCalcMode.SelectedIndex = i; break; }
                }
            }
            _txtPercentage.Text = pct.ToString("0.##");
            UpdatePctVisibility();
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            CItem sel = _cmbCategory.SelectedItem as CItem;
            if (sel == null || sel.Id == 0)
            {
                MessageBox.Show("Please select a category.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _cmbCategory.Focus();
                return;
            }

            double amount;
            if (!double.TryParse(_txtAmount.Text.Trim(), out amount) || amount < 0)
            {
                MessageBox.Show("Amount must be a valid non-negative number.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtAmount.Focus();
                return;
            }

            double percentage = 0;
            if (!string.IsNullOrEmpty(_txtPercentage.Text.Trim()))
                double.TryParse(_txtPercentage.Text.Trim(), out percentage);

            // CalcMode: null/empty means "use category default"
            string calcModeStr = _cmbCalcMode.SelectedItem != null ? _cmbCalcMode.SelectedItem.ToString() : "";
            string calcMode = null;
            if (calcModeStr != "(Use Category Default)" && !string.IsNullOrEmpty(calcModeStr))
                calcMode = calcModeStr;

            try
            {
                if (_editId < 0)
                {
                    // Check for duplicate assignment
                    object existing = DatabaseHelper.Scalar(
                        "SELECT Id FROM EmployeeCategories WHERE EmployeeId=@eid AND CategoryId=@cid",
                        new SQLiteParameter("@eid", _empId),
                        new SQLiteParameter("@cid", sel.Id));

                    if (existing != null && existing != DBNull.Value)
                    {
                        MessageBox.Show("This category is already assigned to this employee.\nUse Edit to change the amount.",
                            "Duplicate", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    DatabaseHelper.NonQuery(
                        "INSERT INTO EmployeeCategories (EmployeeId, CategoryId, Amount, CalcMode, Percentage) VALUES(@eid, @cid, @amt, @cm, @pct)",
                        new SQLiteParameter("@eid", _empId),
                        new SQLiteParameter("@cid", sel.Id),
                        new SQLiteParameter("@amt", amount),
                        new SQLiteParameter("@cm", (object)calcMode ?? DBNull.Value),
                        new SQLiteParameter("@pct", percentage));
                }
                else
                {
                    DatabaseHelper.NonQuery(
                        "UPDATE EmployeeCategories SET CategoryId=@cid, Amount=@amt, CalcMode=@cm, Percentage=@pct WHERE Id=@id",
                        new SQLiteParameter("@cid", sel.Id),
                        new SQLiteParameter("@amt", amount),
                        new SQLiteParameter("@cm", (object)calcMode ?? DBNull.Value),
                        new SQLiteParameter("@pct", percentage),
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
}

