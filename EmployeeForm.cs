using System;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.Windows.Forms;

namespace payroll
{
    /// <summary>
    /// Add / Edit Employee dialog.
    /// Employees are extensions of Persons — select a Person first,
    /// then fill in employment-specific fields.
    /// </summary>
    public class EmployeeForm : Form
    {
        // ── Person selection ───────────────────────────────
        private ComboBox cmbPerson;
        private Label lblPersonInfo;

        // ── Employee-specific controls ─────────────────────
        private DateTimePicker dtpEmployed;
        private TextBox txtStaffNo, txtNssfNo, txtPinNo;
        private TextBox txtBankAccNo, txtShifNo, txtNhifNo, txtNotes, txtBasicSalary;
        private ComboBox cmbDept, cmbPos, cmbBank, cmbReportsTo, cmbStatus, cmbEmploymentType, cmbGroup;
        private CheckBox chkResident;
        private DateTimePicker dtpTermination;
        private CheckBox chkTerminated;

        private readonly int _editId = -1;
        private static readonly Color ClrDark = Color.FromArgb(88, 24, 10);

        // ================================================================
        public EmployeeForm()       { Build(); }
        public EmployeeForm(int id) { _editId = id; Build(); LoadRecord(); Text = "Edit Employee"; }

        // ================================================================
        //  BUILD UI
        // ================================================================
        private void Build()
        {
            Text            = "Add Employee";
            Size            = new Size(620, 700);
            StartPosition   = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox     = false;
            MinimizeBox     = false;
            BackColor       = Color.White;
            Font            = new Font("Tahoma", 9F);

            Panel content = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(15) };

            int lx = 10, cx = 140, cw = 420, y = 10, rh = 30;

            // ═══════════════════════════════════════════════
            //  PERSON SELECTION
            // ═══════════════════════════════════════════════
            Lbl(content, "Select Person *", lx, y);
            cmbPerson = new ComboBox
            {
                Location = new Point(cx, y), Width = cw,
                DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Tahoma", 9.5F)
            };
            cmbPerson.SelectedIndexChanged += CmbPerson_Changed;
            content.Controls.Add(cmbPerson);
            y += rh + 2;

            // Person info panel (read-only summary)
            lblPersonInfo = new Label
            {
                Location  = new Point(cx, y),
                Size      = new Size(cw, 36),
                Font      = new Font("Tahoma", 8.5F),
                ForeColor = Color.FromArgb(100, 80, 60),
                BackColor = Color.FromArgb(248, 248, 245),
                BorderStyle = BorderStyle.FixedSingle,
                Padding   = new Padding(6, 4, 4, 0),
                Text      = "Select a person above to see their details"
            };
            content.Controls.Add(lblPersonInfo);
            y += 44;

            // ── Separator ──────────────────────────────────
            Panel sep = new Panel
            {
                Location = new Point(lx, y), Size = new Size(cw + cx - lx, 1),
                BackColor = Color.FromArgb(220, 220, 220)
            };
            content.Controls.Add(sep);
            y += 10;

            // ═══════════════════════════════════════════════
            //  EMPLOYEE-SPECIFIC FIELDS  (two columns)
            // ═══════════════════════════════════════════════
            int c1 = lx, l1 = cx, c1w = 170;
            int c2 = 310, l2 = 420, c2w = 140;

            // Row 1
            Lbl(content, "Date Employed", c1, y);  dtpEmployed = Dtp(content, l1, y, c1w);
            Lbl(content, "Staff No",      c2, y);  txtStaffNo  = Txt(content, l2, y, c2w);  y += rh;

            // Row 2
            Lbl(content, "Department",    c1, y);  cmbDept = Cmb(content, l1, y, c1w);
            Lbl(content, "Position",      c2, y);  cmbPos  = Cmb(content, l2, y, c2w);      y += rh;

            // Row 3
            Lbl(content, "NSSF No",       c1, y);  txtNssfNo = Txt(content, l1, y, c1w);
            Lbl(content, "PIN No (KRA)",  c2, y);  txtPinNo  = Txt(content, l2, y, c2w);    y += rh;

            // Row 4
            Lbl(content, "Bank Name",     c1, y);  cmbBank     = Cmb(content, l1, y, c1w);
            Lbl(content, "Bank Acc No",   c2, y);  txtBankAccNo= Txt(content, l2, y, c2w);  y += rh;

            // Row 5
            Lbl(content, "SHIF No",       c1, y);  txtShifNo = Txt(content, l1, y, c1w);
            Lbl(content, "NHIF No",       c2, y);  txtNhifNo = Txt(content, l2, y, c2w);    y += rh;

            // Row 6
            Lbl(content, "Reports To",    c1, y);  cmbReportsTo = Cmb(content, l1, y, c1w);
            Lbl(content, "Status *",      c2, y);  cmbStatus    = Cmb(content, l2, y, c2w); y += rh;

            cmbStatus.Items.AddRange(new object[] { "Active", "Inactive", "Terminated", "On Leave" });
            cmbStatus.SelectedIndex = 0;

            // Row 7 — Basic Salary + Resident
            Lbl(content, "Basic Salary *", c1, y); txtBasicSalary = Txt(content, l1, y, c1w);
            chkResident = new CheckBox
            {
                Text = "Compound Resident (E&&W)", Location = new Point(l2, y + 2), AutoSize = true,
                Checked = false, Font = new Font("Tahoma", 8.5F)
            };
            content.Controls.Add(chkResident);
            y += rh;

            // Row 7b — Employment Type + Termination
            Lbl(content, "Employment Type", c1, y);
            cmbEmploymentType = Cmb(content, l1, y, c1w);
            cmbEmploymentType.Items.AddRange(new object[] { "Permanent", "Contract", "Casual", "Probation", "Intern" });
            cmbEmploymentType.SelectedIndex = 0;

            chkTerminated = new CheckBox
            {
                Text = "Terminated", Location = new Point(c2, y + 2), AutoSize = true,
                Font = new Font("Tahoma", 8.5F)
            };
            chkTerminated.CheckedChanged += delegate
            {
                dtpTermination.Enabled = chkTerminated.Checked;
                if (chkTerminated.Checked) cmbStatus.Text = "Terminated";
            };
            content.Controls.Add(chkTerminated);
            y += rh;

            // Row 7c — Termination Date (only enabled when Terminated checked)
            Lbl(content, "Termination Date", c1, y);
            dtpTermination = Dtp(content, l1, y, c1w);
            dtpTermination.Enabled = false;
            y += rh;

            // Row 7d — Payroll Group assignment
            Lbl(content, "Payroll Group", c1, y);
            cmbGroup = Cmb(content, l1, y, c1w);
            FillPayrollGroups();
            y += rh;

            // Row 8 — Manage Categories button
            Button btnCategories = new Button
            {
                Text = "Manage Allowances / Deductions \u2026",
                Location = new Point(l1, y), Size = new Size(l2 + c2w - l1, 28),
                FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(245, 238, 232),
                ForeColor = ClrDark, Font = new Font("Tahoma", 8.5F, FontStyle.Bold),
                Cursor = Cursors.Hand, TextAlign = ContentAlignment.MiddleLeft
            };
            btnCategories.FlatAppearance.BorderColor = Color.FromArgb(200, 180, 165);
            btnCategories.Click += delegate { OpenCategoriesForm(); };
            content.Controls.Add(btnCategories);
            y += rh + 4;

            // Row 8b — Add Payroll Adjustment button (ledger entry)
            Button btnAdjustment = new Button
            {
                Text = "Add Payroll Adjustment (Bonus / Deduction / Allowance) \u2026",
                Location = new Point(l1, y), Size = new Size(l2 + c2w - l1, 28),
                FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(232, 245, 233),
                ForeColor = Color.FromArgb(46, 125, 50), Font = new Font("Tahoma", 8.5F, FontStyle.Bold),
                Cursor = Cursors.Hand, TextAlign = ContentAlignment.MiddleLeft
            };
            btnAdjustment.FlatAppearance.BorderColor = Color.FromArgb(165, 200, 170);
            btnAdjustment.Click += delegate { OpenAdjustmentForm(); };
            content.Controls.Add(btnAdjustment);
            y += rh + 4;

            // Row 9 — notes (full width)
            Lbl(content, "Brief Notes", c1, y);
            txtNotes = new TextBox
            {
                Location = new Point(l1, y), Size = new Size(l2 + c2w - l1, 50), Multiline = true
            };
            content.Controls.Add(txtNotes);

            Controls.Add(content);

            // ── Populate combos ────────────────────────────
            FillPersons();
            FillLookup(cmbDept,      "Departments");
            FillLookup(cmbPos,       "Positions");
            FillLookup(cmbBank,      "BankNames");
            FillReportsTo();

            // ── Button bar ─────────────────────────────────
            Panel bar = new Panel { Dock = DockStyle.Bottom, Height = 50, BackColor = Color.FromArgb(245, 240, 235) };

            Button btnSave = new Button
            {
                Text = "Save", Size = new Size(90, 32), Location = new Point(400, 9),
                FlatStyle = FlatStyle.Flat, BackColor = ClrDark, ForeColor = Color.White,
                Font = new Font("Tahoma", 9.5F, FontStyle.Bold)
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += BtnSave_Click;

            Button btnCancel = new Button
            {
                Text = "Cancel", Size = new Size(90, 32), Location = new Point(500, 9),
                FlatStyle = FlatStyle.Flat, DialogResult = DialogResult.Cancel
            };

            bar.Controls.AddRange(new Control[] { btnSave, btnCancel });
            Controls.Add(bar);
            AcceptButton = btnSave;
            CancelButton = btnCancel;
        }

        // ================================================================
        //  PERSON COMBO
        // ================================================================
        private void FillPersons()
        {
            cmbPerson.Items.Clear();
            cmbPerson.Items.Add(new CItem(0, "-- Select a Person --"));
            DataTable dt = DatabaseHelper.Query(
                "SELECT Id, PersonName, NationalId FROM Persons WHERE Discontinued=0 ORDER BY PersonName");
            foreach (DataRow r in dt.Rows)
            {
                string display = r["PersonName"].ToString();
                string natId   = r["NationalId"].ToString();
                if (natId.Length > 0) display += "  (ID: " + natId + ")";
                cmbPerson.Items.Add(new CItem(Convert.ToInt32(r["Id"]), display));
            }
            cmbPerson.SelectedIndex = 0;
        }

        private void CmbPerson_Changed(object sender, EventArgs e)
        {
            CItem sel = cmbPerson.SelectedItem as CItem;
            if (sel == null || sel.Id == 0)
            {
                lblPersonInfo.Text = "Select a person above to see their details";
                return;
            }

            DataTable dt = DatabaseHelper.Query(
                "SELECT PersonName, Gender, PhoneNo, NationalId, Email, Location FROM Persons WHERE Id=@id",
                new SQLiteParameter("@id", sel.Id));
            if (dt.Rows.Count == 0) return;
            DataRow r = dt.Rows[0];

            lblPersonInfo.Text = r["PersonName"] + "  |  " + r["Gender"] +
                "  |  Phone: " + r["PhoneNo"] + "  |  ID: " + r["NationalId"] +
                "  |  " + r["Email"];
        }

        // ================================================================
        //  LOOKUP COMBOS
        // ================================================================
        private static void FillLookup(ComboBox cmb, string table)
        {
            cmb.Items.Clear();
            cmb.Items.Add(new CItem(0, ""));
            DataTable dt = DatabaseHelper.Query("SELECT Id, Name FROM " + table + " ORDER BY Name");
            foreach (DataRow r in dt.Rows)
                cmb.Items.Add(new CItem(Convert.ToInt32(r["Id"]), r["Name"].ToString()));
        }

        private void FillReportsTo()
        {
            cmbReportsTo.Items.Clear();
            cmbReportsTo.Items.Add(new CItem(0, ""));
            DataTable dt = DatabaseHelper.Query(
                @"SELECT e.Id, p.PersonName
                  FROM Employees e INNER JOIN Persons p ON e.PersonId = p.Id
                  WHERE e.EmployeeStatus='Active' ORDER BY p.PersonName");
            foreach (DataRow r in dt.Rows)
                cmbReportsTo.Items.Add(new CItem(Convert.ToInt32(r["Id"]), r["PersonName"].ToString()));
        }

        private void FillPayrollGroups()
        {
            cmbGroup.Items.Clear();
            cmbGroup.Items.Add(new CItem(0, "(No Group)"));
            DataTable dt = DatabaseHelper.Query(
                "SELECT Id, Name FROM PayrollGroups WHERE Active=1 ORDER BY Priority, Name");
            foreach (DataRow r in dt.Rows)
                cmbGroup.Items.Add(new CItem(Convert.ToInt32(r["Id"]), r["Name"].ToString()));
            cmbGroup.SelectedIndex = 0;
        }

        // ================================================================
        //  LOAD (edit mode)
        // ================================================================
        private void LoadRecord()
        {
            DataTable dt = DatabaseHelper.Query(
                "SELECT * FROM Employees WHERE Id=@id", new SQLiteParameter("@id", _editId));
            if (dt.Rows.Count == 0) return;
            DataRow r = dt.Rows[0];

            // Select the linked person
            int personId = Convert.ToInt32(r["PersonId"]);
            SelectById(cmbPerson, personId);

            if (r["DateEmployed"] != DBNull.Value && r["DateEmployed"].ToString().Length > 0)
                dtpEmployed.Value = DateTime.Parse(r["DateEmployed"].ToString());
            txtStaffNo.Text   = r["StaffNo"].ToString();
            txtNssfNo.Text    = r["NssfNo"].ToString();
            txtPinNo.Text     = r["PinNo"].ToString();
            txtBankAccNo.Text = r["BankAccNo"].ToString();
            txtShifNo.Text    = r["ShifNo"].ToString();
            txtNhifNo.Text    = r["NhifNo"].ToString();
            txtNotes.Text     = r["BriefNotes"].ToString();
            cmbStatus.Text    = r["EmployeeStatus"].ToString();
            if (r["BasicSalary"] != DBNull.Value)
                txtBasicSalary.Text = Convert.ToDouble(r["BasicSalary"]).ToString("0.##");

            // IsResident (compound resident — default false for non-compound employees)
            try
            {
                chkResident.Checked = r["IsResident"] != DBNull.Value && Convert.ToInt32(r["IsResident"]) == 1;
            }
            catch { chkResident.Checked = false; }

            SelectById(cmbDept,      r["DepartmentId"]);
            SelectById(cmbPos,       r["PositionId"]);
            SelectById(cmbBank,      r["BankNameId"]);
            SelectById(cmbReportsTo, r["ReportsTo"]);

            // Employment Type
            try
            {
                string empType = r["EmploymentType"].ToString();
                if (empType.Length > 0) cmbEmploymentType.Text = empType;
            }
            catch { }

            // Termination Date
            try
            {
                if (r["TerminationDate"] != DBNull.Value && r["TerminationDate"].ToString().Length > 0)
                {
                    chkTerminated.Checked = true;
                    dtpTermination.Value = DateTime.Parse(r["TerminationDate"].ToString());
                }
            }
            catch { }

            // Payroll Group
            try { SelectById(cmbGroup, r["GroupId"]); }
            catch { }
        }

        private static void SelectById(ComboBox cmb, object val)
        {
            if (val == DBNull.Value) return;
            int id = Convert.ToInt32(val);
            for (int i = 0; i < cmb.Items.Count; i++)
            {
                CItem ci = cmb.Items[i] as CItem;
                if (ci != null && ci.Id == id) { cmb.SelectedIndex = i; return; }
            }
        }

        private static int GetId(ComboBox cmb)
        {
            CItem ci = cmb.SelectedItem as CItem;
            return (ci != null) ? ci.Id : 0;
        }

        // ================================================================
        //  SAVE
        // ================================================================
        private void BtnSave_Click(object sender, EventArgs e)
        {
            // ── Validation ─────────────────────────────────
            int personId = GetId(cmbPerson);
            if (personId == 0)
            { Warn("Please select a Person.", cmbPerson); return; }
            if (cmbStatus.SelectedIndex < 0)
            { Warn("Status is required.", cmbStatus); return; }

            double basicSalary = 0;
            if (txtBasicSalary.Text.Trim().Length > 0)
            {
                if (!double.TryParse(txtBasicSalary.Text.Trim(), out basicSalary) || basicSalary < 0)
                { Warn("Basic Salary must be a valid number.", txtBasicSalary); return; }
            }

            try
            {
                int deptId = GetId(cmbDept), posId = GetId(cmbPos);
                int bankId = GetId(cmbBank), rptId = GetId(cmbReportsTo);
                int groupId = GetId(cmbGroup);

                SQLiteParameter[] p =
                {
                    new SQLiteParameter("@personId", personId),
                    new SQLiteParameter("@dateEmp",  dtpEmployed.Value.ToString("yyyy-MM-dd")),
                    new SQLiteParameter("@staffNo",  txtStaffNo.Text.Trim()),
                    new SQLiteParameter("@deptId",   deptId > 0 ? (object)deptId : DBNull.Value),
                    new SQLiteParameter("@posId",    posId  > 0 ? (object)posId  : DBNull.Value),
                    new SQLiteParameter("@nssfNo",   txtNssfNo.Text.Trim()),
                    new SQLiteParameter("@pinNo",    txtPinNo.Text.Trim()),
                    new SQLiteParameter("@bankAcc",  txtBankAccNo.Text.Trim()),
                    new SQLiteParameter("@bankId",   bankId > 0 ? (object)bankId : DBNull.Value),
                    new SQLiteParameter("@shifNo",   txtShifNo.Text.Trim()),
                    new SQLiteParameter("@nhifNo",   txtNhifNo.Text.Trim()),
                    new SQLiteParameter("@rptTo",    rptId  > 0 ? (object)rptId  : DBNull.Value),
                    new SQLiteParameter("@notes",    txtNotes.Text.Trim()),
                    new SQLiteParameter("@status",   cmbStatus.Text),
                    new SQLiteParameter("@basic",    basicSalary),
                    new SQLiteParameter("@resident", chkResident.Checked ? 1 : 0),
                    new SQLiteParameter("@empType",  cmbEmploymentType.Text),
                    new SQLiteParameter("@termDate", chkTerminated.Checked ? (object)dtpTermination.Value.ToString("yyyy-MM-dd") : DBNull.Value),
                    new SQLiteParameter("@groupId",  groupId > 0 ? (object)groupId : DBNull.Value)
                };

                if (_editId < 0)
                {
                    DatabaseHelper.NonQuery(
                        @"INSERT INTO Employees
                          (PersonId,DateEmployed,StaffNo,DepartmentId,PositionId,
                           NssfNo,PinNo,BankAccNo,BankNameId,ShifNo,NhifNo,
                           ReportsTo,BriefNotes,EmployeeStatus,BasicSalary,IsResident,
                           EmploymentType,TerminationDate,GroupId)
                          VALUES(@personId,@dateEmp,@staffNo,@deptId,@posId,
                                 @nssfNo,@pinNo,@bankAcc,@bankId,@shifNo,@nhifNo,
                                 @rptTo,@notes,@status,@basic,@resident,
                                 @empType,@termDate,@groupId)", p);
                }
                else
                {
                    SQLiteParameter[] all = new SQLiteParameter[p.Length + 1];
                    Array.Copy(p, all, p.Length);
                    all[p.Length] = new SQLiteParameter("@id", _editId);

                    DatabaseHelper.NonQuery(
                        @"UPDATE Employees SET
                          PersonId=@personId,DateEmployed=@dateEmp,StaffNo=@staffNo,
                          DepartmentId=@deptId,PositionId=@posId,NssfNo=@nssfNo,
                          PinNo=@pinNo,BankAccNo=@bankAcc,BankNameId=@bankId,
                          ShifNo=@shifNo,NhifNo=@nhifNo,ReportsTo=@rptTo,
                          BriefNotes=@notes,EmployeeStatus=@status,BasicSalary=@basic,
                          IsResident=@resident,EmploymentType=@empType,TerminationDate=@termDate,
                          GroupId=@groupId
                          WHERE Id=@id", all);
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

        // ── Tiny helpers ───────────────────────────────────
        private static void Warn(string msg, Control c)
        { MessageBox.Show(msg, "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); c.Focus(); }

        /// <summary>Opens the per-employee categories (allowances/deductions) dialog.</summary>
        private void OpenCategoriesForm()
        {
            // Must save first in add mode to have an employee ID
            if (_editId < 0)
            {
                MessageBox.Show("Please save the employee first before managing allowances/deductions.",
                    "Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (EmployeeCategoriesForm f = new EmployeeCategoriesForm(_editId))
                f.ShowDialog(this);
        }

        /// <summary>Opens the adjustment ledger entry form pre-filled for this employee.</summary>
        private void OpenAdjustmentForm()
        {
            if (_editId < 0)
            {
                MessageBox.Show("Please save the employee first before adding adjustments.",
                    "Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (AdjustmentEntryForm f = new AdjustmentEntryForm())
                f.ShowDialog(this);
        }

        private static void Lbl(Panel p, string t, int x, int y)
        {
            p.Controls.Add(new Label
            {
                Text = t, Location = new Point(x, y + 3), AutoSize = true,
                Font = new Font("Tahoma", 8.5F), ForeColor = Color.FromArgb(80, 40, 20)
            });
        }
        private static TextBox Txt(Panel p, int x, int y, int w)
        { TextBox tb = new TextBox { Location = new Point(x, y), Width = w }; p.Controls.Add(tb); return tb; }

        private static ComboBox Cmb(Panel p, int x, int y, int w)
        {
            ComboBox cb = new ComboBox { Location = new Point(x, y), Width = w, DropDownStyle = ComboBoxStyle.DropDownList };
            p.Controls.Add(cb); return cb;
        }
        private static DateTimePicker Dtp(Panel p, int x, int y, int w)
        {
            DateTimePicker d = new DateTimePicker { Location = new Point(x, y), Width = w, Format = DateTimePickerFormat.Short };
            p.Controls.Add(d); return d;
        }
    }

    /// <summary>
    /// Simple Id + Display combo item used across forms.
    /// </summary>
    public class CItem
    {
        public int Id       { get; private set; }
        public string Name  { get; private set; }
        public CItem(int id, string name) { Id = id; Name = name; }
        public override string ToString() { return Name; }
    }
}
