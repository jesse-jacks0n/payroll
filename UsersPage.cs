using System;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.Windows.Forms;

namespace payroll
{
    /// <summary>
    /// Software Users management page — list, add, edit, reset passwords.
    /// Developer can see/reset all passwords; Admins can only reset their own.
    /// </summary>
    public class UsersPage : UserControl
    {
        private DataGridView _grid;
        private static readonly Color ClrDark     = Color.FromArgb(88, 24, 10);
        private static readonly Color ClrSelected = Color.FromArgb(140, 42, 18);
        private static readonly Color ClrBg       = Color.FromArgb(255, 247, 243);

        public UsersPage() { Build(); LoadData(); }

        private void Build()
        {
            BackColor = ClrBg;
            Padding   = new Padding(10);

            // ── Title ────────────────────────────
            Label title = new Label
            {
                Text = "Software Users",
                Dock = DockStyle.Fill, Height = 40,
                Font = new Font("Tahoma", 16F, FontStyle.Bold),
                ForeColor = ClrDark, TextAlign = ContentAlignment.BottomLeft
            };

            Button btnHelp = ConfigPage.MakeHelpButton("Software Users",
                "Manage user accounts that can log into the payroll system.\n\n" +
                "ROLES:\n" +
                "\u2022 Developer — Full access, can reset any user's password\n" +
                "\u2022 Admin — Standard access, can only reset own password\n\n" +
                "ACTIONS:\n" +
                "\u2022 Add User — Create a new login profile\n" +
                "\u2022 Edit — Change display name or role\n" +
                "\u2022 Reset Password — Change password (Developer: any user; Admin: self only)\n" +
                "\u2022 Deactivate/Activate — Enable or disable user accounts");

            Panel titleBar = new Panel { Dock = DockStyle.Top, Height = 40 };
            titleBar.Controls.Add(title);
            titleBar.Controls.Add(btnHelp);

            Label desc = new Label
            {
                Text = "Logged in as: " + AppSession.DisplayName + " (" + AppSession.Role + ")",
                Font = new Font("Tahoma", 9F, FontStyle.Italic),
                ForeColor = Color.FromArgb(100, 60, 40),
                Dock = DockStyle.Top, Height = 24
            };

            Panel sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = ClrSelected };
            Panel spacer = new Panel { Dock = DockStyle.Top, Height = 8 };

            // ── Toolbar ──────────────────────────
            Panel toolbar = new Panel { Dock = DockStyle.Top, Height = 42 };

            Button btnAdd = ConfigPage.MakeToolbarButton("Add User", ConfigPage.IconPlus(), 0);
            btnAdd.Size = new Size(110, 30);
            btnAdd.Click += delegate { DoAdd(); };

            Button btnEdit = ConfigPage.MakeToolbarButton("Edit", ConfigPage.IconPencil(), 115);
            btnEdit.Click += delegate { DoEdit(); };

            Button btnReset = ConfigPage.MakeToolbarButton("Reset Pwd", ConfigPage.IconPencil(), 205);
            btnReset.Size = new Size(110, 30);
            btnReset.BackColor = Color.FromArgb(41, 128, 185);
            btnReset.Click += delegate { DoResetPassword(); };

            Button btnToggle = ConfigPage.MakeToolbarButton("Toggle Active", ConfigPage.IconPlus(), 320);
            btnToggle.Size = new Size(135, 30);
            btnToggle.BackColor = Color.FromArgb(230, 126, 34);
            btnToggle.Click += delegate { DoToggleActive(); };

            toolbar.Controls.AddRange(new Control[] { btnAdd, btnEdit, btnReset, btnToggle });

            // ── Grid ─────────────────────────────
            _grid = new DataGridView();
            ConfigPage.ApplyGridStyle(_grid);
            _grid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            { if (e.RowIndex >= 0) DoEdit(); };

            // ── Dock order (reverse) ─────────────
            Controls.Add(_grid);
            Controls.Add(toolbar);
            Controls.Add(spacer);
            Controls.Add(sep);
            Controls.Add(desc);
            Controls.Add(titleBar);
        }

        private void LoadData()
        {
            DataTable dt = DatabaseHelper.Query(
                @"SELECT Id, Username, DisplayName AS 'Display Name', Role,
                         CASE Active WHEN 1 THEN 'Active' ELSE 'Inactive' END AS Status,
                         CreatedAt AS 'Created', LastLogin AS 'Last Login'
                  FROM AppUsers ORDER BY Role DESC, Username");
            ConfigPage.AddIndexColumn(dt);
            _grid.DataSource = dt;

            if (_grid.Columns.Contains("#"))
            {
                _grid.Columns["#"].Width = 35;
                _grid.Columns["#"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            }
            if (_grid.Columns.Contains("Id"))
                _grid.Columns["Id"].Visible = false;
        }

        // ════════════════════════════════════════
        //  ADD USER
        // ════════════════════════════════════════
        private void DoAdd()
        {
            Form dlg = new Form
            {
                Text = "Add User",
                Size = new Size(400, 340),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, MinimizeBox = false,
                BackColor = Color.White
            };

            Label lblH = new Label { Text = "New User Account", Location = new Point(15, 12), AutoSize = true,
                Font = new Font("Tahoma", 11F, FontStyle.Bold), ForeColor = ClrDark };

            Label lblU = new Label { Text = "Username:", Location = new Point(15, 48), AutoSize = true,
                Font = new Font("Tahoma", 9F) };
            TextBox txtU = new TextBox { Location = new Point(15, 68), Width = 350, Font = new Font("Tahoma", 10F) };

            Label lblD = new Label { Text = "Display Name:", Location = new Point(15, 98), AutoSize = true,
                Font = new Font("Tahoma", 9F) };
            TextBox txtD = new TextBox { Location = new Point(15, 118), Width = 350, Font = new Font("Tahoma", 10F) };

            Label lblP = new Label { Text = "Password:", Location = new Point(15, 148), AutoSize = true,
                Font = new Font("Tahoma", 9F) };
            TextBox txtP = new TextBox { Location = new Point(15, 168), Width = 350, Font = new Font("Tahoma", 10F),
                UseSystemPasswordChar = true };

            Label lblR = new Label { Text = "Role:", Location = new Point(15, 198), AutoSize = true,
                Font = new Font("Tahoma", 9F) };
            ComboBox cmbR = new ComboBox { Location = new Point(15, 218), Width = 200,
                Font = new Font("Tahoma", 10F), DropDownStyle = ComboBoxStyle.DropDownList };
            cmbR.Items.AddRange(new object[] { "Admin", "Developer" });
            cmbR.SelectedIndex = 0;
            // Only developers can create other developers
            if (!AppSession.IsDeveloper)
            {
                cmbR.Enabled = false;
            }

            Button ok = new Button { Text = "Create", DialogResult = DialogResult.OK,
                Location = new Point(200, 258), Size = new Size(80, 32),
                FlatStyle = FlatStyle.Flat, BackColor = ClrDark, ForeColor = Color.White,
                Font = new Font("Tahoma", 9.5F, FontStyle.Bold) };
            ok.FlatAppearance.BorderSize = 0;

            Button cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel,
                Location = new Point(285, 258), Size = new Size(80, 32), FlatStyle = FlatStyle.Flat };

            dlg.Controls.AddRange(new Control[] { lblH, lblU, txtU, lblD, txtD, lblP, txtP, lblR, cmbR, ok, cancel });
            dlg.AcceptButton = ok;
            dlg.CancelButton = cancel;

            if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
            {
                string username    = txtU.Text.Trim();
                string displayName = txtD.Text.Trim();
                string password    = txtP.Text;
                string role        = cmbR.SelectedItem.ToString();

                if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(displayName) || string.IsNullOrEmpty(password))
                {
                    MessageBox.Show("All fields are required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (password.Length < 4)
                {
                    MessageBox.Show("Password must be at least 4 characters.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                try
                {
                    DatabaseHelper.NonQuery(
                        @"INSERT INTO AppUsers (Username, Password, DisplayName, Role, Active, CreatedAt)
                          VALUES(@u, @p, @d, @r, 1, @now)",
                        new SQLiteParameter("@u", username),
                        new SQLiteParameter("@p", AppSession.HashPassword(password)),
                        new SQLiteParameter("@d", displayName),
                        new SQLiteParameter("@r", role),
                        new SQLiteParameter("@now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")));
                    LoadData();
                    MessageBox.Show("User '" + username + "' created successfully.", "Success",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error creating user:\n" + ex.Message, "Error",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        // ════════════════════════════════════════
        //  EDIT USER (name, role)
        // ════════════════════════════════════════
        private void DoEdit()
        {
            if (_grid.CurrentRow == null) return;
            int id            = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            string username   = _grid.CurrentRow.Cells["Username"].Value.ToString();
            string curDisplay = _grid.CurrentRow.Cells["Display Name"].Value.ToString();
            string curRole    = _grid.CurrentRow.Cells["Role"].Value.ToString();

            Form dlg = new Form
            {
                Text = "Edit User — " + username,
                Size = new Size(400, 240),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, MinimizeBox = false,
                BackColor = Color.White
            };

            Label lblD = new Label { Text = "Display Name:", Location = new Point(15, 18), AutoSize = true,
                Font = new Font("Tahoma", 9F) };
            TextBox txtD = new TextBox { Text = curDisplay, Location = new Point(15, 38), Width = 350,
                Font = new Font("Tahoma", 10F) };

            Label lblR = new Label { Text = "Role:", Location = new Point(15, 72), AutoSize = true,
                Font = new Font("Tahoma", 9F) };
            ComboBox cmbR = new ComboBox { Location = new Point(15, 92), Width = 200,
                Font = new Font("Tahoma", 10F), DropDownStyle = ComboBoxStyle.DropDownList };
            cmbR.Items.AddRange(new object[] { "Admin", "Developer" });
            cmbR.SelectedItem = curRole;
            if (!AppSession.IsDeveloper) cmbR.Enabled = false;

            Button ok = new Button { Text = "Save", DialogResult = DialogResult.OK,
                Location = new Point(200, 145), Size = new Size(80, 32),
                FlatStyle = FlatStyle.Flat, BackColor = ClrDark, ForeColor = Color.White,
                Font = new Font("Tahoma", 9.5F, FontStyle.Bold) };
            ok.FlatAppearance.BorderSize = 0;

            Button cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel,
                Location = new Point(285, 145), Size = new Size(80, 32), FlatStyle = FlatStyle.Flat };

            dlg.Controls.AddRange(new Control[] { lblD, txtD, lblR, cmbR, ok, cancel });
            dlg.AcceptButton = ok;
            dlg.CancelButton = cancel;

            if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
            {
                try
                {
                    DatabaseHelper.NonQuery(
                        "UPDATE AppUsers SET DisplayName=@d, Role=@r WHERE Id=@id",
                        new SQLiteParameter("@d", txtD.Text.Trim()),
                        new SQLiteParameter("@r", cmbR.SelectedItem.ToString()),
                        new SQLiteParameter("@id", id));
                    LoadData();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        // ════════════════════════════════════════
        //  RESET PASSWORD
        // ════════════════════════════════════════
        private void DoResetPassword()
        {
            if (_grid.CurrentRow == null) return;
            int    id       = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            string username = _grid.CurrentRow.Cells["Username"].Value.ToString();

            // Admins can only reset their own password
            if (!AppSession.IsDeveloper && id != AppSession.UserId)
            {
                MessageBox.Show("You can only reset your own password.\nContact a Developer to reset other accounts.",
                    "Access Denied", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            Form dlg = new Form
            {
                Text = "Reset Password — " + username,
                Size = new Size(380, 200),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, MinimizeBox = false,
                BackColor = Color.White
            };

            Label lblP = new Label { Text = "New Password:", Location = new Point(15, 18), AutoSize = true,
                Font = new Font("Tahoma", 9F) };
            TextBox txtP = new TextBox { Location = new Point(15, 38), Width = 330,
                Font = new Font("Tahoma", 10F), UseSystemPasswordChar = true };

            Label lblC = new Label { Text = "Confirm Password:", Location = new Point(15, 68), AutoSize = true,
                Font = new Font("Tahoma", 9F) };
            TextBox txtC = new TextBox { Location = new Point(15, 88), Width = 330,
                Font = new Font("Tahoma", 10F), UseSystemPasswordChar = true };

            Button ok = new Button { Text = "Reset", DialogResult = DialogResult.OK,
                Location = new Point(180, 125), Size = new Size(80, 32),
                FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(192, 57, 43),
                ForeColor = Color.White, Font = new Font("Tahoma", 9.5F, FontStyle.Bold) };
            ok.FlatAppearance.BorderSize = 0;

            Button cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel,
                Location = new Point(265, 125), Size = new Size(80, 32), FlatStyle = FlatStyle.Flat };

            dlg.Controls.AddRange(new Control[] { lblP, txtP, lblC, txtC, ok, cancel });
            dlg.AcceptButton = ok;
            dlg.CancelButton = cancel;

            if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
            {
                string pw  = txtP.Text;
                string pw2 = txtC.Text;

                if (pw != pw2)
                {
                    MessageBox.Show("Passwords do not match.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (pw.Length < 4)
                {
                    MessageBox.Show("Password must be at least 4 characters.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                try
                {
                    DatabaseHelper.NonQuery("UPDATE AppUsers SET Password=@p WHERE Id=@id",
                        new SQLiteParameter("@p", AppSession.HashPassword(pw)),
                        new SQLiteParameter("@id", id));
                    MessageBox.Show("Password for '" + username + "' has been reset.", "Success",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        // ════════════════════════════════════════
        //  TOGGLE ACTIVE/INACTIVE
        // ════════════════════════════════════════
        private void DoToggleActive()
        {
            if (_grid.CurrentRow == null) return;
            int    id     = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            string status = _grid.CurrentRow.Cells["Status"].Value.ToString();
            string user   = _grid.CurrentRow.Cells["Username"].Value.ToString();

            // Can't deactivate yourself
            if (id == AppSession.UserId)
            {
                MessageBox.Show("You cannot deactivate your own account.", "Not Allowed",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // Only developer can toggle others
            if (!AppSession.IsDeveloper)
            {
                MessageBox.Show("Only a Developer can activate/deactivate user accounts.",
                    "Access Denied", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            bool isActive = status == "Active";
            string action = isActive ? "deactivate" : "activate";

            if (MessageBox.Show("Are you sure you want to " + action + " user '" + user + "'?",
                "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            try
            {
                int newVal = isActive ? 0 : 1;
                DatabaseHelper.NonQuery("UPDATE AppUsers SET Active=@a WHERE Id=@id",
                    new SQLiteParameter("@a", newVal),
                    new SQLiteParameter("@id", id));
                LoadData();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}

