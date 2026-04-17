using System;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.Windows.Forms;

namespace payroll
{
    /// <summary>
    /// Add / Edit a payroll component (category) with full calculation rule support.
    /// System components are read-only for name/type but allow rule editing.
    /// Custom components allow full editing.
    /// </summary>
    public class PayrollCategoryForm : Form
    {
        private TextBox txtName, txtValue, txtPercentage;
        private DateTimePicker dtpStart, dtpEnd;
        private CheckBox chkDefault, chkFixed, chkDiscontinued;
        private ComboBox cmbCalcMode, cmbBaseSource;
        private Label lblFormulaPreview;
        private DataGridView _gridTiers;

        private readonly string _catType;
        private readonly int _editId = -1;
        private bool _isSystem = false;
        private static readonly Color ClrDark = Color.FromArgb(88, 24, 10);

        public PayrollCategoryForm(string categoryType)
        { _catType = categoryType; Build(); }

        public PayrollCategoryForm(string categoryType, int id)
        { _catType = categoryType; _editId = id; Build(); LoadRecord(); Text = "Edit " + _catType; }

        private void Build()
        {
            Text            = "Add " + _catType;
            Size            = new Size(560, 620);
            StartPosition   = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox     = false;
            MinimizeBox     = false;
            BackColor       = Color.White;
            Font            = new Font("Tahoma", 9.5F);

            Panel content = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 15, 20, 10), AutoScroll = true };
            int y = 10, lx = 10, cx = 160, cw = 340, rh = 32;

            // â”€â”€ Basic fields â”€â”€
            Lbl(content, "Name *",          lx, y); txtName  = Txt(content, cx, y, cw);       y += rh;
            Lbl(content, "Start Date",      lx, y); dtpStart = Dtp(content, cx, y, 160);      y += rh;
            Lbl(content, "End Date",        lx, y); dtpEnd   = Dtp(content, cx, y, 160);      y += rh;

            // â”€â”€ Separator: Calculation Rules â”€â”€
            Panel sep1 = new Panel { Location = new Point(lx, y), Size = new Size(cw + cx - lx, 1), BackColor = Color.FromArgb(200, 180, 165) };
            content.Controls.Add(sep1);
            y += 8;
            Label lblRulesHeader = new Label
            {
                Text = "Calculation Rules", Location = new Point(lx, y), AutoSize = true,
                Font = new Font("Tahoma", 10F, FontStyle.Bold), ForeColor = ClrDark
            };
            content.Controls.Add(lblRulesHeader);
            y += 26;

            // â”€â”€ Calculation Mode â”€â”€
            Lbl(content, "Calc Mode *", lx, y);
            cmbCalcMode = new ComboBox
            {
                Location = new Point(cx, y), Width = 160,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            cmbCalcMode.Items.AddRange(new object[] {
                CalcModes.Fixed, CalcModes.Percentage, CalcModes.Hybrid,
                CalcModes.TierBand, CalcModes.GlobalRule
            });
            cmbCalcMode.SelectedIndex = 0;
            cmbCalcMode.SelectedIndexChanged += delegate { UpdateCalcModeUI(); };
            content.Controls.Add(cmbCalcMode);
            y += rh;

            // â”€â”€ Base Source â”€â”€
            Lbl(content, "Base Source", lx, y);
            cmbBaseSource = new ComboBox
            {
                Location = new Point(cx, y), Width = 160,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            cmbBaseSource.Items.AddRange(new object[] {
                BaseSources.BasicSalary, BaseSources.GrossPay, BaseSources.TaxablePay,
                BaseSources.HourlyRate, BaseSources.DaysWorked, BaseSources.OvertimeHrs
            });
            cmbBaseSource.SelectedIndex = 0;
            cmbBaseSource.SelectedIndexChanged += delegate { UpdateFormulaPreview(); };
            content.Controls.Add(cmbBaseSource);
            y += rh;

            // â”€â”€ Fixed Amount â”€â”€
            Lbl(content, "Fixed Amount", lx, y); txtValue = Txt(content, cx, y, 120);
            txtValue.Text = "0";
            txtValue.TextChanged += delegate { UpdateFormulaPreview(); };
            y += rh;

            // â”€â”€ Percentage â”€â”€
            Lbl(content, "Percentage (%)", lx, y); txtPercentage = Txt(content, cx, y, 80);
            txtPercentage.Text = "0";
            txtPercentage.TextChanged += delegate { UpdateFormulaPreview(); };
            Label lblPct = new Label { Text = "%", Location = new Point(cx + 85, y + 3), AutoSize = true };
            content.Controls.Add(lblPct);
            y += rh;

            // â”€â”€ Formula Preview â”€â”€
            lblFormulaPreview = new Label
            {
                Location = new Point(cx, y), Size = new Size(cw, 22),
                Font = new Font("Tahoma", 8.5F, FontStyle.Italic),
                ForeColor = Color.FromArgb(46, 125, 50),
                Text = "Formula: Fixed = 0.00"
            };
            content.Controls.Add(lblFormulaPreview);
            y += 28;

            // â”€â”€ Separator: Options â”€â”€
            Panel sep2 = new Panel { Location = new Point(lx, y), Size = new Size(cw + cx - lx, 1), BackColor = Color.FromArgb(200, 180, 165) };
            content.Controls.Add(sep2);
            y += 10;

            chkDefault = new CheckBox { Text = "Selected by Default (auto-assign to new employees)", Location = new Point(cx, y), AutoSize = true };
            content.Controls.Add(chkDefault); y += 26;

            chkFixed = new CheckBox { Text = "Fixed Amount (cannot be overridden per employee)", Location = new Point(cx, y), AutoSize = true };
            content.Controls.Add(chkFixed); y += 26;

            chkDiscontinued = new CheckBox { Text = "Discontinued (inactive)", Location = new Point(cx, y), AutoSize = true };
            content.Controls.Add(chkDiscontinued);
            y += 32;

            // â”€â”€ Tier Editor (visible when TierBand mode selected) â”€â”€
            Label lblTiers = new Label
            {
                Text = "Tier / Band Rules:", Location = new Point(lx, y), AutoSize = true,
                Font = new Font("Tahoma", 9F, FontStyle.Bold), ForeColor = ClrDark
            };
            content.Controls.Add(lblTiers);

            Button btnAddTier = new Button
            {
                Text = "+", Location = new Point(cx + 260, y - 2), Size = new Size(30, 22),
                FlatStyle = FlatStyle.Flat, BackColor = ClrDark, ForeColor = Color.White,
                Font = new Font("Tahoma", 9F, FontStyle.Bold)
            };
            btnAddTier.FlatAppearance.BorderSize = 0;
            btnAddTier.Click += delegate { AddTierRow(); };
            content.Controls.Add(btnAddTier);

            Button btnDelTier = new Button
            {
                Text = "\u2212", Location = new Point(cx + 295, y - 2), Size = new Size(30, 22),
                FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(180, 60, 40), ForeColor = Color.White,
                Font = new Font("Tahoma", 9F, FontStyle.Bold)
            };
            btnDelTier.FlatAppearance.BorderSize = 0;
            btnDelTier.Click += delegate { RemoveTierRow(); };
            content.Controls.Add(btnDelTier);
            y += 26;

            _gridTiers = new DataGridView
            {
                Location = new Point(lx, y), Size = new Size(490, 120),
                AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                Font = new Font("Tahoma", 8.5F), BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };
            _gridTiers.DefaultCellStyle.SelectionBackColor = Color.FromArgb(248, 242, 238);
            _gridTiers.DefaultCellStyle.SelectionForeColor = Color.Black;
            _gridTiers.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(245, 238, 232);
            _gridTiers.ColumnHeadersDefaultCellStyle.Font = new Font("Tahoma", 8F, FontStyle.Bold);
            _gridTiers.EnableHeadersVisualStyles = false;
            content.Controls.Add(_gridTiers);

            InitTierGrid();

            Controls.Add(content);

            // â”€â”€ Buttons â”€â”€
            Panel bar = new Panel { Dock = DockStyle.Bottom, Height = 50, BackColor = Color.FromArgb(245, 240, 235) };
            Button btnSave = new Button
            {
                Text = "Save", Size = new Size(90, 32), Location = new Point(340, 9),
                FlatStyle = FlatStyle.Flat, BackColor = ClrDark, ForeColor = Color.White,
                Font = new Font("Tahoma", 9.5F, FontStyle.Bold)
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += BtnSave_Click;
            Button btnCancel = new Button
            {
                Text = "Cancel", Size = new Size(90, 32), Location = new Point(440, 9),
                FlatStyle = FlatStyle.Flat, DialogResult = DialogResult.Cancel
            };
            bar.Controls.AddRange(new Control[] { btnSave, btnCancel });
            Controls.Add(bar);
            AcceptButton = btnSave;
            CancelButton = btnCancel;

            UpdateCalcModeUI();
        }

        private void InitTierGrid()
        {
            DataTable dt = new DataTable();
            dt.Columns.Add("TierType", typeof(string));
            dt.Columns.Add("TierKey", typeof(string));
            dt.Columns.Add("RangeMin", typeof(double));
            dt.Columns.Add("RangeMax", typeof(double));
            dt.Columns.Add("FixedAmount", typeof(double));
            dt.Columns.Add("Percentage", typeof(double));
            _gridTiers.DataSource = dt;

            if (_gridTiers.Columns.Contains("TierType"))   _gridTiers.Columns["TierType"].HeaderText = "Tier Type";
            if (_gridTiers.Columns.Contains("TierKey"))    _gridTiers.Columns["TierKey"].HeaderText = "Key/Dept";
            if (_gridTiers.Columns.Contains("RangeMin"))   _gridTiers.Columns["RangeMin"].HeaderText = "Range Min";
            if (_gridTiers.Columns.Contains("RangeMax"))   _gridTiers.Columns["RangeMax"].HeaderText = "Range Max";
            if (_gridTiers.Columns.Contains("FixedAmount"))_gridTiers.Columns["FixedAmount"].HeaderText = "Fixed Amt";
            if (_gridTiers.Columns.Contains("Percentage")) _gridTiers.Columns["Percentage"].HeaderText = "Pct (%)";
        }

        private void AddTierRow()
        {
            DataTable dt = _gridTiers.DataSource as DataTable;
            if (dt == null) return;
            DataRow row = dt.NewRow();
            row["TierType"] = "SalaryRange"; row["TierKey"] = "";
            row["RangeMin"] = 0; row["RangeMax"] = 0;
            row["FixedAmount"] = 0; row["Percentage"] = 0;
            dt.Rows.Add(row);
        }

        private void RemoveTierRow()
        {
            if (_gridTiers.CurrentRow == null) return;
            DataTable dt = _gridTiers.DataSource as DataTable;
            if (dt == null || _gridTiers.CurrentRow.Index >= dt.Rows.Count) return;
            dt.Rows.RemoveAt(_gridTiers.CurrentRow.Index);
        }

        private void UpdateCalcModeUI()
        {
            string mode = (cmbCalcMode.SelectedItem != null ? cmbCalcMode.SelectedItem.ToString() : CalcModes.Fixed);
            bool showPct   = mode == CalcModes.Percentage || mode == CalcModes.Hybrid || mode == CalcModes.GlobalRule;
            bool showFixed = mode == CalcModes.Fixed || mode == CalcModes.Hybrid || mode == CalcModes.GlobalRule;
            bool showTiers = mode == CalcModes.TierBand;
            bool showBase  = mode != CalcModes.Fixed;

            txtPercentage.Enabled = showPct;
            txtValue.Enabled      = showFixed;
            cmbBaseSource.Enabled = showBase;
            _gridTiers.Visible    = showTiers;

            UpdateFormulaPreview();
        }

        private void UpdateFormulaPreview()
        {
            string mode = (cmbCalcMode.SelectedItem != null ? cmbCalcMode.SelectedItem.ToString() : CalcModes.Fixed);
            double fixedAmt = 0, pct = 0;
            double.TryParse(txtValue.Text, out fixedAmt);
            double.TryParse(txtPercentage.Text, out pct);
            string baseSrc = (cmbBaseSource.SelectedItem != null ? cmbBaseSource.SelectedItem.ToString() : "Basic");
            string formula = PayrollComponentEngine.BuildFormula(mode, fixedAmt, pct, baseSrc, 0);
            lblFormulaPreview.Text = "Formula: " + formula;
        }

        private void LoadRecord()
        {
            DataTable dt = DatabaseHelper.Query(
                "SELECT * FROM PayrollCategories WHERE Id=@id", new SQLiteParameter("@id", _editId));
            if (dt.Rows.Count == 0) return;
            DataRow r = dt.Rows[0];

            txtName.Text = r["Name"].ToString();
            _isSystem = r["IsSystem"] != DBNull.Value && Convert.ToInt32(r["IsSystem"]) == 1;

            if (r["StartDate"] != DBNull.Value && r["StartDate"].ToString().Length > 0)
                dtpStart.Value = DateTime.Parse(r["StartDate"].ToString());
            if (r["EndDate"] != DBNull.Value && r["EndDate"].ToString().Length > 0)
                dtpEnd.Value = DateTime.Parse(r["EndDate"].ToString());

            txtValue.Text = Convert.ToDouble(r["PresumedValue"]).ToString("0.##");
            chkDefault.Checked      = Convert.ToInt32(r["SelectedByDefault"]) == 1;
            chkFixed.Checked        = Convert.ToInt32(r["Fixed"]) == 1;
            chkDiscontinued.Checked = Convert.ToInt32(r["Discontinued"]) == 1;

            // New component engine fields
            string calcMode = r["CalcMode"] != DBNull.Value ? r["CalcMode"].ToString() : CalcModes.Fixed;
            for (int i = 0; i < cmbCalcMode.Items.Count; i++)
                if (cmbCalcMode.Items[i].ToString() == calcMode) { cmbCalcMode.SelectedIndex = i; break; }

            string baseSrc = r["BaseSource"] != DBNull.Value ? r["BaseSource"].ToString() : BaseSources.BasicSalary;
            for (int i = 0; i < cmbBaseSource.Items.Count; i++)
                if (cmbBaseSource.Items[i].ToString() == baseSrc) { cmbBaseSource.SelectedIndex = i; break; }

            txtPercentage.Text = r["Percentage"] != DBNull.Value
                ? Convert.ToDouble(r["Percentage"]).ToString("0.##") : "0";

            // System components: lock name editing
            if (_isSystem)
            {
                txtName.ReadOnly = true;
                txtName.BackColor = Color.FromArgb(245, 240, 235);
            }

            // Load tiers
            LoadTiers();
            UpdateCalcModeUI();
        }

        private void LoadTiers()
        {
            if (_editId < 0) return;
            DataTable dt = DatabaseHelper.Query(
                @"SELECT TierType, TierKey, RangeMin, RangeMax, FixedAmount, Percentage
                  FROM PayrollComponentTiers WHERE CategoryId=@cid ORDER BY DisplayOrder, RangeMin",
                new SQLiteParameter("@cid", _editId));
            if (dt.Rows.Count > 0)
                _gridTiers.DataSource = dt;
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(txtName.Text.Trim()))
            { Warn("Name is required."); return; }
            double val;
            if (!double.TryParse(txtValue.Text.Trim(), out val))
            { Warn("Fixed Amount must be a number."); return; }
            double pct;
            if (!double.TryParse(txtPercentage.Text.Trim(), out pct))
            { Warn("Percentage must be a number."); return; }

            try
            {
                string calcMode = (cmbCalcMode.SelectedItem != null ? cmbCalcMode.SelectedItem.ToString() : CalcModes.Fixed);
                string baseSrc  = (cmbBaseSource.SelectedItem != null ? cmbBaseSource.SelectedItem.ToString() : BaseSources.BasicSalary);

                SQLiteParameter[] p =
                {
                    new SQLiteParameter("@type",  _catType),
                    new SQLiteParameter("@name",  txtName.Text.Trim()),
                    new SQLiteParameter("@start", dtpStart.Value.ToString("yyyy-MM-dd")),
                    new SQLiteParameter("@end",   dtpEnd.Value.ToString("yyyy-MM-dd")),
                    new SQLiteParameter("@val",   val),
                    new SQLiteParameter("@def",   chkDefault.Checked ? 1 : 0),
                    new SQLiteParameter("@fixed", chkFixed.Checked ? 1 : 0),
                    new SQLiteParameter("@disc",  chkDiscontinued.Checked ? 1 : 0),
                    new SQLiteParameter("@calc",  calcMode),
                    new SQLiteParameter("@pct",   pct),
                    new SQLiteParameter("@base",  baseSrc)
                };

                if (_editId < 0)
                {
                    DatabaseHelper.NonQuery(
                        @"INSERT INTO PayrollCategories
                          (CategoryType,Name,StartDate,EndDate,PresumedValue,SelectedByDefault,Fixed,Discontinued,
                           CalcMode,Percentage,BaseSource,IsSystem,Code)
                          VALUES(@type,@name,@start,@end,@val,@def,@fixed,@disc,
                                 @calc,@pct,@base,0,NULL)", p);
                }
                else
                {
                    SQLiteParameter[] all = new SQLiteParameter[p.Length + 1];
                    Array.Copy(p, all, p.Length);
                    all[p.Length] = new SQLiteParameter("@id", _editId);
                    DatabaseHelper.NonQuery(
                        @"UPDATE PayrollCategories SET
                          Name=@name,StartDate=@start,EndDate=@end,PresumedValue=@val,
                          SelectedByDefault=@def,Fixed=@fixed,Discontinued=@disc,
                          CalcMode=@calc,Percentage=@pct,BaseSource=@base
                          WHERE Id=@id", all);
                }

                // Save tiers
                SaveTiers();

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SaveTiers()
        {
            int catId = _editId;
            if (catId < 0)
            {
                object obj = DatabaseHelper.Scalar("SELECT MAX(Id) FROM PayrollCategories");
                if (obj != null && obj != DBNull.Value) catId = Convert.ToInt32(obj);
                else return;
            }

            DatabaseHelper.NonQuery("DELETE FROM PayrollComponentTiers WHERE CategoryId=@cid",
                new SQLiteParameter("@cid", catId));

            DataTable dt = _gridTiers.DataSource as DataTable;
            if (dt == null) return;

            int order = 0;
            foreach (DataRow row in dt.Rows)
            {
                if (row.RowState == DataRowState.Deleted) continue;
                order++;
                DatabaseHelper.NonQuery(
                    @"INSERT INTO PayrollComponentTiers
                      (CategoryId, TierType, TierKey, RangeMin, RangeMax, FixedAmount, Percentage, BaseSource, DisplayOrder)
                      VALUES(@cid, @type, @key, @min, @max, @fixed, @pct, @base, @order)",
                    new SQLiteParameter("@cid", catId),
                    new SQLiteParameter("@type", row["TierType"] != DBNull.Value ? row["TierType"].ToString() : "SalaryRange"),
                    new SQLiteParameter("@key", row["TierKey"] != DBNull.Value ? (object)row["TierKey"].ToString() : DBNull.Value),
                    new SQLiteParameter("@min", row["RangeMin"] != DBNull.Value ? Convert.ToDouble(row["RangeMin"]) : 0),
                    new SQLiteParameter("@max", row["RangeMax"] != DBNull.Value && Convert.ToDouble(row["RangeMax"]) > 0
                        ? (object)Convert.ToDouble(row["RangeMax"]) : DBNull.Value),
                    new SQLiteParameter("@fixed", row["FixedAmount"] != DBNull.Value ? Convert.ToDouble(row["FixedAmount"]) : 0),
                    new SQLiteParameter("@pct", row["Percentage"] != DBNull.Value ? Convert.ToDouble(row["Percentage"]) : 0),
                    new SQLiteParameter("@base", cmbBaseSource.SelectedItem != null ? cmbBaseSource.SelectedItem.ToString() : "Basic"),
                    new SQLiteParameter("@order", order));
            }
        }

        private static void Warn(string msg)
        { MessageBox.Show(msg, "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); }

        private static void Lbl(Panel p, string t, int x, int y)
        { p.Controls.Add(new Label { Text = t, Location = new Point(x, y + 3), AutoSize = true, Font = new Font("Tahoma", 9F), ForeColor = Color.FromArgb(80, 40, 20) }); }
        private static TextBox Txt(Panel p, int x, int y, int w)
        { TextBox tb = new TextBox { Location = new Point(x, y), Width = w }; p.Controls.Add(tb); return tb; }
        private static DateTimePicker Dtp(Panel p, int x, int y, int w)
        { DateTimePicker d = new DateTimePicker { Location = new Point(x, y), Width = w, Format = DateTimePickerFormat.Short }; p.Controls.Add(d); return d; }
    }
}
