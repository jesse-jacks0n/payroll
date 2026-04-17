using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace payroll
{
    public partial class Form1 : Form
    {
        // ── Layout panels ──────────────────────────────────
        private Panel pnlHeader;
        private Panel pnlSidebar;
        private Panel pnlMain;
        private Label lblTitle;
        private Label lblOrgDetails;
        private Label lblSubtitle;
        private TreeView tvNav;
        private ImageList imgNav;
        private Label lblDateTime;
        private Timer clockTimer;

        // ── Reddish-brown colour palette ───────────────────
        private static readonly Color ClrDark       = Color.FromArgb(88, 24, 10);    // header
        private static readonly Color ClrMedium     = Color.FromArgb(110, 38, 20);   // accent / borders
        private static readonly Color ClrSelected   = Color.FromArgb(140, 42, 18);   // selected node bg
        private static readonly Color ClrHover      = Color.FromArgb(245, 232, 226); // hover tint
        private static readonly Color ClrMainBg     = Color.FromArgb(255, 247, 243); // main area
        private static readonly Color ClrAccent     = Color.FromArgb(88, 24, 10);    // headings
        private static readonly Color ClrSidebarBg  = Color.White;                   // sidebar bg
        private static readonly Color ClrSideText   = Color.FromArgb(70, 28, 12);    // sidebar text
        private static readonly Color ClrSideBorder = Color.FromArgb(220, 200, 190); // sidebar border

        // ── Year range ─────────────────────────────────────
        private const int FIRST_YEAR = 2026;

        private static readonly string[] Months =
        {
            "January","February","March","April","May","June",
            "July","August","September","October","November","December"
        };

        // ================================================================
        public Form1()
        {
            InitializeComponent();
            BuildLayout();

            // Show backup reminder on the 1st of every month
            this.Shown += delegate
            {
                if (DateTime.Now.Day == 1)
                {
                    MessageBox.Show(
                        "It's the 1st of " + DateTime.Now.ToString("MMMM yyyy") + "!\n\n" +
                        "Remember to back up your payroll database.\n\n" +
                        "Go to System Settings \u2192 Database Backup & Restore\n" +
                        "and click 'Export Backup' to save a copy of your data.",
                        "\uD83D\uDCBE  Monthly Backup Reminder",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            };
        }

        // ================================================================
        //  BUILD THE ENTIRE UI LAYOUT
        // ================================================================
        private void BuildLayout()
        {
            this.Text        = "Payroll System";
            this.WindowState = FormWindowState.Maximized;
            this.MinimumSize = new Size(1024, 768);
            this.BackColor   = Color.White;

            // ── Load app icon from app.ico (or fallback to salary.png) ─────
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
                        // Note: intentionally NOT disposing rawBmp/iconBmp to keep icon handle alive
                    }
                }
            }
            catch { /* fallback to default icon */ }

            // ── Header ─────────────────────────────────────
            pnlHeader           = new Panel();
            pnlHeader.Dock      = DockStyle.Top;
            pnlHeader.Height    = 90;
            pnlHeader.BackColor = Color.FromArgb(252, 248, 244);

            // Bottom border on header
            Panel headerBorder = new Panel();
            headerBorder.Dock = DockStyle.Bottom;
            headerBorder.Height = 1;
            headerBorder.BackColor = Color.FromArgb(210, 185, 170);
            pnlHeader.Controls.Add(headerBorder);

            // Read organization settings from cache
            string orgName     = OrgInfo.Name;
            string orgAddress  = OrgInfo.Address;
            string orgPhone    = OrgInfo.Phone;
            string orgEmail    = OrgInfo.Email;
            string orgWebsite  = OrgInfo.Website;
            string orgSubtitle = OrgInfo.Subtitle;

            // Logo / branding image — removed per user request
            int textLeft = 20;

            // Org name
            lblTitle               = new Label();
            lblTitle.Name          = "lblOrgName";
            lblTitle.Text          = orgName;
            lblTitle.ForeColor     = ClrDark;
            lblTitle.Font          = new Font("Tahoma", 16F, FontStyle.Bold);
            lblTitle.Location      = new Point(textLeft, 10);
            lblTitle.AutoSize      = true;
            pnlHeader.Controls.Add(lblTitle);

            // Org details line
            lblOrgDetails = new Label();
            lblOrgDetails.Name = "lblOrgDetails";
            lblOrgDetails.Text = orgAddress + "  |  Tel: " + orgPhone + "  |  " + orgEmail + "  |  " + orgWebsite;
            lblOrgDetails.ForeColor = Color.FromArgb(130, 75, 50);
            lblOrgDetails.Font = new Font("Tahoma", 8F);
            lblOrgDetails.Location = new Point(textLeft + 2, 40);
            lblOrgDetails.AutoSize = true;
            pnlHeader.Controls.Add(lblOrgDetails);

            // Subtitle
            lblSubtitle = new Label();
            lblSubtitle.Name = "lblSubtitle";
            lblSubtitle.Text = orgSubtitle;
            lblSubtitle.ForeColor = Color.FromArgb(160, 100, 70);
            lblSubtitle.Font = new Font("Tahoma", 8.5F, FontStyle.Italic);
            lblSubtitle.Location = new Point(textLeft + 2, 58);
            lblSubtitle.AutoSize = true;
            pnlHeader.Controls.Add(lblSubtitle);

            // Live date/time (right-aligned)
            lblDateTime = new Label();
            lblDateTime.ForeColor = ClrDark;
            lblDateTime.Font = new Font("Tahoma", 15F, FontStyle.Bold);
            lblDateTime.AutoSize = true;
            lblDateTime.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            lblDateTime.Location = new Point(pnlHeader.Width - 220, 15);
            UpdateClock();
            pnlHeader.Controls.Add(lblDateTime);

            // Day label under the clock
            Label lblDay = new Label();
            lblDay.Name = "lblDay";
            lblDay.ForeColor = Color.FromArgb(140, 80, 55);
            lblDay.Font = new Font("Tahoma", 8.5F);
            lblDay.AutoSize = true;
            lblDay.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            lblDay.Location = new Point(pnlHeader.Width - 220, 38);
            lblDay.Text = DateTime.Now.ToString("dddd, dd MMMM yyyy");
            pnlHeader.Controls.Add(lblDay);

            // Timer for live clock
            clockTimer = new Timer();
            clockTimer.Interval = 1000;
            clockTimer.Tick += delegate
            {
                UpdateClock();
                Control dayLabel = pnlHeader.Controls["lblDay"];
                if (dayLabel != null) dayLabel.Text = DateTime.Now.ToString("dddd, dd MMMM yyyy");
            };
            clockTimer.Start();

            // Logged-in user badge (right-aligned, below day)
            Label lblUser = new Label
            {
                Text = "\u2022 " + AppSession.Username + " (" + AppSession.Role + ")",
                ForeColor = Color.FromArgb(110, 60, 35),
                Font = new Font("Tahoma", 8F, FontStyle.Bold),
                AutoSize = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(pnlHeader.Width - 220, 58)
            };
            pnlHeader.Controls.Add(lblUser);

            // ── Sidebar icons (GDI+ drawn, XP-safe) ───────
            imgNav = new ImageList();
            imgNav.ImageSize = new Size(18, 18);
            imgNav.ColorDepth = ColorDepth.Depth32Bit;
            imgNav.Images.Add("home",      DrawIcon(DrawHomeIcon));         // home
            imgNav.Images.Add("persons",   DrawIcon(DrawPersonIcon));      // 0
            imgNav.Images.Add("employee",  DrawIcon(DrawEmployeeIcon));    // 1
            imgNav.Images.Add("user",      DrawIcon(DrawUserIcon));        // 2
            imgNav.Images.Add("payroll",   DrawIcon(DrawMoneyIcon));       // 3
            imgNav.Images.Add("calendar",  DrawIcon(DrawCalendarIcon));    // 4
            imgNav.Images.Add("month",     DrawIcon(DrawMiniCalendarIcon));// 5 — mini calendar for months
            imgNav.Images.Add("categories",DrawIcon(DrawTagIcon));         // 6
            imgNav.Images.Add("item",      DrawIcon(DrawBulletIcon));      // 7
            imgNav.Images.Add("reports",   DrawIcon(DrawChartIcon));       // 8
            imgNav.Images.Add("report",    DrawIcon(DrawDocIcon));         // 9
            imgNav.Images.Add("config",    DrawIcon(DrawGearIcon));        // 10

            // ── Sidebar ────────────────────────────────────
            pnlSidebar           = new Panel();
            pnlSidebar.Dock      = DockStyle.Left;
            pnlSidebar.Width     = 235;
            pnlSidebar.BackColor = ClrSidebarBg;

            // Right-edge border line for sidebar
            Panel sidebarBorder    = new Panel();
            sidebarBorder.Dock     = DockStyle.Right;
            sidebarBorder.Width    = 1;
            sidebarBorder.BackColor = ClrSideBorder;
            pnlSidebar.Controls.Add(sidebarBorder);


            tvNav                  = new TreeView();
            tvNav.Dock             = DockStyle.Fill;
            tvNav.BackColor        = ClrSidebarBg;
            tvNav.ForeColor        = ClrSideText;
            tvNav.Font             = new Font("Tahoma", 9.5F, FontStyle.Regular);
            tvNav.BorderStyle      = BorderStyle.None;
            tvNav.ShowLines        = false;
            tvNav.ShowRootLines    = false;
            tvNav.ShowPlusMinus    = false;
            tvNav.FullRowSelect    = true;
            tvNav.HideSelection    = false;
            tvNav.ItemHeight       = 30;
            tvNav.Indent           = 20;
            tvNav.HotTracking      = false;
            tvNav.ImageList        = imgNav;
            tvNav.DrawMode         = TreeViewDrawMode.OwnerDrawText;
            tvNav.DrawNode        += TvNav_DrawNode;
            tvNav.AfterSelect     += TvNav_AfterSelect;
            tvNav.NodeMouseClick  += TvNav_NodeMouseClick;

            PopulateSidebarNodes();

            pnlSidebar.Controls.Add(tvNav);

            // ── Main content area ──────────────────────────
            pnlMain            = new Panel();
            pnlMain.Dock       = DockStyle.Fill;
            pnlMain.BackColor  = ClrMainBg;
            pnlMain.Padding    = new Padding(16);
            pnlMain.AutoScroll = true;

            // ── Add controls (order matters for Dock) ──────
            this.Controls.Add(pnlMain);
            this.Controls.Add(pnlSidebar);
            this.Controls.Add(pnlHeader);

            // Show dashboard on startup
            ShowControl(new DashboardPage());
        }

        // ================================================================
        //  POPULATE TREEVIEW NODES
        // ================================================================
        private void PopulateSidebarNodes()
        {
            tvNav.BeginUpdate();

            int currentYear = DateTime.Now.Year;
            int currentMonth = DateTime.Now.Month;

            // ─── 0. Home ─────────────────────────────────────
            TreeNode ndHome = MakeLeaf("Home", "Home", "home");
            ndHome.NodeFont = new Font("Tahoma", 9.5F, FontStyle.Bold);
            tvNav.Nodes.Add(ndHome);

            // ─── 1. Persons & Employees ────────────────────────
            TreeNode ndPersons = MakeRoot("Persons", "persons");
            ndPersons.Nodes.Add(MakeLeaf("Persons",        "Persons|List",        "persons"));
            ndPersons.Nodes.Add(MakeLeaf("Employees",      "Persons|Employees",   "employee"));
            ndPersons.Nodes.Add(MakeLeaf("Software Users", "Persons|SoftwareUsers","user"));
            tvNav.Nodes.Add(ndPersons);

            // ─── 2. Payroll (workflow-first — primary action) ──
            TreeNode ndPayroll = MakeRoot("Payroll", "payroll");
            for (int y = currentYear; y >= FIRST_YEAR; y--)
            {
                TreeNode ndYear = new TreeNode(y.ToString());
                ndYear.ForeColor = ClrSideText;
                ndYear.ImageKey = "calendar"; ndYear.SelectedImageKey = "calendar";
                // Limit months: for current year, only show up to current month + 1
                int maxMonth = (y == currentYear) ? Math.Min(currentMonth + 1, 12) : 12;
                for (int mi = 0; mi < maxMonth; mi++)
                {
                    string m = Months[mi];
                    ndYear.Nodes.Add(MakeLeaf(m, "Payroll|" + y + "|" + m, "month"));
                }
                ndPayroll.Nodes.Add(ndYear);
            }
            tvNav.Nodes.Add(ndPayroll);


            // ─── 3. Setup (categories + financial — secondary) ──
            TreeNode ndSetup = MakeRoot("Setup", "categories");

            // Salary Structure
            ndSetup.Nodes.Add(MakeLeaf("Allowances",      "Categories|Allowances",     "item"));
            ndSetup.Nodes.Add(MakeLeaf("Deductions",      "Categories|Deductions",     "item"));
            ndSetup.Nodes.Add(MakeLeaf("Bonuses",         "Categories|Bonuses",        "item"));
            ndSetup.Nodes.Add(MakeLeaf("Personal Relief", "Categories|PersonalRelief", "item"));
            ndSetup.Nodes.Add(MakeLeaf("Payroll Groups",  "Categories|PayrollGroups",  "item"));

            // Financial Management
            ndSetup.Nodes.Add(MakeLeaf("Bonus Payments",  "Finance|Bonuses",     "item"));
            ndSetup.Nodes.Add(MakeLeaf("Salary Advances", "Finance|Advances",    "item"));
            ndSetup.Nodes.Add(MakeLeaf("Loans",           "Finance|Loans",       "item"));
            ndSetup.Nodes.Add(MakeLeaf("Union / SACCO",   "Finance|Union",       "item"));
            tvNav.Nodes.Add(ndSetup);

            // ─── 4. Reports ────────────────────────────────
            TreeNode ndReports = MakeRoot("Reports", "reports");

            // Build report type list dynamically — Housing Levy only if enabled
            List<string> reportTypesList = new List<string> { "Payslips", "Tax Returns", "NSSF Returns", "SHIF Returns", "NHIF Returns" };
            if (DatabaseHelper.IsHousingLevyEnabled())
                reportTypesList.Add("Housing Levy");
            string[] reportTypes = reportTypesList.ToArray();
            foreach (string rt in reportTypes)
            {
                TreeNode ndReport = new TreeNode(rt);
                ndReport.ForeColor = ClrSideText;
                ndReport.ImageKey = "report"; ndReport.SelectedImageKey = "report";
                for (int y = currentYear; y >= FIRST_YEAR; y--)
                {
                    TreeNode ndYear = new TreeNode(y.ToString());
                    ndYear.ForeColor = ClrSideText;
                    ndYear.ImageKey = "calendar"; ndYear.SelectedImageKey = "calendar";
                    int maxMonth = (y == currentYear) ? Math.Min(currentMonth + 1, 12) : 12;
                    for (int mi = 0; mi < maxMonth; mi++)
                    {
                        string m = Months[mi];
                        ndYear.Nodes.Add(MakeLeaf(m, "Reports|" + rt + "|" + y + "|" + m, "month"));
                    }
                    ndReport.Nodes.Add(ndYear);
                }
                ndReports.Nodes.Add(ndReport);
            }

            // P9A Annual Tax Certificate (per year, not per month)
            TreeNode ndP9A = new TreeNode("P9A Tax Certificate");
            ndP9A.ForeColor = ClrSideText;
            ndP9A.ImageKey = "report"; ndP9A.SelectedImageKey = "report";
            for (int y = currentYear; y >= FIRST_YEAR; y--)
            {
                ndP9A.Nodes.Add(MakeLeaf(y.ToString(), "Reports|P9A|" + y, "calendar"));
            }
            ndReports.Nodes.Add(ndP9A);

            tvNav.Nodes.Add(ndReports);

            // ─── 5. Configurations (admin / rarely used) ─────
            TreeNode ndConfig = MakeRoot("Configurations", "config");
            ndConfig.Nodes.Add(MakeLeaf("Departments",         "Configurations|Departments",    "item"));
            ndConfig.Nodes.Add(MakeLeaf("Positions",            "Configurations|Positions",      "item"));
            ndConfig.Nodes.Add(MakeLeaf("Bank Names",           "Configurations|BankNames",      "item"));
            ndConfig.Nodes.Add(MakeLeaf("System Settings",      "Configurations|SystemSettings", "item"));
            ndConfig.Nodes.Add(MakeLeaf("Statutory Rules",      "Configurations|StatutoryRules", "item"));
            ndConfig.Nodes.Add(MakeLeaf("Audit Trail",          "Configurations|AuditTrail",     "item"));
            tvNav.Nodes.Add(ndConfig);

            tvNav.EndUpdate();
        }

        // Helpers to create consistent nodes
        private static TreeNode MakeRoot(string text, string imgKey)
        {
            TreeNode n     = new TreeNode(text);
            n.NodeFont     = new Font("Tahoma", 9.5F, FontStyle.Bold);
            n.ForeColor    = ClrSideText;
            n.ImageKey     = imgKey;
            n.SelectedImageKey = imgKey;
            return n;
        }

        private static TreeNode MakeLeaf(string text, string tag, string imgKey)
        {
            TreeNode n    = new TreeNode(text);
            n.Tag         = tag;
            n.ForeColor   = ClrSideText;
            n.ImageKey    = imgKey;
            n.SelectedImageKey = imgKey;
            return n;
        }

        // ================================================================
        //  OWNER-DRAW TREEVIEW  (white bg, reddish-brown active)
        // ================================================================
        private void TvNav_DrawNode(object sender, DrawTreeNodeEventArgs e)
        {
            if (e.Bounds.IsEmpty) return;          // off-screen node

            // Clip to the visible client area to prevent drawing outside bounds
            Rectangle clipRect = tvNav.ClientRectangle;
            e.Graphics.SetClip(clipRect);

            // Skip nodes that are entirely outside the visible area
            if (e.Bounds.Bottom <= clipRect.Top || e.Bounds.Top >= clipRect.Bottom) return;

            bool selected  = (e.State & TreeNodeStates.Selected) != 0;
            bool hasKids   = e.Node.Nodes.Count > 0;

            // ── Background ──────────────────────────────────
            Color bg   = selected ? ClrSelected : ClrSidebarBg;
            Color fg   = selected ? Color.White  : ClrSideText;

            // Full-width row background
            Rectangle rowRect = new Rectangle(0, e.Bounds.Y, tvNav.ClientSize.Width, e.Bounds.Height);
            using (SolidBrush br = new SolidBrush(bg))
                e.Graphics.FillRectangle(br, rowRect);

            // ── Left accent bar for selected items ──────────
            if (selected)
            {
                Rectangle accentRect = new Rectangle(0, e.Bounds.Y, 4, e.Bounds.Height);
                using (SolidBrush br = new SolidBrush(ClrDark))
                    e.Graphics.FillRectangle(br, accentRect);
            }

            // ── Dropdown arrow for parent nodes ─────────────
            Font font = e.Node.NodeFont ?? tvNav.Font;
            int textX = e.Bounds.X;

            if (hasKids)
            {
                string arrow = e.Node.IsExpanded ? "\u25BE" : "\u25B8";   // ▾ or ▸
                Size arrowSize = TextRenderer.MeasureText(arrow, font);
                TextRenderer.DrawText(e.Graphics, arrow, font,
                    new Point(textX - arrowSize.Width - 2, e.Bounds.Y + (e.Bounds.Height - arrowSize.Height) / 2),
                    fg, bg);
            }

            // ── Node text ───────────────────────────────────
            TextRenderer.DrawText(e.Graphics, e.Node.Text, font,
                new Point(textX + 2, e.Bounds.Y + (e.Bounds.Height - TextRenderer.MeasureText(e.Node.Text, font).Height) / 2),
                fg, bg);
        }

        // ================================================================
        //  TOGGLE EXPAND/COLLAPSE ON PARENT CLICK
        // ================================================================
        private void TvNav_NodeMouseClick(object sender, TreeNodeMouseClickEventArgs e)
        {
            // If the clicked node has children, toggle expand/collapse
            if (e.Node.Nodes.Count > 0)
            {
                if (e.Node.IsExpanded)
                    e.Node.Collapse();
                else
                    e.Node.Expand();
            }
        }

        // ================================================================
        //  NAVIGATION — AFTERSELECT
        // ================================================================
        private void TvNav_AfterSelect(object sender, TreeViewEventArgs e)
        {
            if (e.Node.Tag == null) return; // parent / grouping node

            string tag = e.Node.Tag.ToString();
            string[] parts = tag.Split('|');

            string section = parts[0];

            switch (section)
            {
                // ── Home ──────────────────────────────
                case "Home":
                    ShowControl(new DashboardPage());
                    break;

                // ── Persons ───────────────────────────
                case "Persons":
                    ShowPersonsPage(parts[1]);
                    break;

                // ── Payroll ───────────────────────────
                case "Payroll":
                    ShowPayrollPage(parts[1], parts[2]);
                    break;

                // ── Payroll Categories ────────────────
                case "Categories":
                    ShowCategoryPage(parts[1]);
                    break;

                // ── Financial Management ──────────────
                case "Finance":
                    ShowFinancePage(parts[1]);
                    break;

                // ── Reports ───────────────────────────
                case "Reports":
                    if (parts.Length == 3 && parts[1] == "P9A")
                        ShowReportPage(parts[1], parts[2], null);
                    else if (parts.Length >= 4)
                        ShowReportPage(parts[1], parts[2], parts[3]);
                    break;

                // ── Configurations ────────────────────
                case "Configurations":
                    ShowConfigSection(parts[1]);
                    break;
            }
        }

        // ================================================================
        //  Show a UserControl in the main pane
        // ================================================================
        private void ShowControl(UserControl ctl)
        {
            pnlMain.SuspendLayout();
            pnlMain.Controls.Clear();
            ctl.Dock = DockStyle.Fill;
            pnlMain.Controls.Add(ctl);
            pnlMain.ResumeLayout(true);
        }

        // ================================================================
        //  PUBLIC: Navigate to a page by tag (used by Dashboard quick actions)
        // ================================================================
        public void NavigateTo(string tag)
        {
            // Find and select the matching sidebar node so it highlights
            TreeNode match = FindNodeByTag(tvNav.Nodes, tag);
            if (match != null)
            {
                tvNav.SelectedNode = match;
                // AfterSelect fires automatically and loads the page
            }
        }

        private TreeNode FindNodeByTag(TreeNodeCollection nodes, string tag)
        {
            foreach (TreeNode n in nodes)
            {
                if (n.Tag != null && n.Tag.ToString() == tag) return n;
                TreeNode child = FindNodeByTag(n.Nodes, tag);
                if (child != null) return child;
            }
            return null;
        }

        // ================================================================
        //  Configurations
        // ================================================================
        private void ShowConfigSection(string key)
        {
            switch (key)
            {
                case "Departments":    ShowControl(new ConfigPage("Departments", "Departments")); break;
                case "Positions":      ShowControl(new ConfigPage("Positions",   "Positions"));   break;
                case "BankNames":      ShowControl(new ConfigPage("BankNames",   "Bank Names"));  break;
                case "SystemSettings": ShowControl(new SettingsPage());                           break;
                case "StatutoryRules":
                    int yr = DateTime.Now.Year;
                    int mo = DateTime.Now.Month;
                    using (StatutoryCalculatorForm f = new StatutoryCalculatorForm(yr, mo))
                        f.ShowDialog(this);
                    break;
                case "AuditTrail":    ShowControl(new AuditTrailPage());                        break;
            }
        }

        // ================================================================
        //  PAGE BUILDERS  (real pages + dummy content)
        // ================================================================
        private void ShowPersonsPage(string subPage)
        {
            switch (subPage)
            {
                case "List":
                    ShowControl(new PersonsPage());
                    break;

                case "Employees":
                    ShowControl(new EmployeesPage());
                    break;

                case "SoftwareUsers":
                    ShowControl(new UsersPage());
                    break;
            }
        }

        private void ShowPayrollPage(string year, string month)
        {
            int y;
            if (!int.TryParse(year, out y)) y = DateTime.Now.Year;
            ShowControl(new PayrollPage(y, month));
        }

        private void ShowCategoryPage(string category)
        {
            switch (category)
            {
                case "Allowances":
                    ShowControl(new PayrollCategoryPage("Allowance", "Allowances"));
                    break;
                case "Bonuses":
                    ShowControl(new PayrollCategoryPage("Bonus", "Bonuses"));
                    break;
                case "PersonalRelief":
                    ShowControl(new PayrollCategoryPage("PersonalRelief", "Personal Relief"));
                    break;
                case "Deductions":
                    ShowControl(new PayrollCategoryPage("Deduction", "Deductions"));
                    break;
                case "PayrollGroups":
                    ShowControl(new PayrollGroupPage());
                    break;
            }
        }

        private void ShowFinancePage(string subPage)
        {
            switch (subPage)
            {
                case "Adjustments":
                    ShowControl(new AdjustmentLedgerPage());
                    break;
                case "Bonuses":
                    ShowControl(new BonusPage());
                    break;
                case "Advances":
                    ShowControl(new AdvancePage());
                    break;
                case "Loans":
                    ShowControl(new LoanPage());
                    break;
                case "Union":
                    ShowControl(new UnionPage());
                    break;
            }
        }

        private void ShowReportPage(string reportType, string year, string month)
        {
            int y;
            if (!int.TryParse(year, out y)) y = DateTime.Now.Year;

            // P9A is annual (no month parameter)
            if (reportType == "P9A")
            {
                ShowControl(new P9AReportPage(y));
                return;
            }

            switch (reportType)
            {
                case "Payslips":
                    ShowControl(new PayslipsPage(y, month));
                    return;
                case "Tax Returns":
                    ShowControl(new TaxReturnsPage(y, month));
                    return;
                case "NSSF Returns":
                    ShowControl(new NSSFReturnsPage(y, month));
                    return;
                case "SHIF Returns":
                    ShowControl(new SHIFReturnsPage(y, month));
                    return;
                case "NHIF Returns":
                    ShowControl(new NHIFReturnsPage(y, month));
                    return;
                case "Housing Levy":
                    ShowControl(new HousingLevyReturnsPage(y, month));
                    return;
            }

            string heading = reportType + " — " + month + " " + year;
            string body = "";
            ShowPage("Reports", heading, body);
        }

        // ================================================================
        //  SHOW PAGE — renders content in pnlMain
        // ================================================================
        private void ShowPage(string section, string heading, string body)
        {
            pnlMain.SuspendLayout();
            pnlMain.Controls.Clear();

            int y = 10;

            // Section label (small)
            Label lblSection   = new Label();
            lblSection.Text      = section.ToUpper();
            lblSection.Font      = new Font("Tahoma", 8F, FontStyle.Bold);
            lblSection.ForeColor = ClrMedium;
            lblSection.AutoSize  = true;
            lblSection.Location  = new Point(10, y);
            pnlMain.Controls.Add(lblSection);
            y += 22;

            // Heading
            Label lblHeading   = new Label();
            lblHeading.Text      = heading;
            lblHeading.Font      = new Font("Tahoma", 16F, FontStyle.Bold);
            lblHeading.ForeColor = ClrAccent;
            lblHeading.AutoSize  = true;
            lblHeading.Location  = new Point(10, y);
            pnlMain.Controls.Add(lblHeading);
            y += 42;

            // Separator line
            Panel sep         = new Panel();
            sep.BackColor     = ClrSelected;
            sep.Height        = 1;
            sep.Location      = new Point(10, y);
            sep.Width         = pnlMain.ClientSize.Width - 70;
            sep.Anchor        = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
            pnlMain.Controls.Add(sep);
            y += 16;

            // Body text
            TextBox txtBody      = new TextBox();
            txtBody.Multiline    = true;
            txtBody.ReadOnly     = true;
            txtBody.BorderStyle  = BorderStyle.None;
            txtBody.BackColor    = ClrMainBg;
            txtBody.ForeColor    = Color.FromArgb(60, 30, 15);
            txtBody.Font         = new Font("Tahoma", 10F);
            txtBody.Text         = body;
            txtBody.Location     = new Point(10, y);
            txtBody.Width        = pnlMain.ClientSize.Width - 70;
            txtBody.Height       = pnlMain.ClientSize.Height - y - 40;
            txtBody.Anchor       = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom;
            txtBody.ScrollBars   = ScrollBars.Vertical;
            pnlMain.Controls.Add(txtBody);

            pnlMain.ResumeLayout(true);
        }

        // ================================================================
        //  REFRESH HEADER (called after org settings change)
        // ================================================================
        public void RefreshHeader()
        {
            OrgInfo.Load(); // pick up latest from DB
            string orgName     = OrgInfo.Name;
            string orgAddress  = OrgInfo.Address;
            string orgPhone    = OrgInfo.Phone;
            string orgEmail    = OrgInfo.Email;
            string orgWebsite  = OrgInfo.Website;
            string orgSubtitle = OrgInfo.Subtitle;

            if (lblTitle != null)    lblTitle.Text    = orgName;
            if (lblOrgDetails != null) lblOrgDetails.Text = orgAddress + "  |  Tel: " + orgPhone + "  |  " + orgEmail + "  |  " + orgWebsite;
            if (lblSubtitle != null) lblSubtitle.Text = orgSubtitle;

            this.Text = orgName + " \u2014 Payroll System";
        }

        // ================================================================
        //  LIVE CLOCK
        // ================================================================
        private void UpdateClock()
        {
            lblDateTime.Text = DateTime.Now.ToString("hh:mm:ss tt");
        }

        // ================================================================
        //  GDI+ ICON DRAWING (XP-safe, no external images)
        // ================================================================
        private delegate void IconPainter(Graphics g, Color c);
        private static readonly Color IcoClr = Color.FromArgb(130, 55, 30);

        private static Bitmap DrawIcon(IconPainter painter)
        {
            Bitmap bmp = new Bitmap(18, 18);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                painter(g, IcoClr);
            }
            return bmp;
        }

        // Home (house shape)
        private static void DrawHomeIcon(Graphics g, Color c)
        {
            using (Pen p = new Pen(c, 1.5f))
            using (SolidBrush b = new SolidBrush(c))
            {
                // Roof (triangle)
                Point[] roof = { new Point(9, 1), new Point(1, 8), new Point(17, 8) };
                g.FillPolygon(b, roof);
                // House body
                g.FillRectangle(b, 3, 8, 12, 9);
                // Door (white cut-out)
                using (SolidBrush w = new SolidBrush(Color.White))
                    g.FillRectangle(w, 7, 11, 4, 6);
            }
        }

        // Person (head + shoulders silhouette)
        private static void DrawPersonIcon(Graphics g, Color c)
        {
            using (SolidBrush b = new SolidBrush(c))
            {
                g.FillEllipse(b, 5, 1, 8, 8);       // head
                g.FillEllipse(b, 2, 10, 14, 10);     // body
            }
        }

        // Employee (person with tie)
        private static void DrawEmployeeIcon(Graphics g, Color c)
        {
            using (SolidBrush b = new SolidBrush(c))
            using (Pen p = new Pen(Color.White, 1.5f))
            {
                g.FillEllipse(b, 5, 1, 8, 8);
                g.FillEllipse(b, 2, 10, 14, 10);
                g.DrawLine(p, 9, 10, 9, 17);          // tie
            }
        }

        // User (person with monitor)
        private static void DrawUserIcon(Graphics g, Color c)
        {
            using (SolidBrush b = new SolidBrush(c))
            using (Pen p = new Pen(c, 1.5f))
            {
                g.DrawRectangle(p, 1, 2, 10, 8);     // monitor
                g.DrawLine(p, 6, 10, 6, 13);          // stand
                g.DrawLine(p, 3, 13, 9, 13);
                g.FillEllipse(b, 12, 3, 5, 5);        // small person
            }
        }

        // Money (banknote)
        private static void DrawMoneyIcon(Graphics g, Color c)
        {
            using (Pen p = new Pen(c, 1.5f))
            {
                g.DrawRectangle(p, 2, 4, 14, 10);
                g.DrawEllipse(p, 6, 6, 6, 6);
                g.DrawString("$", new Font("Tahoma", 6F, FontStyle.Bold), new SolidBrush(c), 7, 5);
            }
        }

        // Calendar
        private static void DrawCalendarIcon(Graphics g, Color c)
        {
            using (Pen p = new Pen(c, 1.5f))
            using (SolidBrush b = new SolidBrush(c))
            {
                g.DrawRectangle(p, 2, 4, 14, 12);
                g.FillRectangle(b, 2, 4, 15, 4);      // header bar
                g.DrawLine(p, 6, 1, 6, 5);             // left clip
                g.DrawLine(p, 12, 1, 12, 5);            // right clip
            }
        }

        // Mini calendar (for month items)
        private static void DrawMiniCalendarIcon(Graphics g, Color c)
        {
            using (Pen p = new Pen(c, 1.2f))
            using (SolidBrush b = new SolidBrush(c))
            {
                g.DrawRectangle(p, 3, 5, 12, 10);
                g.FillRectangle(b, 3, 5, 13, 3);      // header bar
                g.DrawLine(p, 6, 3, 6, 6);             // left clip
                g.DrawLine(p, 12, 3, 12, 6);           // right clip
                // Grid dots for days
                g.FillRectangle(b, 6, 10, 2, 2);
                g.FillRectangle(b, 10, 10, 2, 2);
            }
        }

        // Tag (for categories)
        private static void DrawTagIcon(Graphics g, Color c)
        {
            using (Pen p = new Pen(c, 1.5f))
            using (SolidBrush b = new SolidBrush(c))
            {
                Point[] pts = { new Point(2,2), new Point(10,2), new Point(16,9), new Point(9,16), new Point(2,9) };
                g.DrawPolygon(p, pts);
                g.FillEllipse(b, 5, 5, 3, 3);          // hole
            }
        }

        // Bullet (for sub-items)
        private static void DrawBulletIcon(Graphics g, Color c)
        {
            using (Pen p = new Pen(c, 1.5f))
            {
                g.DrawLine(p, 4, 9, 14, 9);
                g.FillRectangle(new SolidBrush(c), 2, 7, 4, 4);
            }
        }

        // Chart (for reports)
        private static void DrawChartIcon(Graphics g, Color c)
        {
            using (SolidBrush b = new SolidBrush(c))
            using (Pen p = new Pen(c, 1.2f))
            {
                g.DrawLine(p, 2, 16, 2, 2);            // Y axis
                g.DrawLine(p, 2, 16, 16, 16);          // X axis
                g.FillRectangle(b, 4, 10, 3, 6);
                g.FillRectangle(b, 8, 6, 3, 10);
                g.FillRectangle(b, 12, 3, 3, 13);
            }
        }

        // Document (for report sub-items)
        private static void DrawDocIcon(Graphics g, Color c)
        {
            using (Pen p = new Pen(c, 1.5f))
            {
                g.DrawRectangle(p, 3, 1, 12, 15);
                g.DrawLine(p, 6, 5, 12, 5);
                g.DrawLine(p, 6, 8, 12, 8);
                g.DrawLine(p, 6, 11, 10, 11);
            }
        }

        // Gear (for config)
        private static void DrawGearIcon(Graphics g, Color c)
        {
            using (Pen p = new Pen(c, 1.5f))
            {
                g.DrawEllipse(p, 5, 5, 8, 8);          // center
                g.DrawLine(p, 9, 1, 9, 5);
                g.DrawLine(p, 9, 13, 9, 17);
                g.DrawLine(p, 1, 9, 5, 9);
                g.DrawLine(p, 13, 9, 17, 9);
                g.DrawLine(p, 3, 3, 6, 6);
                g.DrawLine(p, 12, 12, 15, 15);
                g.DrawLine(p, 15, 3, 12, 6);
                g.DrawLine(p, 3, 15, 6, 12);
            }
        }
    }
}
