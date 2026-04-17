using System;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace payroll
{
    /// <summary>
    /// Generates bank salary upload files in various Kenyan bank formats.
    /// Supports: Generic CSV, KCB, Equity, Co-operative Bank, NCBA.
    /// </summary>
    public static class BankExportHelper
    {
        /// <summary>Shows a bank format picker and exports the salary upload file.</summary>
        public static void ExportBankFile(int payrollRunId, int year, string monthName, Control parent)
        {
            // Pick bank format
            Form dlg = new Form
            {
                Text = "Bank Salary Upload Export",
                Size = new Size(400, 280),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White
            };

            Label lbl = new Label
            {
                Text = "Select bank file format:",
                Location = new Point(15, 15),
                AutoSize = true,
                Font = new Font("Tahoma", 10F, FontStyle.Bold),
                ForeColor = Color.FromArgb(88, 24, 10)
            };

            ListBox lst = new ListBox
            {
                Location = new Point(15, 45),
                Size = new Size(350, 130),
                Font = new Font("Tahoma", 10F)
            };
            lst.Items.AddRange(new object[]
            {
                "Generic CSV (All Banks)",
                "KCB Bulk Salary Upload",
                "Equity Bank Salary Upload",
                "Co-operative Bank Bulk Upload",
                "NCBA Corporate Upload"
            });
            lst.SelectedIndex = 0;

            Button btnOk = new Button
            {
                Text = "Export",
                DialogResult = DialogResult.OK,
                Location = new Point(200, 190),
                Size = new Size(80, 30),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(88, 24, 10),
                ForeColor = Color.White,
                Font = new Font("Tahoma", 9F, FontStyle.Bold)
            };
            btnOk.FlatAppearance.BorderSize = 0;

            Button btnCancel = new Button
            {
                Text = "Cancel",
                DialogResult = DialogResult.Cancel,
                Location = new Point(290, 190),
                Size = new Size(80, 30),
                FlatStyle = FlatStyle.Flat
            };

            dlg.Controls.AddRange(new Control[] { lbl, lst, btnOk, btnCancel });
            dlg.AcceptButton = btnOk;
            dlg.CancelButton = btnCancel;

            Form parentForm = parent != null ? parent.FindForm() : null;
            if (dlg.ShowDialog(parentForm) != DialogResult.OK) return;

            int format = lst.SelectedIndex;
            string narration = "Salary " + monthName + " " + year;

            // Get payroll data with bank details
            DataTable dt = DatabaseHelper.Query(
                @"SELECT p.PersonName, e.StaffNo, e.BankAccNo,
                         COALESCE(b.Name, '') AS BankName,
                         d.NetSalary, e.PinNo
                  FROM PayrollDetails d
                  INNER JOIN Employees e ON d.EmployeeId = e.Id
                  INNER JOIN Persons p ON e.PersonId = p.Id
                  LEFT JOIN BankNames b ON e.BankNameId = b.Id
                  WHERE d.PayrollRunId = @rid
                  ORDER BY p.PersonName",
                new SQLiteParameter("@rid", payrollRunId));

            if (dt.Rows.Count == 0)
            {
                MessageBox.Show("No payroll data found.", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string defaultName;
            switch (format)
            {
                case 1: defaultName = "KCB_Salary_" + year + "_" + monthName + ".csv"; break;
                case 2: defaultName = "Equity_Salary_" + year + "_" + monthName + ".csv"; break;
                case 3: defaultName = "CoopBank_Salary_" + year + "_" + monthName + ".csv"; break;
                case 4: defaultName = "NCBA_Salary_" + year + "_" + monthName + ".csv"; break;
                default: defaultName = "BankSalary_" + year + "_" + monthName + ".csv"; break;
            }

            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*";
                sfd.FileName = defaultName;
                if (sfd.ShowDialog(parentForm) != DialogResult.OK) return;

                try
                {
                    StringBuilder sb = new StringBuilder();

                    switch (format)
                    {
                        case 1: WriteKCB(sb, dt, narration); break;
                        case 2: WriteEquity(sb, dt, narration); break;
                        case 3: WriteCoopBank(sb, dt, narration); break;
                        case 4: WriteNCBA(sb, dt, narration); break;
                        default: WriteGeneric(sb, dt, narration); break;
                    }

                    File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);
                    MessageBox.Show("Bank file exported successfully!\r\n\r\n" + dt.Rows.Count +
                        " employee(s) included.\r\nFile: " + sfd.FileName,
                        "Export Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Export failed:\r\n" + ex.Message, "Error",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        // ─── Generic CSV ─────────────────────────────────────
        private static void WriteGeneric(StringBuilder sb, DataTable dt, string narration)
        {
            sb.AppendLine("\"Employee Name\",\"Staff No\",\"Bank Name\",\"Account Number\",\"Net Pay\",\"Narration\",\"Currency\"");
            foreach (DataRow r in dt.Rows)
            {
                sb.AppendLine(string.Format("\"{0}\",\"{1}\",\"{2}\",\"{3}\",{4},\"{5}\",\"KES\"",
                    r["PersonName"], r["StaffNo"], r["BankName"],
                    r["BankAccNo"], FormatAmt(r["NetSalary"]), narration));
            }
        }

        // ─── KCB Bulk Salary Upload ──────────────────────────
        private static void WriteKCB(StringBuilder sb, DataTable dt, string narration)
        {
            sb.AppendLine("\"Beneficiary Name\",\"Account Number\",\"Bank Code\",\"Amount\",\"Narration\",\"Currency\"");
            foreach (DataRow r in dt.Rows)
            {
                sb.AppendLine(string.Format("\"{0}\",\"{1}\",\"01\",{2},\"{3}\",\"KES\"",
                    r["PersonName"], r["BankAccNo"], FormatAmt(r["NetSalary"]), narration));
            }
        }

        // ─── Equity Bank Salary Upload ───────────────────────
        private static void WriteEquity(StringBuilder sb, DataTable dt, string narration)
        {
            sb.AppendLine("\"Reference\",\"Beneficiary Name\",\"Bank Account\",\"Amount\",\"Currency\",\"Narration\"");
            int seq = 1;
            foreach (DataRow r in dt.Rows)
            {
                sb.AppendLine(string.Format("\"{0}\",\"{1}\",\"{2}\",{3},\"KES\",\"{4}\"",
                    "SAL" + seq.ToString("D5"), r["PersonName"], r["BankAccNo"],
                    FormatAmt(r["NetSalary"]), narration));
                seq++;
            }
        }

        // ─── Co-operative Bank Bulk Upload ───────────────────
        private static void WriteCoopBank(StringBuilder sb, DataTable dt, string narration)
        {
            sb.AppendLine("\"Payee Name\",\"Account Number\",\"Bank Name\",\"Amount (KES)\",\"Payment Details\"");
            foreach (DataRow r in dt.Rows)
            {
                sb.AppendLine(string.Format("\"{0}\",\"{1}\",\"{2}\",{3},\"{4}\"",
                    r["PersonName"], r["BankAccNo"], r["BankName"],
                    FormatAmt(r["NetSalary"]), narration));
            }
        }

        // ─── NCBA Corporate Upload ───────────────────────────
        private static void WriteNCBA(StringBuilder sb, DataTable dt, string narration)
        {
            sb.AppendLine("\"Employee Name\",\"ID/Passport\",\"Account Number\",\"Bank\",\"Amount\",\"Reference\"");
            foreach (DataRow r in dt.Rows)
            {
                sb.AppendLine(string.Format("\"{0}\",\"{1}\",\"{2}\",\"{3}\",{4},\"{5}\"",
                    r["PersonName"], r["PinNo"], r["BankAccNo"], r["BankName"],
                    FormatAmt(r["NetSalary"]), narration));
            }
        }

        private static string FormatAmt(object val)
        {
            if (val == null || val == DBNull.Value) return "0.00";
            return Convert.ToDouble(val).ToString("F2");
        }
    }
}

