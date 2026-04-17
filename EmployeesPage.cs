using System;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.Windows.Forms;

namespace payroll
{
    /// <summary>
    /// Employees list page — DataGridView with toolbar (Add, Edit, Delete with icons) and search.
    /// </summary>
    public class EmployeesPage : UserControl
    {
        private DataGridView _grid;
        private TextBox _txtSearch;

        private static readonly Color ClrDark     = Color.FromArgb(88, 24, 10);
        private static readonly Color ClrSelected = Color.FromArgb(140, 42, 18);
        private static readonly Color ClrBg       = Color.FromArgb(255, 247, 243);

        public EmployeesPage() { Build(); LoadData(); }

        // ================================================================
        //  UI
        // ================================================================
        private void Build()
        {
            BackColor = ClrBg;
            Padding   = new Padding(10);

            Label title = new Label
            {
                Text = "Employees Register", Dock = DockStyle.Fill, Height = 40,
                Font = new Font("Tahoma", 16F, FontStyle.Bold),
                ForeColor = ClrDark, TextAlign = ContentAlignment.BottomLeft
            };

            Button btnHelp = ConfigPage.MakeHelpButton("Employees Register",
                "This page lists all employees linked to persons with employment details.\n\n" +
                "BUTTONS:\n" +
                "\u2022 Add — Create a new employee (linked to a person)\n" +
                "\u2022 Edit — Modify employee details (salary, department, etc.)\n" +
                "\u2022 Delete — Remove employee and their category assignments\n" +
                "\u2022 Categories — Manage allowance/deduction assignments for the employee\n" +
                "\u2022 Import — Bulk import employees from CSV (creates person + employee in one step)\n" +
                "\u2022 Excel / Word / CSV — Export the employee list\n" +
                "\u2022 Print — Print preview of the list\n\n" +
                "IMPORT WORKFLOW:\n" +
                "1. Click Import to open the import wizard\n" +
                "2. Export the CSV template\n" +
                "3. Fill in employee data in Excel (one row per employee)\n" +
                "4. Save as CSV and upload\n" +
                "5. Preview and validate before committing\n\n" +
                "SEARCH:\n" +
                "Filter by name, staff number, or National ID.\n\n" +
                "TIPS:\n" +
                "\u2022 Import eliminates the need to create person records separately\n" +
                "\u2022 Existing persons are matched by National ID\n" +
                "\u2022 Basic salary, department, and position are set per employee");

            Panel titleBar = new Panel { Dock = DockStyle.Top, Height = 40 };
            titleBar.Controls.Add(title);
            titleBar.Controls.Add(btnHelp);

            Label desc = new Label
            {
                Text = "Manage employees, assign categories, and track employment details.",
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(100, 60, 40),
                Dock = DockStyle.Top, Height = 24
            };

            Panel sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = ClrSelected };

            // ── Toolbar ────────────────────────────────────
            Panel bar = new Panel { Dock = DockStyle.Top, Height = 45 };

            Button btnAdd = ConfigPage.MakeToolbarButton("Add", ConfigPage.IconPlus(), 0);
            btnAdd.Click += delegate { AddEmployee(); };

            Button btnEdit = ConfigPage.MakeToolbarButton("Edit", ConfigPage.IconPencil(), 90);
            btnEdit.Click += delegate { EditEmployee(); };

            Button btnDel = ConfigPage.MakeToolbarButton("Delete", ConfigPage.IconTrash(), 180);
            btnDel.BackColor = Color.FromArgb(180, 60, 40);
            btnDel.Click += delegate { DeleteEmployee(); };

            Button btnCats = ConfigPage.MakeToolbarButton("Categories", ConfigPage.IconTag(), 270);
            btnCats.Size = new Size(110, 30);
            btnCats.BackColor = Color.FromArgb(60, 110, 140);
            btnCats.Click += delegate { ManageCategories(); };

            // ── Import button (bulk employee onboarding) ──
            Button btnImport = ConfigPage.MakeToolbarButton("Import", ConfigPage.IconExport(), 385);
            btnImport.Size = new Size(85, 30);
            btnImport.BackColor = Color.FromArgb(106, 27, 154);
            btnImport.Click += delegate { ImportEmployees(); };

            // ── Export buttons ──
            Button btnExcel = ConfigPage.MakeToolbarButton("Excel", ConfigPage.IconExcel(), 475);
            btnExcel.Size = new Size(75, 30);
            btnExcel.BackColor = Color.FromArgb(33, 115, 70);
            btnExcel.Click += delegate
            {
                ConfigPage.ExportExcel(_grid.DataSource as DataTable,
                    "Employees Register", "All Employees",
                    "Employees_Register.xls", this);
            };

            Button btnWord = ConfigPage.MakeToolbarButton("Word", ConfigPage.IconWord(), 555);
            btnWord.Size = new Size(80, 30);
            btnWord.BackColor = Color.FromArgb(43, 87, 151);
            btnWord.Click += delegate
            {
                ConfigPage.ExportWord(_grid.DataSource as DataTable,
                    "Employees Register", "All Employees",
                    "Employees_Register.doc", this);
            };

            Button btnCsv = ConfigPage.MakeToolbarButton("CSV", ConfigPage.IconExport(), 640);
            btnCsv.Size = new Size(70, 30);
            btnCsv.BackColor = Color.FromArgb(100, 80, 60);
            btnCsv.Click += delegate
            {
                ConfigPage.ExportCsv(_grid.DataSource as DataTable,
                    "Employees_Register.csv", this);
            };

            Button btnPrint = ConfigPage.MakeToolbarButton("Print", ConfigPage.IconPrint(), 715);
            btnPrint.Size = new Size(75, 30);
            btnPrint.BackColor = Color.FromArgb(120, 60, 30);
            btnPrint.Click += delegate
            {
                ConfigPage.OpenPrintPreview(_grid.DataSource as DataTable,
                    "Employees Register", "All Employees", this);
            };

            Label lblS = new Label
            { Text = "Search:", Location = new Point(810, 14), AutoSize = true, Font = new Font("Tahoma", 9F) };

            _txtSearch = new TextBox { Location = new Point(865, 10), Width = 200, Font = new Font("Tahoma", 9.5F) };
            _txtSearch.TextChanged += delegate { LoadData(); };

            bar.Controls.AddRange(new Control[] { btnAdd, btnEdit, btnDel, btnCats, btnImport,
                btnExcel, btnWord, btnCsv, btnPrint, lblS, _txtSearch });

            _grid = new DataGridView();
            ConfigPage.ApplyGridStyle(_grid);
            _grid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            { if (e.RowIndex >= 0) EditEmployee(); };

            Controls.Add(_grid);
            Controls.Add(bar);
            Controls.Add(sep);
            Controls.Add(desc);
            Controls.Add(titleBar);
        }

        // ================================================================
        //  DATA
        // ================================================================
        public void LoadData()
        {
            string search = (_txtSearch != null) ? _txtSearch.Text.Trim() : "";
            string sql = @"SELECT e.Id, p.PersonName AS 'Name', e.StaffNo AS 'Staff No',
                        p.Gender, p.PhoneNo AS 'Phone',
                        COALESCE(d.Name,'') AS 'Department',
                        COALESCE(pos.Name,'') AS 'Position',
                        e.BasicSalary AS 'Basic Salary',
                        e.EmploymentType AS 'Emp Type',
                        CASE e.IsResident WHEN 1 THEN 'Yes' ELSE 'No' END AS 'Compound',
                        e.EmployeeStatus AS 'Status'
                        FROM Employees e
                        INNER JOIN Persons p ON e.PersonId = p.Id
                        LEFT JOIN Departments d   ON e.DepartmentId = d.Id
                        LEFT JOIN Positions   pos ON e.PositionId   = pos.Id";
            SQLiteParameter[] parms;

            if (search.Length == 0)
            {
                sql += " ORDER BY p.PersonName";
                parms = new SQLiteParameter[0];
            }
            else
            {
                sql += " WHERE p.PersonName LIKE @s OR e.StaffNo LIKE @s OR p.NationalId LIKE @s ORDER BY p.PersonName";
                parms = new[] { new SQLiteParameter("@s", "%" + search + "%") };
            }

            DataTable dt = DatabaseHelper.Query(sql, parms);
            ConfigPage.AddIndexColumn(dt);
            _grid.DataSource = dt;

            if (_grid.Columns.Contains("#"))
            {
                _grid.Columns["#"].Width = 40;
                _grid.Columns["#"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            }
            if (_grid.Columns.Contains("Id"))
                _grid.Columns["Id"].Visible = false;
            if (_grid.Columns.Contains("Basic Salary"))
                _grid.Columns["Basic Salary"].DefaultCellStyle.Format = "N2";
        }

        // ================================================================
        //  ACTIONS
        // ================================================================
        private void AddEmployee()
        {
            using (EmployeeForm f = new EmployeeForm())
                if (f.ShowDialog(FindForm()) == DialogResult.OK) LoadData();
        }

        private void EditEmployee()
        {
            if (_grid.CurrentRow == null) return;
            int id = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            using (EmployeeForm f = new EmployeeForm(id))
                if (f.ShowDialog(FindForm()) == DialogResult.OK) LoadData();
        }

        private void DeleteEmployee()
        {
            if (_grid.CurrentRow == null) return;
            int id = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            string nm = _grid.CurrentRow.Cells["Name"].Value.ToString();
            if (MessageBox.Show("Delete employee '" + nm + "'?", "Confirm",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                // Also delete category assignments
                DatabaseHelper.NonQuery("DELETE FROM EmployeeCategories WHERE EmployeeId=@id",
                    new SQLiteParameter("@id", id));
                DatabaseHelper.NonQuery("DELETE FROM Employees WHERE Id=@id",
                    new SQLiteParameter("@id", id));
                LoadData();
            }
        }

        private void ManageCategories()
        {
            if (_grid.CurrentRow == null)
            {
                MessageBox.Show("Please select an employee first.", "Info",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            int id = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            using (EmployeeCategoriesForm f = new EmployeeCategoriesForm(id))
                f.ShowDialog(FindForm());
        }

        private void ImportEmployees()
        {
            using (EmployeeImportForm f = new EmployeeImportForm())
            {
                f.ShowDialog(FindForm());
                if (f.ImportCompleted)
                    LoadData();
            }
        }
    }
}
