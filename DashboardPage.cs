using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;

namespace payroll
{
    public class DashboardPage : UserControl
    {
        private static readonly Color ClrDark     = Color.FromArgb(88, 24, 10);
        private static readonly Color ClrSelected = Color.FromArgb(140, 42, 18);
        private static readonly Color ClrBg       = Color.FromArgb(255, 247, 243);

        public DashboardPage() { Build(); }

        private void Build()
        {
            BackColor = ClrBg;
            Dock = DockStyle.Fill;

            // ── Top: title + subtitle ──────────────────────
            Label title = new Label
            {
                Text = "Dashboard",
                Dock = DockStyle.Top, Height = 40,
                Font = new Font("Tahoma", 18F, FontStyle.Bold),
                ForeColor = ClrDark,
                TextAlign = ContentAlignment.BottomLeft,
                Padding = new Padding(10, 0, 0, 0)
            };

            Label subtitle = new Label
            {
                Text = "Welcome, " + AppSession.DisplayName + " \u2014 " + OrgInfo.Name + " Payroll at a glance",
                Dock = DockStyle.Top, Height = 24,
                Font = new Font("Tahoma", 9.5F, FontStyle.Italic),
                ForeColor = Color.FromArgb(140, 90, 60),
                Padding = new Padding(12, 0, 0, 0)
            };

            Panel sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = ClrSelected };

            // ── Scrollable body ────────────────────────────
            Panel body = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(14, 10, 14, 10)
            };

            // We build all content inside body using a vertical TableLayoutPanel
            TableLayoutPanel tbl = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                Padding = new Padding(0),
                Margin = new Padding(0)
            };
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

            // ═══════════════════════════════════════════════
            //  ROW 0: Summary Cards
            // ═══════════════════════════════════════════════
            tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tbl.Controls.Add(BuildSummaryCards(), 0, 0);

            // ═══════════════════════════════════════════════
            //  ROW 1: spacing
            // ═══════════════════════════════════════════════
            tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 18));
            tbl.Controls.Add(new Panel { Height = 18 }, 0, 1);

            // ═══════════════════════════════════════════════
            //  ROW 2: Quick Actions label
            // ═══════════════════════════════════════════════
            tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Label lblQA = new Label
            {
                Text = "Quick Actions",
                AutoSize = true,
                Font = new Font("Tahoma", 10F, FontStyle.Bold),
                ForeColor = ClrDark,
                Margin = new Padding(0, 0, 0, 6)
            };
            tbl.Controls.Add(lblQA, 0, 2);

            // ═══════════════════════════════════════════════
            //  ROW 3: Quick Action Buttons (horizontal)
            // ═══════════════════════════════════════════════
            tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tbl.Controls.Add(BuildQuickActions(), 0, 3);

            // ═══════════════════════════════════════════════
            //  ROW 4: spacing
            // ═══════════════════════════════════════════════
            tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 18));
            tbl.Controls.Add(new Panel { Height = 18 }, 0, 4);

            // ═══════════════════════════════════════════════
            //  ROW 5: Recent Payroll (full width)
            // ═══════════════════════════════════════════════
            tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tbl.Controls.Add(BuildRecentPayroll(), 0, 5);

            // ═══════════════════════════════════════════════
            //  ROW 6: spacing
            // ═══════════════════════════════════════════════
            tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 18));
            tbl.Controls.Add(new Panel { Height = 18 }, 0, 6);

            // ═══════════════════════════════════════════════
            //  ROW 7: Employee breakdown (full width)
            // ═══════════════════════════════════════════════
            tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            //tbl.Controls.Add(BuildEmployeeBreakdown(), 0, 7);

            body.Controls.Add(tbl);

            // Dock order (reverse)
            Controls.Add(body);
            Controls.Add(sep);
            Controls.Add(subtitle);
            Controls.Add(title);
        }

        // ────────────────────────────────────────────────────
        //  SUMMARY CARDS (4 in a row via TableLayoutPanel)
        // ────────────────────────────────────────────────────
        private Control BuildSummaryCards()
        {
            int totalPersons    = CountScalar("SELECT COUNT(*) FROM Persons WHERE Discontinued=0");
            int totalEmployees  = CountScalar("SELECT COUNT(*) FROM Employees WHERE EmployeeStatus='Active'");
            int totalCategories = CountScalar("SELECT COUNT(*) FROM PayrollCategories WHERE Discontinued=0");
            int totalPayrolls   = CountScalar("SELECT COUNT(*) FROM PayrollRuns");

            TableLayoutPanel cards = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 4,
                RowCount = 1,
                Margin = new Padding(0)
            };
            cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            cards.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));

            cards.Controls.Add(MakeCard("Total Persons", totalPersons.ToString(), "Registered individuals", Color.FromArgb(52, 152, 219)), 0, 0);
            cards.Controls.Add(MakeCard("Active Employees", totalEmployees.ToString(), "Currently employed", Color.FromArgb(46, 204, 113)), 1, 0);
            cards.Controls.Add(MakeCard("Payroll Categories", totalCategories.ToString(), "Allowances & deductions", Color.FromArgb(155, 89, 182)), 2, 0);
            cards.Controls.Add(MakeCard("Payroll Runs", totalPayrolls.ToString(), "Total runs processed", Color.FromArgb(230, 126, 34)), 3, 0);

            return cards;
        }

        // ────────────────────────────────────────────────────
        //  QUICK ACTIONS (8 buttons in a single row)
        // ────────────────────────────────────────────────────
        private Control BuildQuickActions()
        {
            int curYear = DateTime.Now.Year;
            string curMonth = System.Globalization.CultureInfo.InvariantCulture
                .DateTimeFormat.GetMonthName(DateTime.Now.Month);

            string[][] actions = {
                new[] { "Payroll",    "Payroll|" + curYear + "|" + curMonth,             "46,125,50" },
                new[] { "Payslips",   "Reports|Payslips|" + curYear + "|" + curMonth,    "30,100,140" },
                new[] { "Employees",  "Persons|Employees",                               "52,152,219" },
                new[] { "Advances",   "Finance|Advances",                                "230,126,34" },
                new[] { "Loans",      "Finance|Loans",                                   "155,89,182" },
                new[] { "Tax",        "Reports|Tax Returns|" + curYear + "|" + curMonth, "192,57,43" },
                new[] { "Banks",      "Configurations|BankNames",                        "44,62,80" },
                new[] { "Settings",   "Configurations|SystemSettings",                   "100,60,35" },
            };

            TableLayoutPanel tblBtns = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = actions.Length,
                RowCount = 1,
                Margin = new Padding(0)
            };
            for (int i = 0; i < actions.Length; i++)
                tblBtns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / actions.Length));
            tblBtns.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));

            for (int i = 0; i < actions.Length; i++)
            {
                string navTag = actions[i][1];
                string[] rgb = actions[i][2].Split(',');
                Color clr = Color.FromArgb(int.Parse(rgb[0]), int.Parse(rgb[1]), int.Parse(rgb[2]));

                Button btn = new Button
                {
                    Text = actions[i][0],
                    Dock = DockStyle.Fill,
                    Margin = new Padding(0, 0, 6, 0),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = clr,
                    ForeColor = Color.White,
                    Font = new Font("Tahoma", 8.5F, FontStyle.Bold),
                    Cursor = Cursors.Hand,
                    TextAlign = ContentAlignment.MiddleCenter
                };
                btn.FlatAppearance.BorderSize = 0;
                btn.Click += delegate
                {
                    Form1 frm = FindForm() as Form1;
                    if (frm != null) frm.NavigateTo(navTag);
                };
                tblBtns.Controls.Add(btn, i, 0);
            }

            return tblBtns;
        }

        // ────────────────────────────────────────────────────
        //  RECENT PAYROLL (full-width DataGridView)
        // ────────────────────────────────────────────────────
        private Control BuildRecentPayroll()
        {
            // Section label
            Label sectionLabel = new Label
            {
                Text = "Recent Payroll Runs",
                Dock = DockStyle.Top, Height = 30,
                Font = new Font("Tahoma", 11F, FontStyle.Bold),
                ForeColor = ClrDark,
                TextAlign = ContentAlignment.BottomLeft,
                Padding = new Padding(2, 0, 0, 4)
            };

            DataTable dt = DatabaseHelper.Query(
                @"SELECT r.Year, r.Month, r.RunDate, r.Status,
                         COUNT(d.Id) AS Employees,
                         COALESCE(SUM(d.Gross), 0) AS TotalGross,
                         COALESCE(SUM(d.NetSalary), 0) AS TotalNet
                  FROM PayrollRuns r
                  LEFT JOIN PayrollDetails d ON d.PayrollRunId = r.Id
                  GROUP BY r.Id
                  ORDER BY r.Year DESC, r.Month DESC
                  LIMIT 8");

            string[] fullMonths = { "", "January","February","March","April","May","June",
                                       "July","August","September","October","November","December" };
            string[] headers = { "#", "Month", "Date & Time", "Status", "Employees", "Total Gross", "Total Net" };
            int cols = headers.Length;
            int rows = dt.Rows.Count + 1; // +1 for header

            Panel wrapper = new Panel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0),
                Height = 34 + rows * 30 // header + data rows
            };

            TableLayoutPanel tbl = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = cols,
                RowCount = Math.Max(rows, 2),
                CellBorderStyle = TableLayoutPanelCellBorderStyle.Single,
                BackColor = Color.FromArgb(220, 210, 200),
                Margin = new Padding(0),
                Padding = new Padding(0)
            };

            // Column widths: #, Month, Date & Time, Status, Employees, Total Gross, Total Net
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 30F));   // #
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));    // Month
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22F));    // Date & Time
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 13F));    // Status
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 13F));    // Employees
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 16F));    // Total Gross
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 16F));    // Total Net

            // ── Header row ──
            tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            for (int c = 0; c < cols; c++)
            {
                tbl.Controls.Add(new Label
                {
                    Text = headers[c],
                    Dock = DockStyle.Fill,
                    Font = new Font("Tahoma", 8.5F, FontStyle.Bold),
                    ForeColor = Color.White,
                    BackColor = Color.FromArgb(88, 24, 10),
                    TextAlign = ContentAlignment.MiddleLeft,
                    Padding = new Padding(4, 0, 2, 0),
                    Margin = new Padding(0),
                    AutoEllipsis = true
                }, c, 0);
            }

            // ── Data rows ──
            for (int r = 0; r < dt.Rows.Count; r++)
            {
                tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
                DataRow row = dt.Rows[r];
                int m = Convert.ToInt32(row["Month"]);
                string month = fullMonths[m > 0 && m <= 12 ? m : 1] + " " + row["Year"];

                string[] vals = {
                    (r + 1).ToString(),
                    month,
                    row["RunDate"].ToString(),
                    row["Status"].ToString(),
                    row["Employees"].ToString(),
                    Convert.ToDouble(row["TotalGross"]).ToString("N2"),
                    Convert.ToDouble(row["TotalNet"]).ToString("N2")
                };

                Color bg = (r % 2 == 0) ? Color.White : Color.FromArgb(252, 248, 245);
                for (int c = 0; c < cols; c++)
                {
                    tbl.Controls.Add(new Label
                    {
                        Text = vals[c],
                        Dock = DockStyle.Fill,
                        Font = new Font("Tahoma", 8.5F),
                        ForeColor = Color.FromArgb(50, 30, 15),
                        BackColor = bg,
                        TextAlign = ContentAlignment.MiddleLeft,
                        Padding = new Padding(4, 0, 2, 0),
                        Margin = new Padding(0),
                        AutoEllipsis = true
                    }, c, r + 1);
                }
            }

            if (dt.Rows.Count == 0)
            {
                tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
                Label noData = new Label
                {
                    Text = "No payroll runs yet.",
                    Dock = DockStyle.Fill,
                    Font = new Font("Tahoma", 9F, FontStyle.Italic),
                    ForeColor = Color.FromArgb(140, 100, 70),
                    BackColor = Color.White,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Margin = new Padding(0)
                };
                tbl.SetColumnSpan(noData, cols);
                tbl.Controls.Add(noData, 0, 1);
            }

            wrapper.Controls.Add(tbl);
            wrapper.Controls.Add(sectionLabel);

            return wrapper;
        }

        // ────────────────────────────────────────────────────
        //  EMPLOYEE BREAKDOWN (full-width bar chart)
        // ────────────────────────────────────────────────────
        //private Control BuildEmployeeBreakdown()
        // {
        //     DataTable dt = DatabaseHelper.Query(
        //         @"SELECT EmployeeStatus AS 'Status', COUNT(*) AS 'Count'
        //           FROM Employees GROUP BY EmployeeStatus ORDER BY COUNT(*) DESC");
        //
        //     int barRows = Math.Max(dt.Rows.Count, 1);
        //     int sectionH = 42 + barRows * 48 + 10;
        //     if (sectionH < 120) sectionH = 120;
        //
        //     Panel pnl = MakeSection("Employee Status Breakdown");
        //     pnl.Height = sectionH;
        //
        //     Panel inner = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10, 0, 10, 8) };
        //
        //     Color[] colors = {
        //         Color.FromArgb(46, 204, 113),
        //         Color.FromArgb(230, 126, 34),
        //         Color.FromArgb(231, 76, 60),
        //         Color.FromArgb(149, 165, 166),
        //         Color.FromArgb(52, 152, 219)
        //     };
        //
        //     int maxCount = 1;
        //     foreach (DataRow row in dt.Rows)
        //     {
        //         int c = Convert.ToInt32(row["Count"]);
        //         if (c > maxCount) maxCount = c;
        //     }
        //
        //     int by = 6;
        //     for (int i = 0; i < dt.Rows.Count; i++)
        //     {
        //         string status = dt.Rows[i]["Status"].ToString();
        //         int cnt = Convert.ToInt32(dt.Rows[i]["Count"]);
        //
        //         Label lbl = new Label
        //         {
        //             Text = status + ": " + cnt,
        //             Location = new Point(5, by),
        //             AutoSize = true,
        //             Font = new Font("Tahoma", 9F, FontStyle.Bold),
        //             ForeColor = Color.FromArgb(60, 30, 15)
        //         };
        //         inner.Controls.Add(lbl);
        //         by += 20;
        //
        //         Panel bar = new Panel
        //         {
        //             Location = new Point(5, by),
        //             Size = new Size(10, 18), // will be resized on parent resize
        //             BackColor = colors[i % colors.Length],
        //             Tag = (double)cnt / maxCount // store ratio
        //         };
        //         inner.Controls.Add(bar);
        //         by += 28;
        //     }
        //
        //     if (dt.Rows.Count == 0)
        //     {
        //         Label lblNone = new Label
        //         {
        //             Text = "No employees found. Add employees to see breakdown.",
        //             Location = new Point(5, by),
        //             AutoSize = true,
        //             Font = new Font("Tahoma", 9F, FontStyle.Italic),
        //             ForeColor = Color.FromArgb(160, 120, 90)
        //         };
        //         inner.Controls.Add(lblNone);
        //     }
        //
        //     // Resize bars to fill width dynamically
        //     inner.Resize += delegate
        //     {
        //         int barMaxW = inner.ClientSize.Width - 20;
        //         if (barMaxW < 20) barMaxW = 20;
        //         foreach (Control c in inner.Controls)
        //         {
        //             if (c is Panel && c.Tag is double)
        //             {
        //                 double ratio = (double)c.Tag;
        //                 int w = (int)(ratio * barMaxW);
        //                 if (w < 5) w = 5;
        //                 c.Width = w;
        //             }
        //         }
        //     };
        //
        //     pnl.Controls.Add(inner);
        //     return pnl;
        // }

        // ────────────────────────────────────────────────────
        //  HELPERS
        // ────────────────────────────────────────────────────
        private static Panel MakeCard(string title, string value, string sub, Color accent)
        {
            Panel card = new Panel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 10, 0),
                BackColor = Color.White,
                Height = 96
            };
            card.Paint += (s, e) =>
            {
                // left accent stripe
                e.Graphics.FillRectangle(new SolidBrush(accent), 0, 0, 5, card.Height);
                ControlPaint.DrawBorder(e.Graphics, card.ClientRectangle,
                    Color.FromArgb(220, 210, 200), ButtonBorderStyle.Solid);
            };

            Label lblVal = new Label
            {
                Text = value,
                Location = new Point(14, 10),
                Size = new Size(200, 28),
                Font = new Font("Tahoma", 18F, FontStyle.Bold),
                ForeColor = accent,
                AutoEllipsis = true
            };
            Label lblTitle = new Label
            {
                Text = title,
                Location = new Point(14, 42),
                AutoSize = true,
                Font = new Font("Tahoma", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(60, 30, 15)
            };
            Label lblSub = new Label
            {
                Text = sub,
                Location = new Point(14, 62),
                AutoSize = true,
                Font = new Font("Tahoma", 7.5F),
                ForeColor = Color.FromArgb(150, 120, 100)
            };

            card.Controls.AddRange(new Control[] { lblVal, lblTitle, lblSub });
            return card;
        }

        private static Panel MakeSection(string headerText)
        {
            Panel pnl = new Panel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0),
                BackColor = Color.White
            };
            pnl.Paint += (s, e) =>
            {
                ControlPaint.DrawBorder(e.Graphics, pnl.ClientRectangle,
                    Color.FromArgb(220, 210, 200), ButtonBorderStyle.Solid);
            };

            Label hdr = new Label
            {
                Text = headerText,
                Dock = DockStyle.Top,
                Height = 32,
                Font = new Font("Tahoma", 10F, FontStyle.Bold),
                ForeColor = Color.FromArgb(88, 24, 10),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(10, 0, 0, 0)
            };

            Panel line = new Panel
            {
                Dock = DockStyle.Top,
                Height = 1,
                BackColor = Color.FromArgb(230, 215, 205)
            };

            // Dock order: line on top of content, header on top of line
            pnl.Controls.Add(line);   // added first but docked after header
            pnl.Controls.Add(hdr);
            // Re-order: header then line
            pnl.Controls.SetChildIndex(hdr, 0);
            pnl.Controls.SetChildIndex(line, 1);

            return pnl;
        }

        private static int CountScalar(string sql)
        {
            object val = DatabaseHelper.Scalar(sql);
            return (val != null && val != DBNull.Value) ? Convert.ToInt32(val) : 0;
        }
    }
}
