using System;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.Windows.Forms;

namespace payroll
{
    /// <summary>
    /// Add / Edit Person dialog.
    /// Pass id to constructor for edit mode; omit for add mode.
    /// </summary>
    public class PersonForm : Form
    {
        // ── Controls ───────────────────────────────────────
        private TextBox txtName;
        private DateTimePicker dtpRegDate;
        private ComboBox cmbGender;
        private TextBox txtPhone;
        private TextBox txtNationalId;
        private TextBox txtPostal;
        private TextBox txtLocation;
        private TextBox txtEmail;
        private ComboBox cmbMarital;
        private TextBox txtNotes;
        private CheckBox chkDiscontinued;

        private readonly int _editId = -1;

        private static readonly Color ClrDark = Color.FromArgb(88, 24, 10);

        // ================================================================
        //  Constructors
        // ================================================================
        public PersonForm()          { Build(); }
        public PersonForm(int id)    { _editId = id; Build(); LoadRecord(); Text = "Edit Person"; }

        // ================================================================
        //  BUILD UI
        // ================================================================
        private void Build()
        {
            Text            = "Add Person";
            Size            = new Size(520, 560);
            StartPosition   = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox     = false;
            MinimizeBox     = false;
            BackColor       = Color.White;
            Font            = new Font("Tahoma", 9.5F);

            Panel content = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(20, 10, 20, 10) };
            int y = 10, lx = 10, cx = 150, cw = 310, rh = 32;

            AddLbl(content, "Person Name *",    lx, y);  txtName      = AddTxt(content, cx, y, cw);            y += rh;
            AddLbl(content, "Registration Date",lx, y);  dtpRegDate   = AddDtp(content, cx, y, cw);            y += rh;
            AddLbl(content, "Gender *",         lx, y);  cmbGender    = AddCmb(content, cx, y, cw,
                                                             new[] { "Male", "Female" });                     y += rh;
            AddLbl(content, "Phone No",         lx, y);  txtPhone     = AddTxt(content, cx, y, cw);            y += rh;
            AddLbl(content, "National ID",      lx, y);  txtNationalId= AddTxt(content, cx, y, cw);            y += rh;
            AddLbl(content, "Postal Address",   lx, y);  txtPostal    = AddTxt(content, cx, y, cw);            y += rh;
            AddLbl(content, "Location",         lx, y);  txtLocation  = AddTxt(content, cx, y, cw);            y += rh;
            AddLbl(content, "E-mail Address",   lx, y);  txtEmail     = AddTxt(content, cx, y, cw);            y += rh;
            AddLbl(content, "Marital Status",   lx, y);  cmbMarital   = AddCmb(content, cx, y, cw,
                                                             new[] { "", "Single", "Married", "Divorced", "Widowed" }); y += rh;
            AddLbl(content, "Brief Notes",      lx, y);
            txtNotes = new TextBox { Location = new Point(cx, y), Size = new Size(cw, 60), Multiline = true };
            content.Controls.Add(txtNotes);                                                                   y += 68;

            chkDiscontinued = new CheckBox { Text = "Discontinued", Location = new Point(cx, y), AutoSize = true };
            content.Controls.Add(chkDiscontinued);

            Controls.Add(content);

            // ── Button bar ─────────────────────────────────
            Panel bar = new Panel { Dock = DockStyle.Bottom, Height = 50, BackColor = Color.FromArgb(245, 240, 235) };

            Button btnSave = new Button
            {
                Text = "Save", Size = new Size(90, 32), Location = new Point(300, 9),
                FlatStyle = FlatStyle.Flat, BackColor = ClrDark, ForeColor = Color.White,
                Font = new Font("Tahoma", 9.5F, FontStyle.Bold)
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += BtnSave_Click;

            Button btnCancel = new Button
            {
                Text = "Cancel", Size = new Size(90, 32), Location = new Point(400, 9),
                FlatStyle = FlatStyle.Flat, DialogResult = DialogResult.Cancel
            };

            bar.Controls.AddRange(new Control[] { btnSave, btnCancel });
            Controls.Add(bar);
            AcceptButton = btnSave;
            CancelButton = btnCancel;
        }

        // ================================================================
        //  LOAD (edit mode)
        // ================================================================
        private void LoadRecord()
        {
            DataTable dt = DatabaseHelper.Query(
                "SELECT * FROM Persons WHERE Id=@id", new SQLiteParameter("@id", _editId));
            if (dt.Rows.Count == 0) return;
            DataRow r = dt.Rows[0];

            txtName.Text          = r["PersonName"].ToString();
            dtpRegDate.Value      = DateTime.Parse(r["RegistrationDate"].ToString());
            cmbGender.Text        = r["Gender"].ToString();
            txtPhone.Text         = r["PhoneNo"].ToString();
            txtNationalId.Text    = r["NationalId"].ToString();
            txtPostal.Text        = r["PostalAddress"].ToString();
            txtLocation.Text      = r["Location"].ToString();
            txtEmail.Text         = r["Email"].ToString();
            cmbMarital.Text       = r["MaritalStatus"].ToString();
            txtNotes.Text         = r["BriefNotes"].ToString();
            chkDiscontinued.Checked = Convert.ToInt32(r["Discontinued"]) == 1;
        }

        // ================================================================
        //  SAVE
        // ================================================================
        private void BtnSave_Click(object sender, EventArgs e)
        {
            // ── Validation ─────────────────────────────────
            if (string.IsNullOrEmpty(txtName.Text.Trim()))
            { Warn("Person Name is required.", txtName); return; }

            if (cmbGender.SelectedIndex < 0)
            { Warn("Please select a Gender.", cmbGender); return; }

            if (txtEmail.Text.Trim().Length > 0 && !txtEmail.Text.Contains("@"))
            { Warn("Please enter a valid e-mail address.", txtEmail); return; }

            try
            {
                SQLiteParameter[] p =
                {
                    new SQLiteParameter("@name",     txtName.Text.Trim()),
                    new SQLiteParameter("@regDate",  dtpRegDate.Value.ToString("yyyy-MM-dd")),
                    new SQLiteParameter("@gender",   cmbGender.Text),
                    new SQLiteParameter("@phone",    txtPhone.Text.Trim()),
                    new SQLiteParameter("@natId",    txtNationalId.Text.Trim()),
                    new SQLiteParameter("@postal",   txtPostal.Text.Trim()),
                    new SQLiteParameter("@loc",      txtLocation.Text.Trim()),
                    new SQLiteParameter("@email",    txtEmail.Text.Trim()),
                    new SQLiteParameter("@marital",  cmbMarital.Text),
                    new SQLiteParameter("@notes",    txtNotes.Text.Trim()),
                    new SQLiteParameter("@disc",     chkDiscontinued.Checked ? 1 : 0)
                };

                if (_editId < 0)
                {
                    DatabaseHelper.NonQuery(
                        @"INSERT INTO Persons
                          (PersonName,RegistrationDate,Gender,PhoneNo,NationalId,
                           PostalAddress,Location,Email,MaritalStatus,BriefNotes,Discontinued)
                          VALUES(@name,@regDate,@gender,@phone,@natId,
                                 @postal,@loc,@email,@marital,@notes,@disc)", p);
                }
                else
                {
                    SQLiteParameter[] all = new SQLiteParameter[p.Length + 1];
                    Array.Copy(p, all, p.Length);
                    all[p.Length] = new SQLiteParameter("@id", _editId);

                    DatabaseHelper.NonQuery(
                        @"UPDATE Persons SET
                          PersonName=@name,RegistrationDate=@regDate,Gender=@gender,
                          PhoneNo=@phone,NationalId=@natId,PostalAddress=@postal,
                          Location=@loc,Email=@email,MaritalStatus=@marital,
                          BriefNotes=@notes,Discontinued=@disc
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
        private static void Warn(string msg, Control focus)
        {
            MessageBox.Show(msg, "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            focus.Focus();
        }
        private static void AddLbl(Panel p, string t, int x, int y)
        {
            p.Controls.Add(new Label
            {
                Text = t, Location = new Point(x, y + 3), AutoSize = true,
                Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(80, 40, 20)
            });
        }
        private static TextBox AddTxt(Panel p, int x, int y, int w)
        {
            TextBox tb = new TextBox { Location = new Point(x, y), Width = w };
            p.Controls.Add(tb); return tb;
        }
        private static ComboBox AddCmb(Panel p, int x, int y, int w, string[] items)
        {
            ComboBox cb = new ComboBox
            {
                Location = new Point(x, y), Width = w,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            cb.Items.AddRange(items);
            p.Controls.Add(cb); return cb;
        }
        private static DateTimePicker AddDtp(Panel p, int x, int y, int w)
        {
            DateTimePicker d = new DateTimePicker
            {
                Location = new Point(x, y), Width = w,
                Format   = DateTimePickerFormat.Short
            };
            p.Controls.Add(d); return d;
        }
    }
}

