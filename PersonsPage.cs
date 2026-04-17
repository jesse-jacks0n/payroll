using System;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.Windows.Forms;

namespace payroll
{
    /// <summary>
    /// Persons list page — DataGridView with toolbar (Add, Edit, Delete with icons) and search.
    /// </summary>
    public class PersonsPage : UserControl
    {
        private DataGridView _grid;
        private TextBox _txtSearch;

        private static readonly Color ClrDark     = Color.FromArgb(88, 24, 10);
        private static readonly Color ClrSelected = Color.FromArgb(140, 42, 18);
        private static readonly Color ClrBg       = Color.FromArgb(255, 247, 243);

        public PersonsPage() { Build(); LoadData(); }

        // ================================================================
        //  UI
        // ================================================================
        private void Build()
        {
            BackColor = ClrBg;
            Padding   = new Padding(10);

            Label title = new Label
            {
                Text = "Persons Register", Dock = DockStyle.Fill, Height = 40,
                Font = new Font("Tahoma", 16F, FontStyle.Bold),
                ForeColor = ClrDark, TextAlign = ContentAlignment.BottomLeft
            };

            Button btnHelp = ConfigPage.MakeHelpButton("Persons Register",
                "This page shows all registered persons (individuals) in the system.\n\n" +
                "BUTTONS:\n" +
                "\u2022 Add — Register a new person (name, gender, phone, ID, location)\n" +
                "\u2022 Edit — Modify selected person's details\n" +
                "\u2022 Delete — Remove a person (blocked if linked to an employee)\n" +
                "\u2022 Excel / Word / CSV — Export the list to file\n" +
                "\u2022 Print — Open print preview of the persons list\n\n" +
                "SEARCH:\n" +
                "Type in the search box to filter by name, National ID, or phone.\n\n" +
                "TIPS:\n" +
                "\u2022 Double-click a row to edit\n" +
                "\u2022 A person must be created before linking as an employee");

            Panel titleBar = new Panel { Dock = DockStyle.Top, Height = 40 };
            titleBar.Controls.Add(title);
            titleBar.Controls.Add(btnHelp);

            Label desc = new Label
            {
                Text = "View, add, edit, and manage all registered individuals in the system.",
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(100, 60, 40),
                Dock = DockStyle.Top, Height = 24
            };

            Panel sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = ClrSelected };

            // ── Toolbar ────────────────────────────────────
            Panel bar = new Panel { Dock = DockStyle.Top, Height = 45 };

            Button btnAdd = ConfigPage.MakeToolbarButton("Add", ConfigPage.IconPlus(), 0);
            btnAdd.Click += delegate { AddPerson(); };

            Button btnEdit = ConfigPage.MakeToolbarButton("Edit", ConfigPage.IconPencil(), 90);
            btnEdit.Click += delegate { EditPerson(); };

            Button btnDel = ConfigPage.MakeToolbarButton("Delete", ConfigPage.IconTrash(), 180);
            btnDel.BackColor = Color.FromArgb(180, 60, 40);
            btnDel.Click += delegate { DeletePerson(); };

            // ── Export buttons ──
            Button btnExcel = ConfigPage.MakeToolbarButton("Excel", ConfigPage.IconExcel(), 270);
            btnExcel.Size = new Size(75, 30);
            btnExcel.BackColor = Color.FromArgb(33, 115, 70);
            btnExcel.Click += delegate
            {
                ConfigPage.ExportExcel(_grid.DataSource as DataTable,
                    "Persons Register", "All Persons",
                    "Persons_Register.xls", this);
            };

            Button btnWord = ConfigPage.MakeToolbarButton("Word", ConfigPage.IconWord(), 350);
            btnWord.Size = new Size(80, 30);
            btnWord.BackColor = Color.FromArgb(43, 87, 151);
            btnWord.Click += delegate
            {
                ConfigPage.ExportWord(_grid.DataSource as DataTable,
                    "Persons Register", "All Persons",
                    "Persons_Register.doc", this);
            };

            Button btnCsv = ConfigPage.MakeToolbarButton("CSV", ConfigPage.IconExport(), 435);
            btnCsv.Size = new Size(70, 30);
            btnCsv.BackColor = Color.FromArgb(100, 80, 60);
            btnCsv.Click += delegate
            {
                ConfigPage.ExportCsv(_grid.DataSource as DataTable,
                    "Persons_Register.csv", this);
            };

            Button btnPrint = ConfigPage.MakeToolbarButton("Print", ConfigPage.IconPrint(), 510);
            btnPrint.Size = new Size(75, 30);
            btnPrint.BackColor = Color.FromArgb(120, 60, 30);
            btnPrint.Click += delegate
            {
                ConfigPage.OpenPrintPreview(_grid.DataSource as DataTable,
                    "Persons Register", "All Persons", this);
            };

            Label lblS = new Label
            {
                Text = "Search:", Location = new Point(605, 14), AutoSize = true,
                Font = new Font("Tahoma", 9F)
            };

            _txtSearch = new TextBox
            {
                Location = new Point(660, 10), Width = 200,
                Font = new Font("Tahoma", 9.5F)
            };
            _txtSearch.TextChanged += delegate { LoadData(); };

            bar.Controls.AddRange(new Control[] { btnAdd, btnEdit, btnDel,
                btnExcel, btnWord, btnCsv, btnPrint, lblS, _txtSearch });

            _grid = new DataGridView();
            ConfigPage.ApplyGridStyle(_grid);
            _grid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            { if (e.RowIndex >= 0) EditPerson(); };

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
            string sql;
            SQLiteParameter[] parms;

            if (search.Length == 0)
            {
                sql = @"SELECT Id, PersonName AS 'Name', Gender, PhoneNo AS 'Phone',
                        NationalId AS 'National ID', Location,
                        CASE Discontinued WHEN 1 THEN 'Discontinued' ELSE 'Active' END AS Status
                        FROM Persons ORDER BY PersonName";
                parms = new SQLiteParameter[0];
            }
            else
            {
                sql = @"SELECT Id, PersonName AS 'Name', Gender, PhoneNo AS 'Phone',
                        NationalId AS 'National ID', Location,
                        CASE Discontinued WHEN 1 THEN 'Discontinued' ELSE 'Active' END AS Status
                        FROM Persons
                        WHERE PersonName LIKE @s OR NationalId LIKE @s OR PhoneNo LIKE @s
                        ORDER BY PersonName";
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
        }

        // ================================================================
        //  ACTIONS
        // ================================================================
        private void AddPerson()
        {
            using (PersonForm f = new PersonForm())
                if (f.ShowDialog(FindForm()) == DialogResult.OK) LoadData();
        }

        private void EditPerson()
        {
            if (_grid.CurrentRow == null) return;
            int id = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            using (PersonForm f = new PersonForm(id))
                if (f.ShowDialog(FindForm()) == DialogResult.OK) LoadData();
        }

        private void DeletePerson()
        {
            if (_grid.CurrentRow == null) return;
            int id = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            string nm = _grid.CurrentRow.Cells["Name"].Value.ToString();

            // Check for linked employees
            object linkedCount = DatabaseHelper.Scalar(
                "SELECT COUNT(*) FROM Employees WHERE PersonId=@id",
                new SQLiteParameter("@id", id));
            if (linkedCount != null && linkedCount != DBNull.Value && Convert.ToInt32(linkedCount) > 0)
            {
                MessageBox.Show("Cannot delete '" + nm + "' because they have a linked employee record.\n\n" +
                    "Delete the employee record first, then delete the person.",
                    "Linked Employee", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (MessageBox.Show("Delete person '" + nm + "'?", "Confirm",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                DatabaseHelper.NonQuery("DELETE FROM Persons WHERE Id=@id",
                    new SQLiteParameter("@id", id));
                LoadData();
            }
        }
    }
}
