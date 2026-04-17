using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;

namespace payroll
{
    // ════════════════════════════════════════════════════════════════════
    //  PAYROLL COMPONENT ENGINE — unified calculation framework for all
    //  earnings and deductions.  Every payroll category is treated as a
    //  typed, configurable payroll component with flexible calc rules.
    // ════════════════════════════════════════════════════════════════════

    /// <summary>Calculation mode for a payroll component.</summary>
    public static class CalcModes
    {
        public const string Fixed      = "Fixed";
        public const string Percentage = "Percentage";
        public const string Hybrid     = "Hybrid";       // fixed + percentage
        public const string TierBand   = "TierBand";     // tiered by salary/grade/dept
        public const string GlobalRule = "GlobalRule";    // single rule for all
    }

    /// <summary>What the percentage/tier derives from.</summary>
    public static class BaseSources
    {
        public const string BasicSalary  = "Basic";
        public const string GrossPay     = "Gross";
        public const string TaxablePay   = "Taxable";
        public const string HourlyRate   = "HourlyRate";
        public const string DaysWorked   = "DaysWorked";
        public const string OvertimeHrs  = "OvertimeHours";
        public const string Custom       = "Custom";
    }

    /// <summary>System component codes (protected, read-only templates).</summary>
    public static class SysComponents
    {
        // Earnings
        public const string BasicSalary     = "BASIC";
        public const string HouseAllow      = "HOUSE_ALLOW";
        public const string MedAllow        = "MED_ALLOW";
        public const string TransportAllow  = "TRANSPORT_ALLOW";
        public const string Overtime        = "OVERTIME";
        public const string LeaveAllow      = "LEAVE_ALLOW";
        public const string OtherAllow      = "OTHER_ALLOW";

        // Deductions (non-statutory)
        public const string Loan            = "LOAN";
        public const string Advance         = "ADVANCE";
        public const string Union           = "UNION";
        public const string ElecWater       = "ELEC_WATER";
        public const string OtherDed        = "OTHER_DED";

        // Statutory (handled by StatutoryRulesEngine but tracked here)
        public const string NSSF            = "NSSF";
        public const string SHIF            = "SHIF";
        public const string PAYE            = "PAYE";
        public const string HousingLevy     = "HOUSING_LEVY";
    }

    /// <summary>Identifies which resolution layer provided the final value.</summary>
    public static class ResolutionSources
    {
        public const string EmployeePackage  = "Employee Package";
        public const string GroupRule         = "Group Rule";
        public const string CategoryDefault  = "Category Default";
        public const string ZeroExplained    = "Zero (explained)";
    }

    /// <summary>Represents one resolved payroll component with its computed amount.</summary>
    public class ResolvedComponent
    {
        public int    CategoryId   { get; set; }
        public string Code         { get; set; }
        public string Name         { get; set; }
        public string CategoryType { get; set; } // Allowance, Deduction, Bonus, PersonalRelief
        public string CalcMode     { get; set; }
        public string BaseSource   { get; set; }
        public double Amount       { get; set; }
        public bool   IsSystem     { get; set; }
        public string SourceTable  { get; set; }
        public int?   SourceId     { get; set; }
        public string FormulaExplanation { get; set; } // human-readable calc trace
        public string ResolutionSource   { get; set; } // which layer: Employee Package, Group Rule, Category Default
        public string ZeroReason         { get; set; } // if zero, why — for debugging
    }

    /// <summary>
    /// Context passed to the engine for a single employee calculation.
    /// </summary>
    public class PayrollContext
    {
        public int    EmployeeId   { get; set; }
        public double BasicSalary  { get; set; }
        public double GrossPay     { get; set; } // set after earnings calc
        public double TaxablePay   { get; set; } // set after statutory
        public double HourlyRate   { get; set; }
        public double DaysWorked   { get; set; }
        public double OvertimeHours { get; set; }
        public bool   IsResident   { get; set; }
        public int?   DepartmentId { get; set; }
        public int?   PositionId   { get; set; }
        public string EmploymentType { get; set; }
        public int?   GroupId      { get; set; } // payroll group for group-level overrides
    }

    /// <summary>Complete result of engine calculation for one employee.</summary>
    public class PayrollResult
    {
        public double Basic       { get; set; }
        public double Overtime    { get; set; }
        public double HouseAllow  { get; set; }
        public double LeaveAllow  { get; set; }
        public double MedAllow    { get; set; }
        public double OtherAllow  { get; set; }
        public double Bonus       { get; set; }
        public double Gross       { get; set; }

        // Statutory
        public double NSSF        { get; set; }
        public double PAYE        { get; set; }
        public double SHIF        { get; set; }
        public double HousingLevy { get; set; }

        // Voluntary deductions
        public double Advance     { get; set; }
        public double ElecWater   { get; set; }
        public double Loan        { get; set; }
        public double StaffUnion  { get; set; }
        public double OtherDed    { get; set; }

        public double TotalDed    { get; set; }
        public double NetSalary   { get; set; }
        public double EmployerNSSF { get; set; }
        public double EmployerCost { get; set; }

        public List<ResolvedComponent> EarningsBreakdown  { get; set; }
        public List<ResolvedComponent> DeductionBreakdown { get; set; }

        public PayrollResult()
        {
            EarningsBreakdown  = new List<ResolvedComponent>();
            DeductionBreakdown = new List<ResolvedComponent>();
        }
    }

    // ════════════════════════════════════════════════════════════════════
    //  THE ENGINE
    // ════════════════════════════════════════════════════════════════════

    public static class PayrollComponentEngine
    {
        /// <summary>
        /// Calculates a single component amount given the context and rule parameters.
        /// </summary>
        public static double Calculate(
            string calcMode, double fixedAmount, double percentage, string baseSource,
            PayrollContext ctx, int categoryId, SQLiteConnection conn)
        {
            double baseValue = ResolveBase(baseSource, ctx);

            switch (calcMode)
            {
                case CalcModes.Fixed:
                    return Math.Round(fixedAmount, 2);

                case CalcModes.Percentage:
                    return Math.Round(baseValue * percentage / 100.0, 2);

                case CalcModes.Hybrid:
                    return Math.Round(fixedAmount + (baseValue * percentage / 100.0), 2);

                case CalcModes.TierBand:
                    return ResolveTier(conn, categoryId, ctx);

                case CalcModes.GlobalRule:
                    // Global rules apply a single percentage or fixed value
                    if (percentage > 0)
                        return Math.Round(baseValue * percentage / 100.0, 2);
                    return Math.Round(fixedAmount, 2);

                default:
                    return Math.Round(fixedAmount, 2);
            }
        }

        /// <summary>Resolves the base value depending on source type.</summary>
        public static double ResolveBase(string baseSource, PayrollContext ctx)
        {
            switch (baseSource)
            {
                case BaseSources.BasicSalary: return ctx.BasicSalary;
                case BaseSources.GrossPay:    return ctx.GrossPay;
                case BaseSources.TaxablePay:  return ctx.TaxablePay;
                case BaseSources.HourlyRate:  return ctx.HourlyRate;
                case BaseSources.DaysWorked:  return ctx.DaysWorked;
                case BaseSources.OvertimeHrs: return ctx.OvertimeHours;
                default:                      return ctx.BasicSalary;
            }
        }

        /// <summary>Resolves a tier-based amount by checking PayrollComponentTiers.</summary>
        public static double ResolveTier(SQLiteConnection conn, int categoryId, PayrollContext ctx)
        {
            DataTable tiers;
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"SELECT TierType, TierKey, RangeMin, RangeMax, FixedAmount, Percentage, BaseSource
                  FROM PayrollComponentTiers
                  WHERE CategoryId = @cid
                  ORDER BY DisplayOrder, RangeMin", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@cid", categoryId));
                using (SQLiteDataAdapter da = new SQLiteDataAdapter(cmd))
                { tiers = new DataTable(); da.Fill(tiers); }
            }

            foreach (DataRow tier in tiers.Rows)
            {
                string tierType = tier["TierType"].ToString();
                string tierKey  = tier["TierKey"] != DBNull.Value ? tier["TierKey"].ToString() : "";
                double rangeMin = Convert.ToDouble(tier["RangeMin"]);
                double rangeMax = tier["RangeMax"] != DBNull.Value ? Convert.ToDouble(tier["RangeMax"]) : double.MaxValue;
                double fixedAmt = Convert.ToDouble(tier["FixedAmount"]);
                double pct      = Convert.ToDouble(tier["Percentage"]);
                string baseSrc  = tier["BaseSource"] != DBNull.Value ? tier["BaseSource"].ToString() : BaseSources.BasicSalary;

                bool matches = false;
                switch (tierType)
                {
                    case "SalaryRange":
                        matches = ctx.BasicSalary >= rangeMin && ctx.BasicSalary < rangeMax;
                        break;
                    case "Department":
                        matches = ctx.DepartmentId.HasValue &&
                                  tierKey == ctx.DepartmentId.Value.ToString();
                        break;
                    case "JobGrade":
                    case "EmployeeCategory":
                        matches = ctx.PositionId != null && tierKey == ctx.PositionId.ToString();
                        break;
                    default:
                        matches = ctx.BasicSalary >= rangeMin && ctx.BasicSalary < rangeMax;
                        break;
                }

                if (matches)
                {
                    double baseVal = ResolveBase(baseSrc, ctx);
                    if (pct > 0)
                        return Math.Round(fixedAmt + (baseVal * pct / 100.0), 2);
                    return Math.Round(fixedAmt, 2);
                }
            }

            return 0; // no matching tier
        }

        /// <summary>
        /// Loads all active components for an employee, resolving with 4-level priority:
        ///   1. Employee package override (EmployeeCategories)
        ///   2. Payroll group rule (PayrollGroupRules)
        ///   3. Category system default (PayrollCategories)
        /// Returns separate earnings and deduction lists with calculated amounts.
        /// Zero-value components are included with explanation (never silently dropped).
        /// </summary>
        public static void LoadEmployeeComponents(
            SQLiteConnection conn, PayrollContext ctx,
            out List<ResolvedComponent> earnings,
            out List<ResolvedComponent> deductions)
        {
            earnings   = new List<ResolvedComponent>();
            deductions = new List<ResolvedComponent>();

            // ── Load group rules for this employee (if assigned to a group) ──
            Dictionary<int, DataRow> groupRules = new Dictionary<int, DataRow>();
            if (ctx.GroupId.HasValue && ctx.GroupId.Value > 0)
            {
                DataTable grDt;
                using (SQLiteCommand grCmd = new SQLiteCommand(
                    @"SELECT CategoryId, CalcMode, FixedAmount, Percentage, BaseSource
                      FROM PayrollGroupRules
                      WHERE GroupId = @gid AND Active = 1", conn))
                {
                    grCmd.Parameters.Add(new SQLiteParameter("@gid", ctx.GroupId.Value));
                    using (SQLiteDataAdapter da = new SQLiteDataAdapter(grCmd))
                    { grDt = new DataTable(); da.Fill(grDt); }
                }
                foreach (DataRow gr in grDt.Rows)
                {
                    int catId = Convert.ToInt32(gr["CategoryId"]);
                    groupRules[catId] = gr;
                }
            }

            DataTable components;
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"SELECT pc.Id AS CategoryId, pc.Code, pc.Name, pc.CategoryType,
                         pc.CalcMode, pc.Percentage, pc.BaseSource,
                         pc.PresumedValue, pc.IsSystem, pc.DisplayOrder,
                         ec.Id AS EcId, ec.Amount AS EcAmount,
                         ec.CalcMode AS EcCalcMode, ec.Percentage AS EcPercentage,
                         ec.IsActive AS EcActive
                  FROM PayrollCategories pc
                  LEFT JOIN EmployeeCategories ec ON ec.CategoryId = pc.Id AND ec.EmployeeId = @eid
                  WHERE pc.Discontinued = 0
                    AND (ec.Id IS NOT NULL OR pc.SelectedByDefault = 1)
                    AND (ec.IsActive IS NULL OR ec.IsActive = 1)
                  ORDER BY pc.DisplayOrder, pc.CategoryType, pc.Name", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@eid", ctx.EmployeeId));
                using (SQLiteDataAdapter da = new SQLiteDataAdapter(cmd))
                { components = new DataTable(); da.Fill(components); }
            }

            foreach (DataRow row in components.Rows)
            {
                int catId      = Convert.ToInt32(row["CategoryId"]);
                string code    = row["Code"] != DBNull.Value ? row["Code"].ToString() : "";
                string name    = row["Name"].ToString();
                string catType = row["CategoryType"].ToString();
                bool isSystem  = row["IsSystem"] != DBNull.Value && Convert.ToInt32(row["IsSystem"]) == 1;

                // Skip statutory components — handled separately by StatutoryRulesEngine
                if (code == SysComponents.NSSF || code == SysComponents.SHIF ||
                    code == SysComponents.PAYE || code == SysComponents.HousingLevy)
                    continue;

                // Skip Advance/Loan categories — handled by dedicated tracked tables
                if (code == SysComponents.Advance || code == SysComponents.Loan)
                    continue;

                // ═══════════════════════════════════════════════════
                //  4-LEVEL RESOLUTION: Employee → Group → Category
                // ═══════════════════════════════════════════════════
                string calcMode;
                double fixedAmt;
                double pct;
                string baseSrc;
                string resolutionSource;
                string sourceTable;
                int? sourceId;

                bool hasOverride = row["EcId"] != DBNull.Value;
                string ecCalcMode = row["EcCalcMode"] != DBNull.Value ? row["EcCalcMode"].ToString() : "";
                bool hasGroupRule = groupRules.ContainsKey(catId);

                // PRIORITY 1: Employee package override
                if (hasOverride && !string.IsNullOrEmpty(ecCalcMode))
                {
                    calcMode = ecCalcMode;
                    fixedAmt = row["EcAmount"] != DBNull.Value ? Convert.ToDouble(row["EcAmount"]) : 0;
                    pct      = row["EcPercentage"] != DBNull.Value ? Convert.ToDouble(row["EcPercentage"]) : 0;
                    baseSrc  = row["BaseSource"] != DBNull.Value ? row["BaseSource"].ToString() : BaseSources.BasicSalary;
                    resolutionSource = ResolutionSources.EmployeePackage;
                    sourceTable = "EmployeeCategories";
                    sourceId = Convert.ToInt32(row["EcId"]);
                }
                else if (hasOverride)
                {
                    // Employee override with just an amount (legacy behavior)
                    calcMode = CalcModes.Fixed;
                    fixedAmt = row["EcAmount"] != DBNull.Value ? Convert.ToDouble(row["EcAmount"]) : 0;
                    pct      = 0;
                    baseSrc  = BaseSources.BasicSalary;
                    resolutionSource = ResolutionSources.EmployeePackage;
                    sourceTable = "EmployeeCategories";
                    sourceId = Convert.ToInt32(row["EcId"]);
                }
                // PRIORITY 2: Payroll group rule
                else if (hasGroupRule)
                {
                    DataRow gr = groupRules[catId];
                    calcMode = gr["CalcMode"].ToString();
                    fixedAmt = Convert.ToDouble(gr["FixedAmount"]);
                    pct      = Convert.ToDouble(gr["Percentage"]);
                    baseSrc  = gr["BaseSource"] != DBNull.Value ? gr["BaseSource"].ToString() : BaseSources.BasicSalary;
                    resolutionSource = ResolutionSources.GroupRule;
                    sourceTable = "PayrollGroupRules";
                    sourceId = null;
                }
                // PRIORITY 3: Category system default
                else
                {
                    calcMode = row["CalcMode"] != DBNull.Value ? row["CalcMode"].ToString() : CalcModes.Fixed;
                    fixedAmt = Convert.ToDouble(row["PresumedValue"]);
                    pct      = row["Percentage"] != DBNull.Value ? Convert.ToDouble(row["Percentage"]) : 0;
                    baseSrc  = row["BaseSource"] != DBNull.Value ? row["BaseSource"].ToString() : BaseSources.BasicSalary;
                    resolutionSource = ResolutionSources.CategoryDefault;
                    sourceTable = "PayrollCategories";
                    sourceId = catId;
                }

                if (string.IsNullOrEmpty(calcMode)) calcMode = CalcModes.Fixed;
                if (string.IsNullOrEmpty(baseSrc))   baseSrc = BaseSources.BasicSalary;

                double amount = Calculate(calcMode, fixedAmt, pct, baseSrc, ctx, catId, conn);

                // Build formula explanation with source attribution
                string formula = BuildFormula(calcMode, fixedAmt, pct, baseSrc, amount);
                formula = "Source: " + resolutionSource + " | " + formula;

                // Determine zero reason if applicable (never silently skip)
                string zeroReason = null;
                if (amount == 0)
                {
                    if (calcMode == CalcModes.Fixed && fixedAmt == 0)
                        zeroReason = "Fixed amount is 0 (from " + resolutionSource + ")";
                    else if (calcMode == CalcModes.Percentage && pct == 0)
                        zeroReason = "Percentage is 0% (from " + resolutionSource + ")";
                    else if (calcMode == CalcModes.TierBand)
                        zeroReason = "No matching tier/band for this employee";
                    else
                        zeroReason = "Calculated to 0 (base value may be 0)";
                }

                ResolvedComponent rc = new ResolvedComponent
                {
                    CategoryId = catId,
                    Code       = code,
                    Name       = name,
                    CategoryType = catType,
                    CalcMode   = calcMode,
                    BaseSource = baseSrc,
                    Amount     = amount,
                    IsSystem   = isSystem,
                    SourceTable = sourceTable,
                    SourceId   = sourceId,
                    FormulaExplanation = formula,
                    ResolutionSource   = resolutionSource,
                    ZeroReason         = zeroReason
                };

                if (catType == "Allowance" || catType == "Bonus" || catType == "Earning")
                    earnings.Add(rc);
                else if (catType == "Deduction")
                    deductions.Add(rc);
                else if (catType == "PersonalRelief")
                    earnings.Add(rc); // treat as negative-deduction / relief
            }
        }

        /// <summary>
        /// Builds a human-readable formula explanation for UI preview.
        /// </summary>
        public static string BuildFormula(string calcMode, double fixedAmt, double pct, string baseSrc, double result)
        {
            switch (calcMode)
            {
                case CalcModes.Fixed:
                    return "Fixed: " + fixedAmt.ToString("N2");
                case CalcModes.Percentage:
                    return pct.ToString("0.##") + "% of " + baseSrc + " = " + result.ToString("N2");
                case CalcModes.Hybrid:
                    return fixedAmt.ToString("N2") + " + " + pct.ToString("0.##") + "% of " + baseSrc + " = " + result.ToString("N2");
                case CalcModes.TierBand:
                    return "Tier/Band → " + result.ToString("N2");
                case CalcModes.GlobalRule:
                    if (pct > 0) return "Global: " + pct.ToString("0.##") + "% of " + baseSrc + " = " + result.ToString("N2");
                    return "Global: " + fixedAmt.ToString("N2");
                default:
                    return result.ToString("N2");
            }
        }

        /// <summary>
        /// Full payroll calculation for one employee using the unified engine.
        /// Merges category components, adjustment ledger, advances, loans, bonuses,
        /// and statutory deductions into a complete PayrollResult.
        /// </summary>
        public static PayrollResult CalculateEmployee(
            SQLiteConnection conn, PayrollContext ctx,
            StatutoryRuleSet ruleSet, int year, int month, long runId)
        {
            PayrollResult result = new PayrollResult();
            result.Basic = ctx.BasicSalary;

            // ═══════════════════════════════════════
            //  STEP A — Resolve all category components
            // ═══════════════════════════════════════
            List<ResolvedComponent> catEarnings, catDeductions;
            LoadEmployeeComponents(conn, ctx, out catEarnings, out catDeductions);

            double houseAllow = 0, leaveAllow = 0, medAllow = 0, otherAllow = 0;
            double catBonusTotal = 0, extraRelief = 0;

            foreach (ResolvedComponent rc in catEarnings)
            {
                result.EarningsBreakdown.Add(rc);

                // Skip zero-value components for summing but keep in breakdown
                if (rc.Amount == 0) continue;

                // Match by Code first, then fall back to legacy Name matching
                bool matched = false;
                switch (rc.Code)
                {
                    case SysComponents.HouseAllow:     houseAllow += rc.Amount; matched = true; break;
                    case SysComponents.LeaveAllow:     leaveAllow += rc.Amount; matched = true; break;
                    case SysComponents.MedAllow:       medAllow   += rc.Amount; matched = true; break;
                    case SysComponents.TransportAllow: otherAllow += rc.Amount; matched = true; break;
                    case SysComponents.Overtime:       result.Overtime += rc.Amount; matched = true; break;
                }

                if (!matched)
                {
                    // Legacy name-based matching for un-coded categories
                    if (string.IsNullOrEmpty(rc.Code))
                    {
                        if (rc.Name == "House allow")       { houseAllow += rc.Amount; matched = true; }
                        else if (rc.Name == "Leave allow")  { leaveAllow += rc.Amount; matched = true; }
                        else if (rc.Name == "Med allow")    { medAllow   += rc.Amount; matched = true; }
                    }

                    if (!matched)
                    {
                        if (rc.CategoryType == "Bonus")              catBonusTotal += rc.Amount;
                        else if (rc.CategoryType == "PersonalRelief") extraRelief += rc.Amount;
                        else if (rc.CategoryType == "Allowance")     otherAllow += rc.Amount;
                    }
                }
            }

            double catElecWater = 0, catStaffUnion = 0, catOtherDed = 0;

            foreach (ResolvedComponent rc in catDeductions)
            {
                result.DeductionBreakdown.Add(rc);

                // Skip zero-value components for summing but keep in breakdown
                if (rc.Amount == 0) continue;

                switch (rc.Code)
                {
                    case SysComponents.ElecWater:
                        if (ctx.IsResident) catElecWater += rc.Amount;
                        break;
                    case SysComponents.Union:
                        catStaffUnion += rc.Amount;
                        break;
                    default:
                        if (rc.Name == "Electricity & Water" && ctx.IsResident)
                            catElecWater += rc.Amount;
                        else if (rc.Name == "Staff union")
                            catStaffUnion += rc.Amount;
                        else
                            catOtherDed += rc.Amount;
                        break;
                }
            }

            // ═══════════════════════════════════════
            //  STEP B — Merge adjustment ledger entries
            // ═══════════════════════════════════════
            string currentPeriod = year + "/" + month.ToString("D2");
            double ledgerBonusTotal = 0, ledgerAllowTotal = 0, ledgerDedTotal = 0;
            double ledgerLoanInstall = 0, ledgerAdvanceInstall = 0;

            DataTable adjustments;
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"SELECT Id, AdjustmentType, Category, Amount, CalculationMode, RemainingBalance
                  FROM EmployeePayrollAdjustments
                  WHERE EmployeeId=@eid AND Active=1
                    AND StartPeriod <= @period
                    AND (EndPeriod IS NULL OR EndPeriod >= @period)", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@eid", ctx.EmployeeId));
                cmd.Parameters.Add(new SQLiteParameter("@period", currentPeriod));
                using (SQLiteDataAdapter da = new SQLiteDataAdapter(cmd))
                { adjustments = new DataTable(); da.Fill(adjustments); }
            }

            foreach (DataRow adj in adjustments.Rows)
            {
                int adjId = Convert.ToInt32(adj["Id"]);
                string adjCat = adj["Category"].ToString();
                double adjAmt = Convert.ToDouble(adj["Amount"]);
                string adjCalc = adj["CalculationMode"].ToString();

                double effective = adjAmt;
                if (adjCalc == "Percentage")
                    effective = Math.Round(ctx.BasicSalary * adjAmt / 100.0, 2);

                switch (adjCat)
                {
                    case "Bonus":     ledgerBonusTotal += effective; break;
                    case "Allowance": ledgerAllowTotal += effective; break;
                    case "Deduction": ledgerDedTotal   += effective; break;
                    case "Loan":
                    case "Advance":
                        double bal = adj["RemainingBalance"] != DBNull.Value
                            ? Convert.ToDouble(adj["RemainingBalance"]) : 0;
                        if (bal <= 0)
                        {
                            ExecParam(conn, "UPDATE EmployeePayrollAdjustments SET Active=0 WHERE Id=@id",
                                new SQLiteParameter("@id", adjId));
                            continue;
                        }
                        double installment = Math.Min(effective, bal);
                        double newBal = bal - installment;
                        if (adjCat == "Loan") ledgerLoanInstall += installment;
                        else                  ledgerAdvanceInstall += installment;

                        ExecParam(conn,
                            @"UPDATE EmployeePayrollAdjustments SET
                              RemainingBalance=@bal, Active=CASE WHEN @bal<=0 THEN 0 ELSE Active END
                              WHERE Id=@id",
                            new SQLiteParameter("@bal", newBal),
                            new SQLiteParameter("@id", adjId));
                        break;
                }

                // Log
                ExecParam(conn,
                    @"INSERT INTO PayrollAdjustmentLog
                      (PayrollRunId, EmployeeId, AdjustmentType, SourceTable, SourceId, Amount, AppliedAt, Notes)
                      VALUES(@rid, @eid, @atype, 'EmployeePayrollAdjustments', @sid, @amt, @ts, @notes)",
                    new SQLiteParameter("@rid", runId),
                    new SQLiteParameter("@eid", ctx.EmployeeId),
                    new SQLiteParameter("@atype", "Ledger_" + adjCat),
                    new SQLiteParameter("@sid", adjId),
                    new SQLiteParameter("@amt", effective),
                    new SQLiteParameter("@ts", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")),
                    new SQLiteParameter("@notes", "Ledger " + adjCat));
            }

            // ═══════════════════════════════════════
            //  STEP C — Legacy Bonuses table
            // ═══════════════════════════════════════
            double bonusTotal = catBonusTotal + ledgerBonusTotal;
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"SELECT Id, Amount FROM Bonuses
                  WHERE EmployeeId=@eid AND Year=@yr AND Month=@mo AND Approved=1", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@eid", ctx.EmployeeId));
                cmd.Parameters.Add(new SQLiteParameter("@yr", year));
                cmd.Parameters.Add(new SQLiteParameter("@mo", month));
                using (SQLiteDataReader rdr = cmd.ExecuteReader())
                {
                    while (rdr.Read())
                    {
                        double bAmt = Convert.ToDouble(rdr["Amount"]);
                        bonusTotal += bAmt;
                        ExecParam(conn,
                            @"INSERT INTO PayrollAdjustmentLog (PayrollRunId, EmployeeId, AdjustmentType, SourceTable, SourceId, Amount, AppliedAt, Notes)
                              VALUES(@rid, @eid, 'BonusApplied', 'Bonuses', @sid, @amt, @ts, 'Bonus applied')",
                            new SQLiteParameter("@rid", runId),
                            new SQLiteParameter("@eid", ctx.EmployeeId),
                            new SQLiteParameter("@sid", Convert.ToInt32(rdr["Id"])),
                            new SQLiteParameter("@amt", bAmt),
                            new SQLiteParameter("@ts", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")));
                    }
                }
            }

            // ═══════════════════════════════════════
            //  STEP D — Compute Gross
            // ═══════════════════════════════════════
            result.HouseAllow = houseAllow;
            result.LeaveAllow = leaveAllow;
            result.MedAllow   = medAllow;
            result.OtherAllow = otherAllow + ledgerAllowTotal;
            result.Bonus      = bonusTotal;
            result.Gross      = ctx.BasicSalary + result.Overtime + houseAllow + leaveAllow +
                                medAllow + result.OtherAllow + bonusTotal;

            // Update context so percentage-of-gross deductions can resolve
            ctx.GrossPay = result.Gross;

            // ═══════════════════════════════════════
            //  STEP E — Statutory Deductions
            // ═══════════════════════════════════════
            result.NSSF        = ruleSet.CalcNSSF(result.Gross);
            result.SHIF        = ruleSet.CalcSHIF(result.Gross);
            result.HousingLevy = ruleSet.CalcHousingLevy(result.Gross);
            result.EmployerNSSF = ruleSet.CalcNSSFEmployer(result.Gross);

            ctx.TaxablePay = result.Gross - result.NSSF;
            result.PAYE = ruleSet.CalcPAYE(result.Gross, result.NSSF, extraRelief);

            // ═══════════════════════════════════════
            //  STEP F — Advances (from tracked Advances table)
            // ═══════════════════════════════════════
            double advance = ledgerAdvanceInstall;
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"SELECT Id, MonthlyDeduction, BalanceRemaining FROM Advances
                  WHERE EmployeeId=@eid AND Status='Active' AND BalanceRemaining > 0", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@eid", ctx.EmployeeId));
                using (SQLiteDataReader rdr = cmd.ExecuteReader())
                {
                    while (rdr.Read())
                    {
                        int advId = Convert.ToInt32(rdr["Id"]);
                        double ded = Math.Min(Convert.ToDouble(rdr["MonthlyDeduction"]),
                                              Convert.ToDouble(rdr["BalanceRemaining"]));
                        advance += ded;
                        double newBal = Convert.ToDouble(rdr["BalanceRemaining"]) - ded;

                        ExecParam(conn, "UPDATE Advances SET BalanceRemaining=@bal, Status=CASE WHEN @bal<=0 THEN 'Repaid' ELSE Status END WHERE Id=@id",
                            new SQLiteParameter("@bal", newBal), new SQLiteParameter("@id", advId));
                        ExecParam(conn, @"INSERT INTO AdvancePayments (AdvanceId, PayrollRunId, Amount, BalanceAfter, PaymentDate, PaymentType)
                                          VALUES(@aid, @rid, @amt, @bal, @dt, 'Scheduled')",
                            new SQLiteParameter("@aid", advId), new SQLiteParameter("@rid", runId),
                            new SQLiteParameter("@amt", ded), new SQLiteParameter("@bal", newBal),
                            new SQLiteParameter("@dt", DateTime.Now.ToString("yyyy-MM-dd")));
                        ExecParam(conn, @"INSERT INTO PayrollAdjustmentLog (PayrollRunId, EmployeeId, AdjustmentType, SourceTable, SourceId, Amount, AppliedAt, Notes)
                                          VALUES(@rid, @eid, 'AdvanceDeduction', 'Advances', @sid, @amt, @ts, @notes)",
                            new SQLiteParameter("@rid", runId), new SQLiteParameter("@eid", ctx.EmployeeId),
                            new SQLiteParameter("@sid", advId), new SQLiteParameter("@amt", ded),
                            new SQLiteParameter("@ts", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")),
                            new SQLiteParameter("@notes", "Balance: " + newBal.ToString("N2")));
                    }
                }
            }

            // ═══════════════════════════════════════
            //  STEP G — Loans (from tracked Loans table)
            // ═══════════════════════════════════════
            double loan = ledgerLoanInstall;
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"SELECT Id, MonthlyInstallment, BalanceRemaining FROM Loans
                  WHERE EmployeeId=@eid AND Status='Active' AND Suspended=0 AND BalanceRemaining > 0", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@eid", ctx.EmployeeId));
                using (SQLiteDataReader rdr = cmd.ExecuteReader())
                {
                    while (rdr.Read())
                    {
                        int loanId = Convert.ToInt32(rdr["Id"]);
                        double installment = Math.Min(Convert.ToDouble(rdr["MonthlyInstallment"]),
                                                      Convert.ToDouble(rdr["BalanceRemaining"]));
                        loan += installment;
                        double newBal = Convert.ToDouble(rdr["BalanceRemaining"]) - installment;

                        ExecParam(conn, "UPDATE Loans SET BalanceRemaining=@bal, Status=CASE WHEN @bal<=0 THEN 'Repaid' ELSE Status END WHERE Id=@id",
                            new SQLiteParameter("@bal", newBal), new SQLiteParameter("@id", loanId));
                        ExecParam(conn, @"INSERT INTO LoanPayments (LoanId, PayrollRunId, Amount, BalanceAfter, PaymentDate, PaymentType)
                                          VALUES(@lid, @rid, @amt, @bal, @dt, 'Scheduled')",
                            new SQLiteParameter("@lid", loanId), new SQLiteParameter("@rid", runId),
                            new SQLiteParameter("@amt", installment), new SQLiteParameter("@bal", newBal),
                            new SQLiteParameter("@dt", DateTime.Now.ToString("yyyy-MM-dd")));
                        ExecParam(conn, @"INSERT INTO PayrollAdjustmentLog (PayrollRunId, EmployeeId, AdjustmentType, SourceTable, SourceId, Amount, AppliedAt, Notes)
                                          VALUES(@rid, @eid, 'LoanDeduction', 'Loans', @sid, @amt, @ts, @notes)",
                            new SQLiteParameter("@rid", runId), new SQLiteParameter("@eid", ctx.EmployeeId),
                            new SQLiteParameter("@sid", loanId), new SQLiteParameter("@amt", installment),
                            new SQLiteParameter("@ts", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")),
                            new SQLiteParameter("@notes", "Balance: " + newBal.ToString("N2")));
                    }
                }
            }

            // ═══════════════════════════════════════
            //  STEP H — Union/SACCO (from UnionMemberships table)
            // ═══════════════════════════════════════
            double staffUnion = 0;
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"SELECT ContribType, MonthlyAmount, Percentage FROM UnionMemberships
                  WHERE EmployeeId=@eid AND Status='Active'", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@eid", ctx.EmployeeId));
                using (SQLiteDataReader rdr = cmd.ExecuteReader())
                {
                    while (rdr.Read())
                    {
                        if (rdr["ContribType"].ToString() == "Percentage")
                            staffUnion += Math.Round(ctx.BasicSalary * Convert.ToDouble(rdr["Percentage"]), 2);
                        else
                            staffUnion += Convert.ToDouble(rdr["MonthlyAmount"]);
                    }
                }
            }
            if (staffUnion == 0) staffUnion = catStaffUnion;

            double otherDed = catOtherDed + ledgerDedTotal;
            if (otherDed < 0) otherDed = 0;

            result.Advance   = advance;
            result.ElecWater = catElecWater;
            result.Loan      = loan;
            result.StaffUnion = staffUnion;
            result.OtherDed  = otherDed;

            // ═══════════════════════════════════════
            //  STEP I — Totals & Min Net Pay enforcement
            // ═══════════════════════════════════════
            result.TotalDed = result.NSSF + result.PAYE + result.SHIF + result.HousingLevy +
                              advance + catElecWater + loan + staffUnion + otherDed;
            result.NetSalary = result.Gross - result.TotalDed;
            result.EmployerCost = result.Gross + result.EmployerNSSF;

            // Enforce minimum net pay
            double minNet = Math.Round(result.Gross * ruleSet.MinNetPayPercent, 2);
            if (result.NetSalary < minNet && result.Gross > 0)
            {
                double statutory = result.NSSF + result.PAYE + result.SHIF + result.HousingLevy;
                double voluntary = advance + catElecWater + loan + staffUnion + otherDed;
                double maxVol = result.Gross - statutory - minNet;
                if (maxVol < 0) maxVol = 0;

                if (voluntary > 0 && maxVol < voluntary)
                {
                    double ratio = maxVol / voluntary;
                    result.Advance   = Math.Round(advance * ratio, 2);
                    result.ElecWater = Math.Round(catElecWater * ratio, 2);
                    result.Loan      = Math.Round(loan * ratio, 2);
                    result.StaffUnion = Math.Round(staffUnion * ratio, 2);
                    result.OtherDed  = Math.Round(otherDed * ratio, 2);
                    result.TotalDed  = statutory + result.Advance + result.ElecWater +
                                       result.Loan + result.StaffUnion + result.OtherDed;
                    result.NetSalary = result.Gross - result.TotalDed;
                }
            }

            return result;
        }

        /// <summary>
        /// Preview calculation (no DB side-effects). Used by the calculator toolbar.
        /// </summary>
        public static PayrollResult PreviewCalculation(
            double basic, double houseAllow, double otherAllow, double overtime,
            StatutoryRuleSet ruleSet,
            SQLiteConnection conn, int? employeeId)
        {
            PayrollResult r = new PayrollResult();
            r.Basic      = basic;
            r.HouseAllow = houseAllow;
            r.OtherAllow = otherAllow;
            r.Overtime   = overtime;
            r.Gross      = basic + houseAllow + otherAllow + overtime;

            // If employee specified, load their configured components
            if (employeeId.HasValue && conn != null)
            {
                PayrollContext ctx = new PayrollContext
                {
                    EmployeeId = employeeId.Value,
                    BasicSalary = basic,
                    GrossPay = 0 // will be set
                };

                // Load GroupId for group-level resolution
                using (SQLiteCommand gCmd = new SQLiteCommand(
                    "SELECT GroupId FROM Employees WHERE Id=@id", conn))
                {
                    gCmd.Parameters.Add(new SQLiteParameter("@id", employeeId.Value));
                    object gVal = gCmd.ExecuteScalar();
                    ctx.GroupId = (gVal != null && gVal != DBNull.Value) ? (int?)Convert.ToInt32(gVal) : null;
                }

                List<ResolvedComponent> earnings, deductions;
                LoadEmployeeComponents(conn, ctx, out earnings, out deductions);

                double extraEarnings = 0;
                foreach (ResolvedComponent rc in earnings)
                {
                    r.EarningsBreakdown.Add(rc);
                    extraEarnings += rc.Amount;
                }
                foreach (ResolvedComponent rc in deductions)
                    r.DeductionBreakdown.Add(rc);

                r.Gross += extraEarnings;
            }

            r.NSSF        = ruleSet.CalcNSSF(r.Gross);
            r.EmployerNSSF = ruleSet.CalcNSSFEmployer(r.Gross);
            r.SHIF        = ruleSet.CalcSHIF(r.Gross);
            r.HousingLevy = ruleSet.CalcHousingLevy(r.Gross);
            r.PAYE        = ruleSet.CalcPAYE(r.Gross, r.NSSF, 0);
            r.TotalDed    = r.NSSF + r.PAYE + r.SHIF + r.HousingLevy;
            r.NetSalary   = r.Gross - r.TotalDed;
            r.EmployerCost = r.Gross + r.EmployerNSSF;

            return r;
        }

        // ── SQL helper ──
        private static void ExecParam(SQLiteConnection conn, string sql, params SQLiteParameter[] parms)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(sql, conn))
            {
                if (parms != null) cmd.Parameters.AddRange(parms);
                cmd.ExecuteNonQuery();
            }
        }
    }
}

