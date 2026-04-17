using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.Text;

namespace payroll
{
    // ════════════════════════════════════════════════════════════════════
    //  StatutoryRulesEngine — period-aware, table-driven statutory
    //  deduction rules engine.  Replaces all hardcoded rates with
    //  versioned rule-sets stored in the database.
    // ════════════════════════════════════════════════════════════════════

    /// <summary>Represents one PAYE tax band row.</summary>
    public class TaxBandRow
    {
        public int    Id         { get; set; }
        public int    BandOrder  { get; set; }
        public double LowerLimit { get; set; }
        public double UpperLimit { get; set; } // 0 = unlimited
        public double Rate       { get; set; }
        public string Description { get; set; }
        public bool   Enabled    { get; set; }

        public double Width { get { return UpperLimit > 0 ? UpperLimit - LowerLimit : double.MaxValue; } }
    }

    /// <summary>Immutable snapshot of all statutory rules for one effective period.</summary>
    public class StatutoryRuleSet
    {
        public int    VersionId       { get; set; }
        public string EffectivePeriod { get; set; } // "YYYY/MM"
        public string Status          { get; set; } // Draft | Active | Archived | Frozen
        public string CreatedBy       { get; set; }
        public string Notes           { get; set; }

        // ── NSSF ─────────────────────────
        public double NSSFTier1Ceiling { get; set; }
        public double NSSFTier2Ceiling { get; set; }
        public double NSSFEmployeeRate { get; set; }
        public double NSSFEmployerRate { get; set; }

        // ── SHIF ─────────────────────────
        public double SHIFRate { get; set; }

        // ── Housing Levy ─────────────────
        public double HousingLevyRate { get; set; }
        public bool   HousingLevyEnabled { get; set; }

        // ── PAYE ─────────────────────────
        public List<TaxBandRow> TaxBands { get; set; }
        public double PersonalRelief     { get; set; }
        public double InsuranceRelief    { get; set; }
        public double HousingLevyRelief  { get; set; }
        public double NonResidentRate    { get; set; }

        // ── Payroll Config ───────────────
        public double MinNetPayPercent   { get; set; }
        public double BonusMaxPercent    { get; set; }
        public double AdvanceMaxPercent  { get; set; }
        public double LoanRepayMaxPercent { get; set; }

        public StatutoryRuleSet()
        {
            TaxBands = new List<TaxBandRow>();
        }

        // ════════════════════════════════════════
        //  CALCULATION METHODS
        // ════════════════════════════════════════

        public double CalcNSSF(double gross)
        {
            double tier1 = Math.Min(gross, NSSFTier1Ceiling) * NSSFEmployeeRate;
            double tier2 = Math.Max(0, Math.Min(gross, NSSFTier2Ceiling) - NSSFTier1Ceiling) * NSSFEmployeeRate;
            return Math.Round(tier1 + tier2, 2);
        }

        public double CalcNSSFEmployer(double gross)
        {
            double tier1 = Math.Min(gross, NSSFTier1Ceiling) * NSSFEmployerRate;
            double tier2 = Math.Max(0, Math.Min(gross, NSSFTier2Ceiling) - NSSFTier1Ceiling) * NSSFEmployerRate;
            return Math.Round(tier1 + tier2, 2);
        }

        public double CalcSHIF(double gross)
        {
            return Math.Round(gross * SHIFRate, 2);
        }

        public double CalcHousingLevy(double gross)
        {
            if (!HousingLevyEnabled) return 0;
            return Math.Round(gross * HousingLevyRate, 2);
        }

        /// <summary>
        /// PAYE: Taxable = Gross - NSSF.  Apply progressive tax bands, subtract relief.
        /// Uses the TaxBands list instead of hardcoded arrays.
        /// </summary>
        public double CalcPAYE(double gross, double nssf, double extraRelief)
        {
            double taxable = gross - nssf;
            if (taxable <= 0) return 0;

            double tax = 0;
            double remaining = taxable;

            foreach (TaxBandRow band in TaxBands)
            {
                if (!band.Enabled) continue;
                if (remaining <= 0) break;
                double width = band.Width;
                double slice = Math.Min(remaining, width);
                tax += slice * band.Rate;
                remaining -= slice;
            }

            double totalRelief = PersonalRelief + InsuranceRelief + HousingLevyRelief + extraRelief;
            tax -= totalRelief;
            return Math.Round(Math.Max(tax, 0), 2);
        }

        /// <summary>Tax before any relief deductions (for reporting).</summary>
        public double CalcTaxBeforeRelief(double taxableIncome)
        {
            if (taxableIncome <= 0) return 0;
            double tax = 0;
            double remaining = taxableIncome;
            foreach (TaxBandRow band in TaxBands)
            {
                if (!band.Enabled) continue;
                if (remaining <= 0) break;
                double width = band.Width;
                double slice = Math.Min(remaining, width);
                tax += slice * band.Rate;
                remaining -= slice;
            }
            return Math.Round(tax, 2);
        }

        /// <summary>Generate a JSON-like snapshot string for audit persistence.</summary>
        public string ToSnapshotJson()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine("  \"versionId\": " + VersionId + ",");
            sb.AppendLine("  \"effectivePeriod\": \"" + EffectivePeriod + "\",");
            sb.AppendLine("  \"nssfTier1Ceiling\": " + NSSFTier1Ceiling + ",");
            sb.AppendLine("  \"nssfTier2Ceiling\": " + NSSFTier2Ceiling + ",");
            sb.AppendLine("  \"nssfEmployeeRate\": " + NSSFEmployeeRate + ",");
            sb.AppendLine("  \"nssfEmployerRate\": " + NSSFEmployerRate + ",");
            sb.AppendLine("  \"shifRate\": " + SHIFRate + ",");
            sb.AppendLine("  \"housingLevyRate\": " + HousingLevyRate + ",");
            sb.AppendLine("  \"housingLevyEnabled\": " + (HousingLevyEnabled ? "true" : "false") + ",");
            sb.AppendLine("  \"personalRelief\": " + PersonalRelief + ",");
            sb.AppendLine("  \"insuranceRelief\": " + InsuranceRelief + ",");
            sb.AppendLine("  \"housingLevyRelief\": " + HousingLevyRelief + ",");
            sb.AppendLine("  \"nonResidentRate\": " + NonResidentRate + ",");
            sb.AppendLine("  \"minNetPayPercent\": " + MinNetPayPercent + ",");
            sb.AppendLine("  \"taxBands\": [");
            for (int i = 0; i < TaxBands.Count; i++)
            {
                TaxBandRow b = TaxBands[i];
                sb.Append("    { \"order\": " + b.BandOrder + ", \"lower\": " + b.LowerLimit +
                    ", \"upper\": " + b.UpperLimit + ", \"rate\": " + b.Rate +
                    ", \"enabled\": " + (b.Enabled ? "true" : "false") + " }");
                if (i < TaxBands.Count - 1) sb.Append(",");
                sb.AppendLine();
            }
            sb.AppendLine("  ]");
            sb.AppendLine("}");
            return sb.ToString();
        }

        // ════════════════════════════════════════
        //  Backward-compatible bridge arrays
        //  (for existing CalcPAYE signatures in report pages)
        // ════════════════════════════════════════

        public double[] GetBandWidths()
        {
            List<double> widths = new List<double>();
            for (int i = 0; i < TaxBands.Count; i++)
            {
                if (!TaxBands[i].Enabled) continue;
                // Last band has unlimited width — skip
                if (TaxBands[i].UpperLimit <= 0 && i == TaxBands.Count - 1) continue;
                widths.Add(TaxBands[i].Width);
            }
            return widths.ToArray();
        }

        public double[] GetBandRates()
        {
            List<double> rates = new List<double>();
            foreach (TaxBandRow b in TaxBands)
                if (b.Enabled) rates.Add(b.Rate);
            return rates.ToArray();
        }
    }

    // ════════════════════════════════════════════════════════════════════
    //  ENGINE — loading, saving, carry-forward, snapshot
    // ════════════════════════════════════════════════════════════════════

    public static class StatutoryRulesEngine
    {
        /// <summary>
        /// Loads the active StatutoryRuleSet for a given period.
        /// Resolution order:
        ///   1. Active version for this period
        ///   2. Carry-forward from latest Active or Frozen version
        ///   3. Legacy migration from SystemSettings
        ///   4. Auto-create from KenyanPayrollDefaults (hardcoded fallback)
        /// PAYE will NEVER be 0 due to missing configuration.
        /// </summary>
        public static StatutoryRuleSet LoadForPeriod(SQLiteConnection conn, int year, int month)
        {
            string period = year + "/" + month.ToString("D2");

            // 1. Look for an Active version matching this period
            int? versionId = FindActiveVersion(conn, period);

            // 2. Try carry-forward from Active or Frozen versions
            if (!versionId.HasValue)
                versionId = CarryForward(conn, period);

            // 3. Try legacy migration from SystemSettings
            if (!versionId.HasValue)
            {
                MigrateLegacyRules(conn);
                versionId = FindActiveVersion(conn, period);
                if (!versionId.HasValue)
                    versionId = CarryForward(conn, period);
            }

            // 4. Last resort: auto-create from hardcoded Kenyan defaults
            if (!versionId.HasValue)
            {
                int newId = KenyanPayrollDefaults.EnsureActiveVersion(conn, period);
                versionId = newId;
            }

            StatutoryRuleSet rs = LoadVersion(conn, versionId.Value);

            // 5. Defensive: ensure tax bands exist (auto-repair if empty)
            if (rs.TaxBands.Count == 0 || !HasEnabledBands(rs))
            {
                KenyanPayrollDefaults.EnsureTaxBandsExist(conn, versionId.Value);
                rs.TaxBands = LoadTaxBands(conn, versionId.Value);
            }

            // 6. Ultimate fallback: if DB bands STILL empty, use hardcoded bands
            if (rs.TaxBands.Count == 0 || !HasEnabledBands(rs))
            {
                StatutoryRuleSet fallback = KenyanPayrollDefaults.BuildFallbackRuleSet();
                rs.TaxBands = fallback.TaxBands;
                rs.PersonalRelief = fallback.PersonalRelief;
            }

            return rs;
        }

        /// <summary>Returns true if at least one tax band is enabled.</summary>
        private static bool HasEnabledBands(StatutoryRuleSet rs)
        {
            foreach (TaxBandRow b in rs.TaxBands)
                if (b.Enabled) return true;
            return false;
        }

        /// <summary>Loads a specific rule version by its ID.</summary>
        public static StatutoryRuleSet LoadVersion(SQLiteConnection conn, int versionId)
        {
            StatutoryRuleSet rs = new StatutoryRuleSet();
            rs.VersionId = versionId;

            // Header
            using (SQLiteCommand cmd = new SQLiteCommand(
                "SELECT EffectivePeriod, Status, CreatedBy, Notes FROM StatutoryRuleVersions WHERE Id=@id", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@id", versionId));
                using (SQLiteDataReader rdr = cmd.ExecuteReader())
                {
                    if (rdr.Read())
                    {
                        rs.EffectivePeriod = rdr["EffectivePeriod"].ToString();
                        rs.Status = rdr["Status"].ToString();
                        rs.CreatedBy = rdr["CreatedBy"] != DBNull.Value ? rdr["CreatedBy"].ToString() : "";
                        rs.Notes = rdr["Notes"] != DBNull.Value ? rdr["Notes"].ToString() : "";
                    }
                }
            }

            // Rules key-value pairs
            Dictionary<string, double> rules = new Dictionary<string, double>();
            using (SQLiteCommand cmd = new SQLiteCommand(
                "SELECT Category, RuleKey, RuleValue FROM StatutoryRules WHERE VersionId=@vid", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@vid", versionId));
                using (SQLiteDataReader rdr = cmd.ExecuteReader())
                {
                    while (rdr.Read())
                    {
                        string key = rdr["Category"].ToString() + "." + rdr["RuleKey"].ToString();
                        rules[key] = Convert.ToDouble(rdr["RuleValue"]);
                    }
                }
            }

            // Map rules to strongly-typed properties
            rs.NSSFTier1Ceiling = GetRule(rules, "NSSF.Tier1Ceiling", 7000);
            rs.NSSFTier2Ceiling = GetRule(rules, "NSSF.Tier2Ceiling", 36000);
            rs.NSSFEmployeeRate = GetRule(rules, "NSSF.EmployeeRate", 0.06);
            rs.NSSFEmployerRate = GetRule(rules, "NSSF.EmployerRate", 0.06);
            rs.SHIFRate = GetRule(rules, "SHIF.Rate", 0.0275);
            rs.HousingLevyRate = GetRule(rules, "HousingLevy.Rate", 0.015);
            rs.HousingLevyEnabled = GetRule(rules, "HousingLevy.Enabled", 0) >= 1;
            rs.PersonalRelief = GetRule(rules, "PAYE.PersonalRelief", 2400);
            rs.InsuranceRelief = GetRule(rules, "PAYE.InsuranceRelief", 0);
            rs.HousingLevyRelief = GetRule(rules, "PAYE.HousingLevyRelief", 0);
            rs.NonResidentRate = GetRule(rules, "PAYE.NonResidentRate", 0.30);
            rs.MinNetPayPercent = GetRule(rules, "PayrollConfig.MinNetPayPercent", 0.25);
            rs.BonusMaxPercent = GetRule(rules, "PayrollConfig.BonusMaxPercent", 0.50);
            rs.AdvanceMaxPercent = GetRule(rules, "PayrollConfig.AdvanceMaxPercent", 0.30);
            rs.LoanRepayMaxPercent = GetRule(rules, "PayrollConfig.LoanRepayMaxPercent", 0.40);

            // Tax bands
            rs.TaxBands = LoadTaxBands(conn, versionId);

            return rs;
        }

        public static List<TaxBandRow> LoadTaxBands(SQLiteConnection conn, int versionId)
        {
            List<TaxBandRow> bands = new List<TaxBandRow>();
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"SELECT Id, BandOrder, LowerLimit, UpperLimit, Rate, Description, Enabled
                  FROM StatutoryTaxBands WHERE VersionId=@vid ORDER BY BandOrder", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@vid", versionId));
                using (SQLiteDataReader rdr = cmd.ExecuteReader())
                {
                    while (rdr.Read())
                    {
                        bands.Add(new TaxBandRow
                        {
                            Id = Convert.ToInt32(rdr["Id"]),
                            BandOrder = Convert.ToInt32(rdr["BandOrder"]),
                            LowerLimit = Convert.ToDouble(rdr["LowerLimit"]),
                            UpperLimit = rdr["UpperLimit"] != DBNull.Value ? Convert.ToDouble(rdr["UpperLimit"]) : 0,
                            Rate = Convert.ToDouble(rdr["Rate"]),
                            Description = rdr["Description"] != DBNull.Value ? rdr["Description"].ToString() : "",
                            Enabled = rdr["Enabled"] != DBNull.Value && Convert.ToInt32(rdr["Enabled"]) == 1
                        });
                    }
                }
            }
            return bands;
        }

        // ────────────────────────────────────────────────
        //  Find active version for a period
        // ────────────────────────────────────────────────

        private static int? FindActiveVersion(SQLiteConnection conn, string period)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"SELECT Id FROM StatutoryRuleVersions
                  WHERE Status='Active' AND EffectivePeriod <= @p
                  ORDER BY EffectivePeriod DESC LIMIT 1", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@p", period));
                object val = cmd.ExecuteScalar();
                if (val != null && val != DBNull.Value) return Convert.ToInt32(val);
            }
            return null;
        }

        /// <summary>Finds all versions for display.</summary>
        public static DataTable LoadAllVersions(SQLiteConnection conn)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"SELECT Id, EffectivePeriod, Status, CreatedBy, CreatedAt, Notes
                  FROM StatutoryRuleVersions ORDER BY EffectivePeriod DESC, Id DESC", conn))
            using (SQLiteDataAdapter da = new SQLiteDataAdapter(cmd))
            {
                DataTable dt = new DataTable();
                da.Fill(dt);
                return dt;
            }
        }

        /// <summary>Loads all rules for a version as a DataTable.</summary>
        public static DataTable LoadRulesTable(SQLiteConnection conn, int versionId)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"SELECT Id, Category, RuleKey, RuleValue, Description, DisplayOrder
                  FROM StatutoryRules WHERE VersionId=@vid ORDER BY Category, DisplayOrder", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@vid", versionId));
                using (SQLiteDataAdapter da = new SQLiteDataAdapter(cmd))
                {
                    DataTable dt = new DataTable();
                    da.Fill(dt);
                    return dt;
                }
            }
        }

        // ────────────────────────────────────────────────
        //  Carry-Forward
        // ────────────────────────────────────────────────

        /// <summary>Clones the latest active or frozen version for a new period. Returns new version Id.</summary>
        public static int? CarryForward(SQLiteConnection conn, string newPeriod)
        {
            // Find latest Active or Frozen version (Frozen versions are still valid read-only sources)
            int? sourceId = null;
            using (SQLiteCommand cmd = new SQLiteCommand(
                "SELECT Id FROM StatutoryRuleVersions WHERE Status IN ('Active','Frozen') ORDER BY EffectivePeriod DESC, Id DESC LIMIT 1", conn))
            {
                object val = cmd.ExecuteScalar();
                if (val != null && val != DBNull.Value) sourceId = Convert.ToInt32(val);
            }
            if (!sourceId.HasValue) return null;

            return CloneVersion(conn, sourceId.Value, newPeriod, "Active", "Auto carry-forward from previous period");
        }

        /// <summary>Clones a version. Returns new version Id.</summary>
        public static int CloneVersion(SQLiteConnection conn, int sourceVersionId, string newPeriod,
            string status, string notes)
        {
            string now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            string user = AppSession.DisplayName;

            // Insert new version header
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"INSERT INTO StatutoryRuleVersions (EffectivePeriod, Status, CreatedBy, CreatedAt, Notes, PreviousVersionId)
                  VALUES(@period, @status, @user, @now, @notes, @prevId)", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@period", newPeriod));
                cmd.Parameters.Add(new SQLiteParameter("@status", status));
                cmd.Parameters.Add(new SQLiteParameter("@user", user));
                cmd.Parameters.Add(new SQLiteParameter("@now", now));
                cmd.Parameters.Add(new SQLiteParameter("@notes", notes));
                cmd.Parameters.Add(new SQLiteParameter("@prevId", sourceVersionId));
                cmd.ExecuteNonQuery();
            }

            int newId;
            using (SQLiteCommand cmd = new SQLiteCommand("SELECT last_insert_rowid()", conn))
                newId = Convert.ToInt32(cmd.ExecuteScalar());

            // Clone rules
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"INSERT INTO StatutoryRules (VersionId, Category, RuleKey, RuleValue, Description, DisplayOrder)
                  SELECT @newId, Category, RuleKey, RuleValue, Description, DisplayOrder
                  FROM StatutoryRules WHERE VersionId=@srcId", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@newId", newId));
                cmd.Parameters.Add(new SQLiteParameter("@srcId", sourceVersionId));
                cmd.ExecuteNonQuery();
            }

            // Clone tax bands
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"INSERT INTO StatutoryTaxBands (VersionId, BandOrder, LowerLimit, UpperLimit, Rate, Description, Enabled)
                  SELECT @newId, BandOrder, LowerLimit, UpperLimit, Rate, Description, Enabled
                  FROM StatutoryTaxBands WHERE VersionId=@srcId", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@newId", newId));
                cmd.Parameters.Add(new SQLiteParameter("@srcId", sourceVersionId));
                cmd.ExecuteNonQuery();
            }

            return newId;
        }

        // ────────────────────────────────────────────────
        //  Version Management
        // ────────────────────────────────────────────────

        /// <summary>Activates a version and archives any other Active version for the same period.</summary>
        public static void ActivateVersion(SQLiteConnection conn, int versionId)
        {
            // Get the period of this version
            string period = "";
            using (SQLiteCommand cmd = new SQLiteCommand(
                "SELECT EffectivePeriod FROM StatutoryRuleVersions WHERE Id=@id", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@id", versionId));
                object val = cmd.ExecuteScalar();
                if (val != null) period = val.ToString();
            }

            // Archive any other Active version for the same period
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"UPDATE StatutoryRuleVersions SET Status='Archived'
                  WHERE EffectivePeriod=@p AND Status='Active' AND Id<>@id", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@p", period));
                cmd.Parameters.Add(new SQLiteParameter("@id", versionId));
                cmd.ExecuteNonQuery();
            }

            // Activate
            using (SQLiteCommand cmd = new SQLiteCommand(
                "UPDATE StatutoryRuleVersions SET Status='Active' WHERE Id=@id", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@id", versionId));
                cmd.ExecuteNonQuery();
            }
        }

        /// <summary>Archives a version.</summary>
        public static void ArchiveVersion(SQLiteConnection conn, int versionId)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(
                "UPDATE StatutoryRuleVersions SET Status='Archived' WHERE Id=@id", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@id", versionId));
                cmd.ExecuteNonQuery();
            }
        }

        // ────────────────────────────────────────────────
        //  Rule CRUD
        // ────────────────────────────────────────────────

        public static void SaveRule(SQLiteConnection conn, int ruleId, double newValue)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(
                "UPDATE StatutoryRules SET RuleValue=@val WHERE Id=@id", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@val", newValue));
                cmd.Parameters.Add(new SQLiteParameter("@id", ruleId));
                cmd.ExecuteNonQuery();
            }
        }

        public static void SaveTaxBand(SQLiteConnection conn, int bandId, double lower, double upper,
            double rate, string desc, bool enabled)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"UPDATE StatutoryTaxBands SET LowerLimit=@lo, UpperLimit=@up, Rate=@r,
                  Description=@d, Enabled=@en WHERE Id=@id", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@lo", lower));
                cmd.Parameters.Add(new SQLiteParameter("@up", upper));
                cmd.Parameters.Add(new SQLiteParameter("@r", rate));
                cmd.Parameters.Add(new SQLiteParameter("@d", desc));
                cmd.Parameters.Add(new SQLiteParameter("@en", enabled ? 1 : 0));
                cmd.Parameters.Add(new SQLiteParameter("@id", bandId));
                cmd.ExecuteNonQuery();
            }
        }

        public static void AddTaxBand(SQLiteConnection conn, int versionId, int order,
            double lower, double upper, double rate, string desc)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"INSERT INTO StatutoryTaxBands (VersionId, BandOrder, LowerLimit, UpperLimit, Rate, Description, Enabled)
                  VALUES(@vid, @ord, @lo, @up, @r, @d, 1)", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@vid", versionId));
                cmd.Parameters.Add(new SQLiteParameter("@ord", order));
                cmd.Parameters.Add(new SQLiteParameter("@lo", lower));
                cmd.Parameters.Add(new SQLiteParameter("@up", upper));
                cmd.Parameters.Add(new SQLiteParameter("@r", rate));
                cmd.Parameters.Add(new SQLiteParameter("@d", desc));
                cmd.ExecuteNonQuery();
            }
        }

        public static void DeleteTaxBand(SQLiteConnection conn, int bandId)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(
                "DELETE FROM StatutoryTaxBands WHERE Id=@id", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@id", bandId));
                cmd.ExecuteNonQuery();
            }
        }

        // ────────────────────────────────────────────────
        //  Payroll Run Snapshot
        // ────────────────────────────────────────────────

        /// <summary>
        /// Saves an immutable snapshot of the rule set used for an approved payroll run.
        /// </summary>
        public static void SaveSnapshot(SQLiteConnection conn, long payrollRunId, StatutoryRuleSet ruleSet)
        {
            string json = ruleSet.ToSnapshotJson();
            string now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

            using (SQLiteCommand cmd = new SQLiteCommand(
                @"INSERT INTO PayrollRunSnapshots (PayrollRunId, VersionId, RulesJson, SnapshotAt)
                  VALUES(@rid, @vid, @json, @ts)", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@rid", payrollRunId));
                cmd.Parameters.Add(new SQLiteParameter("@vid", ruleSet.VersionId));
                cmd.Parameters.Add(new SQLiteParameter("@json", json));
                cmd.Parameters.Add(new SQLiteParameter("@ts", now));
                cmd.ExecuteNonQuery();
            }
        }

        /// <summary>Load snapshot JSON for a given payroll run (for audit viewing).</summary>
        public static string LoadSnapshotJson(SQLiteConnection conn, long payrollRunId)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(
                "SELECT RulesJson FROM PayrollRunSnapshots WHERE PayrollRunId=@rid", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@rid", payrollRunId));
                object val = cmd.ExecuteScalar();
                return (val != null && val != DBNull.Value) ? val.ToString() : null;
            }
        }

        // ────────────────────────────────────────────────
        //  Legacy Migration
        // ────────────────────────────────────────────────

        /// <summary>
        /// One-time migration: reads SystemSettings and creates the first
        /// StatutoryRuleVersions + StatutoryRules + StatutoryTaxBands rows.
        /// </summary>
        public static void MigrateLegacyRules(SQLiteConnection conn)
        {
            // Check if already migrated
            using (SQLiteCommand chk = new SQLiteCommand(
                "SELECT COUNT(*) FROM StatutoryRuleVersions", conn))
            {
                object cnt = chk.ExecuteScalar();
                if (cnt != null && Convert.ToInt32(cnt) > 0) return;
            }

            string now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            string period = "2020/01"; // earliest effective

            // Create the first version
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"INSERT INTO StatutoryRuleVersions (EffectivePeriod, Status, CreatedBy, CreatedAt, Notes)
                  VALUES(@p, 'Active', 'System', @now, 'Auto-migrated from legacy SystemSettings')", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@p", period));
                cmd.Parameters.Add(new SQLiteParameter("@now", now));
                cmd.ExecuteNonQuery();
            }

            int verId;
            using (SQLiteCommand cmd = new SQLiteCommand("SELECT last_insert_rowid()", conn))
                verId = Convert.ToInt32(cmd.ExecuteScalar());

            // Migrate all relevant SystemSettings categories
            string[] categories = { "NSSF", "SHIF", "HousingLevy", "PAYE", "PayrollConfig" };
            foreach (string cat in categories)
            {
                using (SQLiteCommand cmd = new SQLiteCommand(
                    "SELECT SettingKey, SettingValue, Description, DisplayOrder FROM SystemSettings WHERE Category=@c",
                    conn))
                {
                    cmd.Parameters.Add(new SQLiteParameter("@c", cat));
                    using (SQLiteDataReader rdr = cmd.ExecuteReader())
                    {
                        while (rdr.Read())
                        {
                            string key = rdr["SettingKey"].ToString();
                            // Skip PAYE band widths/rates — we'll create proper tax bands
                            if (cat == "PAYE" && key.StartsWith("Band")) continue;

                            using (SQLiteCommand ins = new SQLiteCommand(
                                @"INSERT INTO StatutoryRules (VersionId, Category, RuleKey, RuleValue, Description, DisplayOrder)
                                  VALUES(@vid, @cat, @key, @val, @desc, @ord)", conn))
                            {
                                ins.Parameters.Add(new SQLiteParameter("@vid", verId));
                                ins.Parameters.Add(new SQLiteParameter("@cat", cat));
                                ins.Parameters.Add(new SQLiteParameter("@key", key));
                                ins.Parameters.Add(new SQLiteParameter("@val", Convert.ToDouble(rdr["SettingValue"])));
                                ins.Parameters.Add(new SQLiteParameter("@desc",
                                    rdr["Description"] != DBNull.Value ? rdr["Description"].ToString() : ""));
                                ins.Parameters.Add(new SQLiteParameter("@ord",
                                    rdr["DisplayOrder"] != DBNull.Value ? Convert.ToInt32(rdr["DisplayOrder"]) : 0));
                                ins.ExecuteNonQuery();
                            }
                        }
                    }
                }
            }

            // Add Housing Levy enabled flag from PayrollConfig
            double hlEnabled = 0;
            using (SQLiteCommand cmd = new SQLiteCommand(
                "SELECT SettingValue FROM SystemSettings WHERE Category='PayrollConfig' AND SettingKey='EnableHousingLevy'", conn))
            {
                object val = cmd.ExecuteScalar();
                if (val != null && val != DBNull.Value) hlEnabled = Convert.ToDouble(val);
            }
            InsertRule(conn, verId, "HousingLevy", "Enabled", hlEnabled, "Housing Levy enabled flag", 2);

            // Add insurance/housing relief placeholders
            InsertRule(conn, verId, "PAYE", "InsuranceRelief", 0, "Monthly insurance relief (KES)", 12);
            InsertRule(conn, verId, "PAYE", "HousingLevyRelief", 0, "Monthly housing levy relief (KES)", 13);

            // Create tax bands from legacy PAYE band widths/rates
            double b1w = GetLegacySetting(conn, "PAYE", "Band1Width", 24000);
            double b2w = GetLegacySetting(conn, "PAYE", "Band2Width", 8333);
            double b3w = GetLegacySetting(conn, "PAYE", "Band3Width", 467667);
            double b4w = GetLegacySetting(conn, "PAYE", "Band4Width", 300000);
            double b1r = GetLegacySetting(conn, "PAYE", "Band1Rate", 0.10);
            double b2r = GetLegacySetting(conn, "PAYE", "Band2Rate", 0.25);
            double b3r = GetLegacySetting(conn, "PAYE", "Band3Rate", 0.30);
            double b4r = GetLegacySetting(conn, "PAYE", "Band4Rate", 0.325);
            double b5r = GetLegacySetting(conn, "PAYE", "Band5Rate", 0.35);

            double cumLower = 0;
            double[][] bands = {
                new[]{ cumLower, cumLower + b1w, b1r },
                new[]{ cumLower + b1w, cumLower + b1w + b2w, b2r },
                new[]{ cumLower + b1w + b2w, cumLower + b1w + b2w + b3w, b3r },
                new[]{ cumLower + b1w + b2w + b3w, cumLower + b1w + b2w + b3w + b4w, b4r },
                new[]{ cumLower + b1w + b2w + b3w + b4w, 0, b5r } // 0 = unlimited
            };

            string[] bandDescs = {
                "Band 1 (10%)", "Band 2 (25%)", "Band 3 (30%)", "Band 4 (32.5%)", "Band 5 (35%) — remainder"
            };

            for (int i = 0; i < bands.Length; i++)
            {
                using (SQLiteCommand cmd = new SQLiteCommand(
                    @"INSERT INTO StatutoryTaxBands (VersionId, BandOrder, LowerLimit, UpperLimit, Rate, Description, Enabled)
                      VALUES(@vid, @ord, @lo, @up, @r, @d, 1)", conn))
                {
                    cmd.Parameters.Add(new SQLiteParameter("@vid", verId));
                    cmd.Parameters.Add(new SQLiteParameter("@ord", i + 1));
                    cmd.Parameters.Add(new SQLiteParameter("@lo", bands[i][0]));
                    cmd.Parameters.Add(new SQLiteParameter("@up", bands[i][1] > 0 ? (object)bands[i][1] : DBNull.Value));
                    cmd.Parameters.Add(new SQLiteParameter("@r", bands[i][2]));
                    cmd.Parameters.Add(new SQLiteParameter("@d", bandDescs[i]));
                    cmd.ExecuteNonQuery();
                }
            }

            // Log migration
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"INSERT INTO RuleMigrationLog (MigratedAt, FromTable, Notes)
                  VALUES(@ts, 'SystemSettings', 'Initial migration of legacy statutory rates')", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@ts", now));
                cmd.ExecuteNonQuery();
            }
        }

        // ────────────────────────────────────────────────
        //  Validation
        // ────────────────────────────────────────────────

        /// <summary>Validates a rule set for common problems. Returns list of warnings.</summary>
        public static List<string> Validate(StatutoryRuleSet rs)
        {
            List<string> warnings = new List<string>();

            if (rs.NSSFEmployeeRate > 1) warnings.Add("NSSF employee rate is above 100%");
            if (rs.NSSFEmployerRate > 1) warnings.Add("NSSF employer rate is above 100%");
            if (rs.SHIFRate > 1) warnings.Add("SHIF rate is above 100%");
            if (rs.HousingLevyRate > 1) warnings.Add("Housing Levy rate is above 100%");
            if (rs.NSSFTier1Ceiling > rs.NSSFTier2Ceiling) warnings.Add("NSSF Tier 1 ceiling exceeds Tier 2 ceiling");
            if (rs.PersonalRelief < 0) warnings.Add("Personal relief is negative");

            if (rs.TaxBands.Count == 0)
                warnings.Add("No PAYE tax bands defined");

            // Check for overlapping/gap tax bands
            for (int i = 1; i < rs.TaxBands.Count; i++)
            {
                if (rs.TaxBands[i].LowerLimit < rs.TaxBands[i - 1].UpperLimit && rs.TaxBands[i - 1].UpperLimit > 0)
                    warnings.Add("Tax bands " + (i) + " and " + (i + 1) + " overlap");
            }

            return warnings;
        }

        // ────────────────────────────────────────────────
        //  Private helpers
        // ────────────────────────────────────────────────

        private static double GetRule(Dictionary<string, double> rules, string key, double defaultValue)
        {
            return rules.ContainsKey(key) ? rules[key] : defaultValue;
        }

        private static double GetLegacySetting(SQLiteConnection conn, string category, string key, double def)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(
                "SELECT SettingValue FROM SystemSettings WHERE Category=@c AND SettingKey=@k", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@c", category));
                cmd.Parameters.Add(new SQLiteParameter("@k", key));
                object val = cmd.ExecuteScalar();
                return (val != null && val != DBNull.Value) ? Convert.ToDouble(val) : def;
            }
        }

        private static void InsertRule(SQLiteConnection conn, int verId, string cat, string key,
            double val, string desc, int order)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"INSERT INTO StatutoryRules (VersionId, Category, RuleKey, RuleValue, Description, DisplayOrder)
                  VALUES(@vid, @cat, @key, @val, @desc, @ord)", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@vid", verId));
                cmd.Parameters.Add(new SQLiteParameter("@cat", cat));
                cmd.Parameters.Add(new SQLiteParameter("@key", key));
                cmd.Parameters.Add(new SQLiteParameter("@val", val));
                cmd.Parameters.Add(new SQLiteParameter("@desc", desc));
                cmd.Parameters.Add(new SQLiteParameter("@ord", order));
                cmd.ExecuteNonQuery();
            }
        }
    }
}

