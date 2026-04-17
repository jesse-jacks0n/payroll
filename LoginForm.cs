using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace payroll
{
    /// <summary>
    /// Login dialog shown at application startup.
    /// </summary>
    public class LoginForm : Form
    {
        private TextBox _txtUser;
        private TextBox _txtPass;
        private Button  _btnLogin;
        private Label   _lblError;

        private static readonly Color ClrDark   = Color.FromArgb(88, 24, 10);
        private static readonly Color ClrBg     = Color.FromArgb(255, 247, 243);
        private static readonly Color ClrCard   = Color.White;

        public LoginForm()
        {
            Build();
        }

        private void Build()
        {
            Text            = OrgInfo.Name + " — Payroll Login";
            Size            = new Size(420, 380);
            StartPosition   = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox     = false;
            MinimizeBox     = false;
            BackColor       = ClrBg;

            // App icon
            try
            {
                string icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app.ico");
                if (File.Exists(icoPath))
                {
                    this.Icon = new Icon(icoPath);
                }
                else
                {
                    string logoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "salary.png");
                    if (File.Exists(logoPath))
                    {
                        Bitmap rawBmp = new Bitmap(logoPath);
                        Bitmap iconBmp = new Bitmap(rawBmp, 32, 32);
                        this.Icon = Icon.FromHandle(iconBmp.GetHicon());
                    }
                }
            }
            catch { }

            // ── Header ──────────────────────────
            Panel pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 80,
                BackColor = ClrDark
            };

            Label lblAppName = new Label
            {
                Text = OrgInfo.Name,
                ForeColor = Color.White,
                Font = new Font("Tahoma", 14F, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(20, 15)
            };
            pnlTop.Controls.Add(lblAppName);

            Label lblAppSub = new Label
            {
                Text = OrgInfo.Subtitle,
                ForeColor = Color.FromArgb(220, 200, 190),
                Font = new Font("Tahoma", 9F, FontStyle.Italic),
                AutoSize = true,
                Location = new Point(22, 45)
            };
            pnlTop.Controls.Add(lblAppSub);
            Controls.Add(pnlTop);

            // ── Card ────────────────────────────
            Panel card = new Panel
            {
                Location = new Point(40, 100),
                Size = new Size(320, 220),
                BackColor = ClrCard
            };
            card.Paint += (s, e) =>
            {
                ControlPaint.DrawBorder(e.Graphics, card.ClientRectangle,
                    Color.FromArgb(220, 210, 200), ButtonBorderStyle.Solid);
            };
            Controls.Add(card);

            Label lblTitle = new Label
            {
                Text = "Sign In",
                Location = new Point(15, 12),
                AutoSize = true,
                Font = new Font("Tahoma", 12F, FontStyle.Bold),
                ForeColor = ClrDark
            };
            card.Controls.Add(lblTitle);

            Label lblUser = new Label
            {
                Text = "Username",
                Location = new Point(15, 48),
                AutoSize = true,
                Font = new Font("Tahoma", 8.5F),
                ForeColor = Color.FromArgb(100, 60, 40)
            };
            card.Controls.Add(lblUser);

            _txtUser = new TextBox
            {
                Location = new Point(15, 66),
                Width = 290,
                Font = new Font("Tahoma", 10F),
                BorderStyle = BorderStyle.FixedSingle
            };
            card.Controls.Add(_txtUser);

            Label lblPass = new Label
            {
                Text = "Password",
                Location = new Point(15, 96),
                AutoSize = true,
                Font = new Font("Tahoma", 8.5F),
                ForeColor = Color.FromArgb(100, 60, 40)
            };
            card.Controls.Add(lblPass);

            _txtPass = new TextBox
            {
                Location = new Point(15, 114),
                Width = 290,
                Font = new Font("Tahoma", 10F),
                BorderStyle = BorderStyle.FixedSingle,
                UseSystemPasswordChar = true
            };
            card.Controls.Add(_txtPass);

            _lblError = new Label
            {
                Text = "",
                Location = new Point(15, 145),
                Size = new Size(290, 18),
                Font = new Font("Tahoma", 8.5F),
                ForeColor = Color.FromArgb(200, 40, 30)
            };
            card.Controls.Add(_lblError);

            _btnLogin = new Button
            {
                Text = "Login",
                Location = new Point(15, 168),
                Size = new Size(290, 38),
                FlatStyle = FlatStyle.Flat,
                BackColor = ClrDark,
                ForeColor = Color.White,
                Font = new Font("Tahoma", 11F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnLogin.FlatAppearance.BorderSize = 0;
            _btnLogin.Click += BtnLogin_Click;
            card.Controls.Add(_btnLogin);

            AcceptButton = _btnLogin;
            _txtUser.Focus();
        }

        private void BtnLogin_Click(object sender, EventArgs e)
        {
            string user = _txtUser.Text.Trim();
            string pass = _txtPass.Text;

            if (string.IsNullOrEmpty(user) || string.IsNullOrEmpty(pass))
            {
                _lblError.Text = "Please enter username and password.";
                return;
            }

            if (AppSession.Login(user, pass))
            {
                DialogResult = DialogResult.OK;
                Close();
            }
            else
            {
                _lblError.Text = "Invalid username or password.";
                _txtPass.SelectAll();
                _txtPass.Focus();
            }
        }
    }
}

