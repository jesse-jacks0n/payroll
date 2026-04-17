using System;
using System.Collections.Generic;
using System.Data.SQLite;

namespace payroll
{
    // ════════════════════════════════════════════════════════════════════
    //  KENYAN PAYROLL DEFAULTS — hardcoded statutory constants that
    //  NEVER depend on database state. This is the ultimate fallback
    //  ensuring PAYE, NSSF, SHIF, and Housing Levy always compute.
    //
    //  Version: Kenya Finance Act 2025/2026
    //  Effective: January 2025 onwards
    // ════════════════════════════════════════════════════════════════════

    public static class KenyanPayrollDefaults
    {
        // ── NSSF (New NSSF Act 2013, effective Feb 2024) ──
        public const double NSSF_Tier1Ceiling  = 7000;
        public const double NSSF_Tier2Ceiling  = 36000;
        public const double NSSF_EmployeeRate  = 0.06;
        public const double NSSF_EmployerRate  = 0.06;

        // ── SHIF (Social Health Insurance Fund, replaced NHIF Oct 2024) ──
        public const double SHIF_Rate = 0.0275; // 2.75% of gross

        // ── Housing Levy (Affordable Housing Act 2024) ──
        public const double HousingLevy_Rate = 0.015; // 1.5% of gross

        // ── PAYE Tax Bands (Monthly, Kenya Finance Act 2023 onwards) ──
        //    Band 1:  first  24,000  @ 10%
        //    Band 2:  next    8,333  @ 25%
        //    Band 3:  next  467,667  @ 30%
        //    Band 4:  next  300,000  @ 32.5%
        //    Band 5:  above 800,000  @ 35%
        public static readonly double[] PAYE_BandWidths = { 24000, 8333, 467667, 300000 };
        public static readonly double[] PAYE_BandRates  = { 0.10, 0.25, 0.30, 0.325, 0.35 };

        // Cumulative band limits (for StatutoryTaxBands table)
        public static readonly double[] PAYE_BandLower = { 0, 24000, 32333, 500000, 800000 };
        public static readonly double[] PAYE_BandUpper = { 24000, 32333, 500000, 800000, 0 }; // 0 = unlimited
        public static readonly string[] PAYE_BandDescs = {
            "First 24,000 @ 10%",
            "Next 8,333 @ 25%",
            "Next 467,667 @ 30%",
            "Next 300,000 @ 32.5%",
            "Excess over 800,000 @ 35%"
        };

        // ── Personal Relief ──
        public const double PersonalRelief     = 2400;   // KES per month
        public const double InsuranceRelief    = 0;
        public const double HousingLevyRelief  = 0;
        public const double NonResidentRate    = 0.30;

        // ── Payroll Config Defaults ──
        public const double MinNetPayPercent    = 0.25;
        public const double BonusMaxPercent     = 0.50;
        public const double AdvanceMaxPercent   = 0.30;
        public const double LoanRepayMaxPercent = 0.40;

        // ═══════════════════════════════════════════════════════════
        //  HARDCODED PAYE CALCULATION — zero DB dependency
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Calculates PAYE using hardcoded Kenya 2025/2026 progressive tax bands.
        /// This method NEVER reads from the database.
        /// </summary>
        public static double CalcPAYE(double gross, double nssf)
        {
            double taxable = gross - nssf;
            if (taxable <= 0) return 0;

            double tax = 0;
            double remaining = taxable;
            for (int i = 0; i < PAYE_BandRates.Length; i++)
            {
                if (remaining <= 0) break;
                double bandAmt = (i < PAYE_BandWidths.Length) ? PAYE_BandWidths[i] : remaining;
                double slice = Math.Min(remaining, bandAmt);
                tax += slice * PAYE_BandRates[i];
                remaining -= slice;
            }

            tax -= PersonalRelief;
            return Math.Round(Math.Max(tax, 0), 2);
        }

        /// <summary>
        /// Calculates NSSF using hardcoded Kenyan tiered rates.
        /// </summary>
        public static double CalcNSSF(double gross)
        {
            double tier1 = Math.Min(gross, NSSF_Tier1Ceiling) * NSSF_EmployeeRate;
            double tier2 = Math.Max(0, Math.Min(gross, NSSF_Tier2Ceiling) - NSSF_Tier1Ceiling) * NSSF_EmployeeRate;
            return Math.Round(tier1 + tier2, 2);
        }

        /// <summary>
        /// Calculates SHIF using hardcoded rate.
        /// </summary>
        public static double CalcSHIF(double gross)
        {
            return Math.Round(gross * SHIF_Rate, 2);
        }

        /// <summary>
        /// Calculates Housing Levy using hardcoded rate.
        /// </summary>
        public static double CalcHousingLevy(double gross)
        {
            return Math.Round(gross * HousingLevy_Rate, 2);
        }

        // ═══════════════════════════════════════════════════════════
        //  PAYE BAND-BY-BAND BREAKDOWN (for explainability)
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Returns a detailed band-by-band PAYE breakdown for display.
        /// </summary>
        public static List<PAYEBandResult> CalculatePAYEBreakdown(double gross, double nssf)
        {
            List<PAYEBandResult> result = new List<PAYEBandResult>();
            double taxable = gross - nssf;
            if (taxable <= 0) return result;

            double remaining = taxable;
            double cumulativeTax = 0;

            for (int i = 0; i < PAYE_BandRates.Length; i++)
            {
                if (remaining <= 0) break;
                double bandAmt = (i < PAYE_BandWidths.Length) ? PAYE_BandWidths[i] : remaining;
                double slice = Math.Min(remaining, bandAmt);
                double tax = slice * PAYE_BandRates[i];
                cumulativeTax += tax;

                result.Add(new PAYEBandResult
                {
                    BandNumber = i + 1,
                    Description = PAYE_BandDescs[i],
                    LowerLimit = PAYE_BandLower[i],
                    UpperLimit = PAYE_BandUpper[i],
                    Rate = PAYE_BandRates[i],
                    TaxableSlice = slice,
                    TaxOnBand = Math.Round(tax, 2),
                    CumulativeTax = Math.Round(cumulativeTax, 2)
                });

                remaining -= slice;
            }

            return result;
        }

        /// <summary>
        /// Calculates a full PAYE explanation string for display.
        /// </summary>
        public static string FormatPAYEExplanation(double gross, double nssf, double extraRelief = 0)
        {
            double taxable = gross - nssf;
            if (taxable <= 0)
                return "Taxable income is 0 or negative. No PAYE due.\n" +
                       "  Gross: " + gross.ToString("N2") + "\n" +
                       "  NSSF: " + nssf.ToString("N2") + "\n" +
                       "  Taxable: " + taxable.ToString("N2");

            var bands = CalculatePAYEBreakdown(gross, nssf);
            var sb = new System.Text.StringBuilder();

            sb.AppendLine("═══ PAYE CALCULATION BREAKDOWN ═══");
            sb.AppendLine();
            sb.AppendLine("Gross Earnings:           " + gross.ToString("N2"));
            sb.AppendLine("Less NSSF (pre-tax):     (" + nssf.ToString("N2") + ")");
            sb.AppendLine("                          ─────────");
            sb.AppendLine("Taxable Income:           " + taxable.ToString("N2"));
            sb.AppendLine();
            sb.AppendLine("── Progressive Tax Bands ──");

            double totalTax = 0;
            foreach (var b in bands)
            {
                string upper = b.UpperLimit > 0 ? b.UpperLimit.ToString("N0") : "∞";
                sb.AppendLine(string.Format("  Band {0}: {1,10:N2} × {2,6:P1} = {3,10:N2}   ({4})",
                    b.BandNumber, b.TaxableSlice, b.Rate, b.TaxOnBand, b.Description));
                totalTax = b.CumulativeTax;
            }

            sb.AppendLine("                          ─────────");
            sb.AppendLine("Tax Before Relief:        " + totalTax.ToString("N2"));
            sb.AppendLine();

            double totalRelief = PersonalRelief + InsuranceRelief + HousingLevyRelief + extraRelief;
            sb.AppendLine("── Relief ──");
            sb.AppendLine("  Personal Relief:       (" + PersonalRelief.ToString("N2") + ")");
            if (totalRelief > PersonalRelief + extraRelief) // insurance or housing levy relief present
            {
                sb.AppendLine("  Insurance Relief:      (" + InsuranceRelief.ToString("N2") + ")");
                sb.AppendLine("  Housing Levy Relief:   (" + HousingLevyRelief.ToString("N2") + ")");
            }
            if (extraRelief > 0)
                sb.AppendLine("  Other Relief:          (" + extraRelief.ToString("N2") + ")");
            sb.AppendLine("  Total Relief:          (" + totalRelief.ToString("N2") + ")");
            sb.AppendLine("                          ─────────");

            double finalPaye = Math.Max(totalTax - totalRelief, 0);
            sb.AppendLine("PAYE (Final):             " + finalPaye.ToString("N2"));
            sb.AppendLine();
            sb.AppendLine("Source: Kenya Finance Act 2025/2026 (hardcoded statutory engine)");

            return sb.ToString();
        }

        // ═══════════════════════════════════════════════════════════
        //  BUILD A FALLBACK RULESET (no DB needed)
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Creates a fully-populated StatutoryRuleSet from hardcoded defaults.
        /// Used when the database has no valid Active version.
        /// </summary>
        public static StatutoryRuleSet BuildFallbackRuleSet()
        {
            StatutoryRuleSet rs = new StatutoryRuleSet
            {
                VersionId = -1, // sentinel: indicates hardcoded fallback
                EffectivePeriod = DateTime.Now.Year + "/" + DateTime.Now.Month.ToString("D2"),
                Status = "Hardcoded",
                CreatedBy = "System",
                Notes = "Auto-generated from KenyanPayrollDefaults (hardcoded fallback)",

                NSSFTier1Ceiling = NSSF_Tier1Ceiling,
                NSSFTier2Ceiling = NSSF_Tier2Ceiling,
                NSSFEmployeeRate = NSSF_EmployeeRate,
                NSSFEmployerRate = NSSF_EmployerRate,

                SHIFRate = SHIF_Rate,
                HousingLevyRate = HousingLevy_Rate,
                HousingLevyEnabled = true,

                PersonalRelief = PersonalRelief,
                InsuranceRelief = InsuranceRelief,
                HousingLevyRelief = HousingLevyRelief,
                NonResidentRate = NonResidentRate,

                MinNetPayPercent = MinNetPayPercent,
                BonusMaxPercent = BonusMaxPercent,
                AdvanceMaxPercent = AdvanceMaxPercent,
                LoanRepayMaxPercent = LoanRepayMaxPercent
            };

            // Build tax band objects
            for (int i = 0; i < PAYE_BandRates.Length; i++)
            {
                rs.TaxBands.Add(new TaxBandRow
                {
                    Id = -(i + 1),
                    BandOrder = i + 1,
                    LowerLimit = PAYE_BandLower[i],
                    UpperLimit = PAYE_BandUpper[i],
                    Rate = PAYE_BandRates[i],
                    Description = PAYE_BandDescs[i],
                    Enabled = true
                });
            }

            return rs;
        }

        // ═══════════════════════════════════════════════════════════
        //  ENSURE ACTIVE VERSION EXISTS IN DB
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Checks if an Active statutory rule version exists. If not, creates one
        /// from hardcoded Kenyan defaults. Returns the version ID.
        /// </summary>
        public static int EnsureActiveVersion(SQLiteConnection conn, string period)
        {
            // Check if any Active version exists
            using (SQLiteCommand cmd = new SQLiteCommand(
                "SELECT Id FROM StatutoryRuleVersions WHERE Status='Active' ORDER BY EffectivePeriod DESC LIMIT 1", conn))
            {
                object val = cmd.ExecuteScalar();
                if (val != null && val != DBNull.Value)
                    return Convert.ToInt32(val);
            }

            // No active version — create one from hardcoded defaults
            string now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"INSERT INTO StatutoryRuleVersions (EffectivePeriod, Status, CreatedBy, CreatedAt, Notes)
                  VALUES(@p, 'Active', 'System', @now, 'Auto-created from KenyanPayrollDefaults (hardcoded statutory rates)')", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@p", period));
                cmd.Parameters.Add(new SQLiteParameter("@now", now));
                cmd.ExecuteNonQuery();
            }

            int verId;
            using (SQLiteCommand cmd = new SQLiteCommand("SELECT last_insert_rowid()", conn))
                verId = Convert.ToInt32(cmd.ExecuteScalar());

            // Seed all rules
            SeedRules(conn, verId);
            SeedTaxBands(conn, verId);

            // Audit log
            try
            {
                DatabaseHelper.LogAudit(conn, "StatutoryAutoRepair", "StatutoryRuleVersions", verId,
                    null, null, null, null, null, null,
                    "Auto-created Active version #" + verId + " from hardcoded Kenyan defaults. " +
                    "This ensures PAYE, NSSF, SHIF always calculate correctly.", "System");
            }
            catch { /* audit log failure should not block payroll */ }

            return verId;
        }

        /// <summary>
        /// Ensures the given version has tax bands. If empty, seeds from defaults.
        /// </summary>
        public static void EnsureTaxBandsExist(SQLiteConnection conn, int versionId)
        {
            int bandCount = 0;
            using (SQLiteCommand cmd = new SQLiteCommand(
                "SELECT COUNT(*) FROM StatutoryTaxBands WHERE VersionId=@vid AND Enabled=1", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@vid", versionId));
                bandCount = Convert.ToInt32(cmd.ExecuteScalar());
            }

            if (bandCount == 0)
            {
                SeedTaxBands(conn, versionId);

                try
                {
                    DatabaseHelper.LogAudit(conn, "TaxBandsAutoRepair", "StatutoryTaxBands", versionId,
                        null, null, null, null, null, null,
                        "Auto-seeded " + PAYE_BandRates.Length + " PAYE tax bands from Kenyan defaults for version #" + versionId, "System");
                }
                catch { }
            }
        }

        private static void SeedRules(SQLiteConnection conn, int verId)
        {
            InsRule(conn, verId, "NSSF", "Tier1Ceiling", NSSF_Tier1Ceiling, "Tier I pensionable earnings ceiling", 1);
            InsRule(conn, verId, "NSSF", "Tier2Ceiling", NSSF_Tier2Ceiling, "Tier I+II combined ceiling", 2);
            InsRule(conn, verId, "NSSF", "EmployeeRate", NSSF_EmployeeRate, "Employee contribution rate", 3);
            InsRule(conn, verId, "NSSF", "EmployerRate", NSSF_EmployerRate, "Employer contribution rate", 4);
            InsRule(conn, verId, "SHIF", "Rate", SHIF_Rate, "SHIF rate (% of gross)", 1);
            InsRule(conn, verId, "HousingLevy", "Rate", HousingLevy_Rate, "Housing Levy rate (1.5% of gross)", 1);
            InsRule(conn, verId, "HousingLevy", "Enabled", 1, "Enabled flag", 2);
            InsRule(conn, verId, "PAYE", "PersonalRelief", PersonalRelief, "Monthly personal relief (KES)", 10);
            InsRule(conn, verId, "PAYE", "InsuranceRelief", InsuranceRelief, "Monthly insurance relief (KES)", 12);
            InsRule(conn, verId, "PAYE", "HousingLevyRelief", HousingLevyRelief, "Monthly housing levy relief (KES)", 13);
            InsRule(conn, verId, "PAYE", "NonResidentRate", NonResidentRate, "Non-resident flat tax rate", 11);
            InsRule(conn, verId, "PayrollConfig", "MinNetPayPercent", MinNetPayPercent, "Min net pay % of gross", 1);
            InsRule(conn, verId, "PayrollConfig", "BonusMaxPercent", BonusMaxPercent, "Max bonus % of basic", 2);
            InsRule(conn, verId, "PayrollConfig", "AdvanceMaxPercent", AdvanceMaxPercent, "Max advance % of net", 3);
            InsRule(conn, verId, "PayrollConfig", "LoanRepayMaxPercent", LoanRepayMaxPercent, "Max loan repay % of net", 4);
        }

        private static void SeedTaxBands(SQLiteConnection conn, int verId)
        {
            for (int i = 0; i < PAYE_BandRates.Length; i++)
            {
                using (SQLiteCommand cmd = new SQLiteCommand(
                    @"INSERT INTO StatutoryTaxBands (VersionId, BandOrder, LowerLimit, UpperLimit, Rate, Description, Enabled)
                      VALUES(@v, @o, @lo, @up, @r, @d, 1)", conn))
                {
                    cmd.Parameters.AddWithValue("@v", verId);
                    cmd.Parameters.AddWithValue("@o", i + 1);
                    cmd.Parameters.AddWithValue("@lo", PAYE_BandLower[i]);
                    cmd.Parameters.AddWithValue("@up", PAYE_BandUpper[i] > 0 ? (object)PAYE_BandUpper[i] : DBNull.Value);
                    cmd.Parameters.AddWithValue("@r", PAYE_BandRates[i]);
                    cmd.Parameters.AddWithValue("@d", PAYE_BandDescs[i]);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        private static void InsRule(SQLiteConnection conn, int vid, string cat, string key, double val, string desc, int ord)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"INSERT INTO StatutoryRules (VersionId, Category, RuleKey, RuleValue, Description, DisplayOrder)
                  VALUES(@v, @c, @k, @val, @d, @o)", conn))
            {
                cmd.Parameters.AddWithValue("@v", vid);
                cmd.Parameters.AddWithValue("@c", cat);
                cmd.Parameters.AddWithValue("@k", key);
                cmd.Parameters.AddWithValue("@val", val);
                cmd.Parameters.AddWithValue("@d", desc);
                cmd.Parameters.AddWithValue("@o", ord);
                cmd.ExecuteNonQuery();
            }
        }
    }

    /// <summary>Result object for one PAYE tax band calculation.</summary>
    public class PAYEBandResult
    {
        public int BandNumber { get; set; }
        public string Description { get; set; }
        public double LowerLimit { get; set; }
        public double UpperLimit { get; set; }
        public double Rate { get; set; }
        public double TaxableSlice { get; set; }
        public double TaxOnBand { get; set; }
        public double CumulativeTax { get; set; }
    }

    // ════════════════════════════════════════════════════════════════════
    //  PAYROLL HEALTH CHECK — validation before generation
    // ════════════════════════════════════════════════════════════════════

    public class PayrollHealthCheckResult
    {
        public bool CanGenerate { get; set; }
        public List<string> Errors { get; set; }
        public List<string> Warnings { get; set; }
        public int ActiveEmployeeCount { get; set; }
        public int TaxBandCount { get; set; }
        public string RuleVersionInfo { get; set; }

        public PayrollHealthCheckResult()
        {
            CanGenerate = true;
            Errors = new List<string>();
            Warnings = new List<string>();
        }

        public bool HasIssues { get { return Errors.Count > 0 || Warnings.Count > 0; } }
    }

    public static class PayrollHealthCheck
    {
        /// <summary>
        /// Validates all prerequisites before payroll generation.
        /// Returns human-readable error/warning messages.
        /// </summary>
        public static PayrollHealthCheckResult Validate(SQLiteConnection conn, int year, int month)
        {
            PayrollHealthCheckResult result = new PayrollHealthCheckResult();

            // 1. Check active employees exist
            using (SQLiteCommand cmd = new SQLiteCommand(
                "SELECT COUNT(*) FROM Employees WHERE EmployeeStatus='Active'", conn))
            {
                result.ActiveEmployeeCount = Convert.ToInt32(cmd.ExecuteScalar());
            }
            if (result.ActiveEmployeeCount == 0)
            {
                result.Errors.Add("No active employees found. Cannot generate payroll.");
                result.CanGenerate = false;
            }

            // 2. Check employees have basic salary > 0
            int zeroSalary = 0;
            using (SQLiteCommand cmd = new SQLiteCommand(
                "SELECT COUNT(*) FROM Employees WHERE EmployeeStatus='Active' AND BasicSalary <= 0", conn))
            {
                zeroSalary = Convert.ToInt32(cmd.ExecuteScalar());
            }
            if (zeroSalary > 0)
                result.Warnings.Add(zeroSalary + " employee(s) have zero or negative basic salary.");

            // 3. Check statutory rule version exists
            try
            {
                StatutoryRuleSet ruleSet = StatutoryRulesEngine.LoadForPeriod(conn, year, month);
                result.TaxBandCount = ruleSet.TaxBands.Count;
                result.RuleVersionInfo = "Version #" + ruleSet.VersionId +
                    " (" + ruleSet.EffectivePeriod + ", " + ruleSet.Status + ")";

                // 4. Check tax bands
                int enabledBands = 0;
                foreach (var b in ruleSet.TaxBands)
                    if (b.Enabled) enabledBands++;

                if (enabledBands == 0)
                {
                    result.Errors.Add("No enabled PAYE tax bands found. PAYE will be 0 for all employees.\n" +
                        "The system will auto-repair by seeding default Kenya 2025/2026 bands.");
                    // Auto-repair
                    KenyanPayrollDefaults.EnsureTaxBandsExist(conn, ruleSet.VersionId);
                    result.Warnings.Add("Tax bands were auto-repaired from Kenyan defaults.");
                }

                // 5. Validate rates
                var warnings = StatutoryRulesEngine.Validate(ruleSet);
                foreach (string w in warnings)
                    result.Warnings.Add("Statutory rule warning: " + w);

                // 6. Check personal relief
                if (ruleSet.PersonalRelief <= 0)
                    result.Warnings.Add("Personal relief is 0. This is unusual — standard Kenya relief is KES 2,400/month.");

                // 7. Check NSSF rates
                if (ruleSet.NSSFEmployeeRate <= 0)
                    result.Warnings.Add("NSSF employee rate is 0. Standard rate is 6%.");

                // 8. Check SHIF rate
                if (ruleSet.SHIFRate <= 0)
                    result.Warnings.Add("SHIF rate is 0. Standard rate is 2.75%.");
            }
            catch (Exception ex)
            {
                result.Errors.Add("Cannot load statutory rules: " + ex.Message +
                    "\nThe system will auto-create rules from Kenyan defaults.");
                // Auto-repair
                try
                {
                    KenyanPayrollDefaults.EnsureActiveVersion(conn, year + "/" + month.ToString("D2"));
                    result.Warnings.Add("Statutory rules were auto-created from Kenyan defaults.");
                }
                catch (Exception repairEx)
                {
                    result.Errors.Add("Auto-repair failed: " + repairEx.Message);
                    result.CanGenerate = false;
                }
            }

            // 9. Check employees have KRA PIN
            int missingPin = 0;
            using (SQLiteCommand cmd = new SQLiteCommand(
                "SELECT COUNT(*) FROM Employees WHERE EmployeeStatus='Active' AND (PinNo IS NULL OR PinNo='')", conn))
            {
                missingPin = Convert.ToInt32(cmd.ExecuteScalar());
            }
            if (missingPin > 0)
                result.Warnings.Add(missingPin + " employee(s) have no KRA PIN. Tax returns may be incomplete.");

            return result;
        }
    }
}

