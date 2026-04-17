using System;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.Windows.Forms;

namespace payroll
{
    /// <summary>
    /// Reusable list page for any payroll category type
    /// (Allowance, Bonus, PersonalRelief, Deduction).
    /// Shows system templates separately from custom company items.
    /// Toolbar with Add/Edit/Delete icons + export; no action columns in grid.
    /// </summary>
    public class PayrollCategoryPage : UserControl
    {
        private readonly string _catType;
        private readonly string _label;
        private DataGridView _grid;
        private Label _lblSystemCount, _lblCustomCount;

        private static readonly Color ClrDark = Color.FromArgb(88, 24, 10);
        private static readonly Color ClrBg   = Color.FromArgb(255, 247, 243);

        public PayrollCategoryPage(string categoryType, string displayLabel)
        {
            _catType = categoryType;
            _label   = displayLabel;
            Build();
            LoadData();
        }

        private void Build()
        {
            BackColor = ClrBg;
            Padding   = new Padding(10);

            Label title = new Label
            {
                Text = _label, Dock = DockStyle.Fill, Height = 40,
                Font = new Font("Tahoma", 16F, FontStyle.Bold),
                ForeColor = ClrDark, TextAlign = ContentAlignment.BottomLeft
            };

            Button btnHelp = ConfigPage.MakeHelpButton(_label,
                "Manage payroll " + _label.ToLower() + " components.\n\n" +
                "SYSTEM COMPONENTS (protected templates):\n" +
                "\u2022 Cannot be deleted or renamed\n" +
                "\u2022 Can activate/deactivate, set calculation rules, base source\n" +
                "\u2022 Supports Fixed, Percentage, Hybrid, Tier/Band, Global modes\n\n" +
                "CUSTOM COMPONENTS:\n" +
                "\u2022 Create under Other Allowances / Other Deductions\n" +
                "\u2022 Full control over name, rules, and visibility\n\n" +
                "CALCULATION MODES:\n" +
                "\u2022 Fixed — e.g., transport = 3,000\n" +
                "\u2022 Percentage — e.g., house allow = 15% of basic\n" +
                "\u2022 Hybrid — fixed + percentage combined\n" +
                "\u2022 Tier/Band — by salary range, job grade, or department\n" +
                "\u2022 Global Rule — one rule for all eligible employees");

            Panel titleBar = new Panel { Dock = DockStyle.Top, Height = 40 };
            titleBar.Controls.Add(title);
            titleBar.Controls.Add(btnHelp);

            Label desc = new Label
            {
                Text = "Configure payroll " + _label.ToLower() + " — system templates and custom company components.",
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(100, 60, 40),
                Dock = DockStyle.Top, Height = 24
            };

            Panel sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(140, 42, 18) };

            // ── Toolbar ────────────────────────────────────
            Panel bar = new Panel { Dock = DockStyle.Top, Height = 45 };

            Button btnAdd = ConfigPage.MakeToolbarButton("Add Custom", ConfigPage.IconPlus(), 0);
            btnAdd.Width = 100;
            btnAdd.Click += delegate { DoAdd(); };

            Button btnEdit = ConfigPage.MakeToolbarButton("Edit Rules", ConfigPage.IconPencil(), 105);
            btnEdit.Width = 95;
            btnEdit.Click += delegate { DoEdit(); };

            Button btnDel = ConfigPage.MakeToolbarButton("Delete", ConfigPage.IconTrash(), 205);
            btnDel.BackColor = Color.FromArgb(180, 60, 40);
            btnDel.Click += delegate { DoDelete(); };

            // ── Export buttons ──
            Button btnExcel = ConfigPage.MakeToolbarButton("Excel", ConfigPage.IconExcel(), 295);
            btnExcel.Size = new Size(75, 30);
            btnExcel.BackColor = Color.FromArgb(33, 115, 70);
            btnExcel.Click += delegate
            {
                ConfigPage.ExportExcel(_grid.DataSource as DataTable,
                    _label, "All " + _label,
                    _label.Replace(" ", "_") + ".xls", this);
            };

            Button btnWord = ConfigPage.MakeToolbarButton("Word", ConfigPage.IconWord(), 375);
            btnWord.Size = new Size(80, 30);
            btnWord.BackColor = Color.FromArgb(43, 87, 151);
            btnWord.Click += delegate
            {
                ConfigPage.ExportWord(_grid.DataSource as DataTable,
                    _label, "All " + _label,
                    _label.Replace(" ", "_") + ".doc", this);
            };

            Button btnPrint = ConfigPage.MakeToolbarButton("Print", ConfigPage.IconPrint(), 460);
            btnPrint.Size = new Size(75, 30);
            btnPrint.BackColor = Color.FromArgb(120, 60, 30);
            btnPrint.Click += delegate
            {
                ConfigPage.OpenPrintPreview(_grid.DataSource as DataTable,
                    _label, "All " + _label, this);
            };

            _lblSystemCount = new Label
            {
                Location = new Point(545, 6), AutoSize = true,
                Font = new Font("Tahoma", 8F, FontStyle.Bold),
                ForeColor = Color.FromArgb(43, 87, 151)
            };
            _lblCustomCount = new Label
            {
                Location = new Point(545, 22), AutoSize = true,
                Font = new Font("Tahoma", 8F),
                ForeColor = Color.FromArgb(100, 80, 60)
            };

            bar.Controls.AddRange(new Control[] { btnAdd, btnEdit, btnDel, btnExcel, btnWord, btnPrint,
                _lblSystemCount, _lblCustomCount });

            _grid = new DataGridView();
            ConfigPage.ApplyGridStyle(_grid);
            _grid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            { if (e.RowIndex >= 0) DoEdit(); };
            _grid.CellFormatting += Grid_CellFormatting;

            Controls.Add(_grid);
            Controls.Add(bar);
            Controls.Add(sep);
            Controls.Add(desc);
            Controls.Add(titleBar);
        }

        private void Grid_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (_grid.Columns[e.ColumnIndex].Name == "Type" && e.Value != null)
            {
                string val = e.Value.ToString();
                if (val == "System")
                {
                    e.CellStyle.ForeColor = Color.FromArgb(43, 87, 151);
                    e.CellStyle.Font = new Font("Tahoma", 8.5F, FontStyle.Bold);
                }
                else if (val == "Custom")
                {
                    e.CellStyle.ForeColor = Color.FromArgb(100, 80, 60);
                }
            }
            if (_grid.Columns[e.ColumnIndex].Name == "Calc Mode" && e.Value != null)
            {
                string val = e.Value.ToString();
                if (val != "Fixed") e.CellStyle.ForeColor = Color.FromArgb(46, 125, 50);
            }
        }

        private void LoadData()
        {
            DataTable dt = DatabaseHelper.Query(
                @"SELECT Id, Name,
                   CASE WHEN IsSystem=1 THEN 'System' ELSE 'Custom' END AS 'Type',
                   CalcMode AS 'Calc Mode',
                   BaseSource AS 'Base',
                   PresumedValue AS 'Fixed Value',
                   CASE WHEN Percentage > 0 THEN Percentage ELSE NULL END AS 'Pct (%)',
                   CASE SelectedByDefault WHEN 1 THEN 'Yes' ELSE 'No' END AS 'Default',
                   CASE Discontinued WHEN 1 THEN 'Inactive' ELSE 'Active' END AS 'Status',
                   DisplayOrder
                   FROM PayrollCategories WHERE CategoryType=@t ORDER BY IsSystem DESC, DisplayOrder, Name",
                new SQLiteParameter("@t", _catType));

            ConfigPage.AddIndexColumn(dt);
            _grid.DataSource = dt;

            if (_grid.Columns.Contains("#"))
            { _grid.Columns["#"].Width = 40; _grid.Columns["#"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None; }
            if (_grid.Columns.Contains("Id"))
                _grid.Columns["Id"].Visible = false;
            if (_grid.Columns.Contains("DisplayOrder"))
                _grid.Columns["DisplayOrder"].Visible = false;

            // Count system vs custom
            int sys = 0, cust = 0;
            foreach (DataRow row in dt.Rows)
            {
                if (row["Type"] != DBNull.Value && row["Type"].ToString() == "System") sys++;
                else cust++;
            }
            _lblSystemCount.Text = sys + " system template(s)";
            _lblCustomCount.Text = cust + " custom component(s)";
        }

        private void DoAdd()
        {
            using (PayrollCategoryForm f = new PayrollCategoryForm(_catType))
                if (f.ShowDialog(FindForm()) == DialogResult.OK) LoadData();
        }

        private void DoEdit()
        {
            if (_grid.CurrentRow == null) return;
            int id = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            using (PayrollCategoryForm f = new PayrollCategoryForm(_catType, id))
                if (f.ShowDialog(FindForm()) == DialogResult.OK) LoadData();
        }

        private void DoDelete()
        {
            if (_grid.CurrentRow == null) return;
            int id = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            string nm = _grid.CurrentRow.Cells["Name"].Value.ToString();
            object typeObj = _grid.CurrentRow.Cells["Type"].Value;
            string type = typeObj != null ? typeObj.ToString() : "";

            if (type == "System")
            {
                MessageBox.Show("System components cannot be deleted.\nUse Edit Rules to deactivate instead.",
                    "Protected", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (MessageBox.Show("Delete '" + nm + "'?", "Confirm",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                DatabaseHelper.NonQuery("DELETE FROM PayrollComponentTiers WHERE CategoryId=@id",
                    new SQLiteParameter("@id", id));
                DatabaseHelper.NonQuery("DELETE FROM EmployeeCategories WHERE CategoryId=@id",
                    new SQLiteParameter("@id", id));
                DatabaseHelper.NonQuery("DELETE FROM PayrollCategories WHERE Id=@id",
                    new SQLiteParameter("@id", id));
                LoadData();
            }
        }
    }
}
