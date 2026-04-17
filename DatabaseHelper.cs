using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.IO;

namespace payroll
{
    public static class DatabaseHelper
    {
        private static readonly string DbPath;
        private static readonly string ConnStr;

        /// <summary>Full path to the SQLite database file.</summary>
        public static string DatabaseFilePath { get { return DbPath; } }

        static DatabaseHelper()
        {
            DbPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "payroll.db");
            ConnStr = "Data Source=" + DbPath + ";Version=3;";
        }

        public static SQLiteConnection GetConnection()
        {
            SQLiteConnection conn = new SQLiteConnection(ConnStr);
            conn.Open();
            return conn;
        }

        public static void InitializeDatabase()
        {
            using (SQLiteConnection conn = GetConnection())
            {
                Execute(conn, @"CREATE TABLE IF NOT EXISTS Departments (
                    Id   INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name TEXT NOT NULL UNIQUE)");

                Execute(conn, @"CREATE TABLE IF NOT EXISTS Positions (
                    Id   INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name TEXT NOT NULL UNIQUE)");

                Execute(conn, @"CREATE TABLE IF NOT EXISTS BankNames (
                    Id   INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name TEXT NOT NULL UNIQUE)");

                Execute(conn, @"CREATE TABLE IF NOT EXISTS Persons (
                    Id               INTEGER PRIMARY KEY AUTOINCREMENT,
                    PersonName       TEXT    NOT NULL,
                    RegistrationDate TEXT    NOT NULL,
                    Gender           TEXT    NOT NULL,
                    PhoneNo          TEXT,
                    NationalId       TEXT,
                    PostalAddress    TEXT,
                    Location         TEXT,
                    Email            TEXT,
                    MaritalStatus    TEXT,
                    BriefNotes       TEXT,
                    Discontinued     INTEGER NOT NULL DEFAULT 0)");

                // Migrate: drop old Employees table if it has the old schema
                try
                {
                    using (SQLiteCommand chk = new SQLiteCommand(
                        "SELECT PersonId FROM Employees LIMIT 1", conn))
                        chk.ExecuteReader().Close();
                }
                catch
                {
                    Execute(conn, "DROP TABLE IF EXISTS Employees");
                }

                Execute(conn, @"CREATE TABLE IF NOT EXISTS Employees (
                    Id              INTEGER PRIMARY KEY AUTOINCREMENT,
                    PersonId        INTEGER NOT NULL,
                    DateEmployed    TEXT,
                    StaffNo         TEXT,
                    DepartmentId    INTEGER,
                    PositionId      INTEGER,
                    NssfNo          TEXT,
                    PinNo           TEXT,
                    BankAccNo       TEXT,
                    BankNameId      INTEGER,
                    ShifNo          TEXT,
                    NhifNo          TEXT,
                    ReportsTo       INTEGER,
                    BriefNotes      TEXT,
                    BasicSalary     REAL NOT NULL DEFAULT 0,
                    IsResident      INTEGER NOT NULL DEFAULT 1,
                    EmployeeStatus  TEXT NOT NULL DEFAULT 'Active',
                    EmploymentType  TEXT NOT NULL DEFAULT 'Permanent',
                    TerminationDate TEXT,
                    FOREIGN KEY (PersonId) REFERENCES Persons(Id))");

                // Migration: add BasicSalary if missing
                try { Execute(conn, "SELECT BasicSalary FROM Employees LIMIT 1"); }
                catch { Execute(conn, "ALTER TABLE Employees ADD COLUMN BasicSalary REAL NOT NULL DEFAULT 0"); }

                // Migration: add IsResident if missing
                try { Execute(conn, "SELECT IsResident FROM Employees LIMIT 1"); }
                catch { Execute(conn, "ALTER TABLE Employees ADD COLUMN IsResident INTEGER NOT NULL DEFAULT 1"); }

                // Migration: add EmploymentType if missing
                try { Execute(conn, "SELECT EmploymentType FROM Employees LIMIT 1"); }
                catch { Execute(conn, "ALTER TABLE Employees ADD COLUMN EmploymentType TEXT NOT NULL DEFAULT 'Permanent'"); }

                // Migration: add TerminationDate if missing
                try { Execute(conn, "SELECT TerminationDate FROM Employees LIMIT 1"); }
                catch { Execute(conn, "ALTER TABLE Employees ADD COLUMN TerminationDate TEXT"); }

                // ── Payroll Categories ──────────────────────
                Execute(conn, @"CREATE TABLE IF NOT EXISTS PayrollCategories (
                    Id                INTEGER PRIMARY KEY AUTOINCREMENT,
                    CategoryType      TEXT NOT NULL,
                    Name              TEXT NOT NULL,
                    StartDate         TEXT,
                    EndDate           TEXT,
                    PresumedValue     REAL NOT NULL DEFAULT 0,
                    SelectedByDefault INTEGER NOT NULL DEFAULT 0,
                    Fixed             INTEGER NOT NULL DEFAULT 0,
                    Discontinued      INTEGER NOT NULL DEFAULT 0)");

                // ── Employee ↔ Category link (per-employee amounts) ─
                Execute(conn, @"CREATE TABLE IF NOT EXISTS EmployeeCategories (
                    Id          INTEGER PRIMARY KEY AUTOINCREMENT,
                    EmployeeId  INTEGER NOT NULL,
                    CategoryId  INTEGER NOT NULL,
                    Amount      REAL NOT NULL DEFAULT 0,
                    FOREIGN KEY (EmployeeId) REFERENCES Employees(Id),
                    FOREIGN KEY (CategoryId) REFERENCES PayrollCategories(Id))");

                // ── Payroll Runs ────────────────────────────
                Execute(conn, @"CREATE TABLE IF NOT EXISTS PayrollRuns (
                    Id       INTEGER PRIMARY KEY AUTOINCREMENT,
                    Year     INTEGER NOT NULL,
                    Month    INTEGER NOT NULL,
                    RunDate  TEXT NOT NULL,
                    Status   TEXT NOT NULL DEFAULT 'Generated')");

                // ── Payroll Details (one row per employee per run) ─
                Execute(conn, @"CREATE TABLE IF NOT EXISTS PayrollDetails (
                    Id            INTEGER PRIMARY KEY AUTOINCREMENT,
                    PayrollRunId  INTEGER NOT NULL,
                    EmployeeId    INTEGER NOT NULL,
                    Basic         REAL NOT NULL DEFAULT 0,
                    Overtime      REAL NOT NULL DEFAULT 0,
                    HouseAllow    REAL NOT NULL DEFAULT 0,
                    LeaveAllow    REAL NOT NULL DEFAULT 0,
                    MedAllow      REAL NOT NULL DEFAULT 0,
                    OtherAllow    REAL NOT NULL DEFAULT 0,
                    Gross         REAL NOT NULL DEFAULT 0,
                    NSSF          REAL NOT NULL DEFAULT 0,
                    PAYE          REAL NOT NULL DEFAULT 0,
                    SHIF          REAL NOT NULL DEFAULT 0,
                    HousingLevy   REAL NOT NULL DEFAULT 0,
                    Advance       REAL NOT NULL DEFAULT 0,
                    ElecWater     REAL NOT NULL DEFAULT 0,
                    Loan          REAL NOT NULL DEFAULT 0,
                    StaffUnion    REAL NOT NULL DEFAULT 0,
                    OtherDed      REAL NOT NULL DEFAULT 0,
                    TotalDed      REAL NOT NULL DEFAULT 0,
                    NetSalary     REAL NOT NULL DEFAULT 0,
                    FOREIGN KEY (PayrollRunId) REFERENCES PayrollRuns(Id),
                    FOREIGN KEY (EmployeeId) REFERENCES Employees(Id))");

                // ── System Settings (configurable statutory rates) ─
                Execute(conn, @"CREATE TABLE IF NOT EXISTS SystemSettings (
                    Id            INTEGER PRIMARY KEY AUTOINCREMENT,
                    Category      TEXT NOT NULL,
                    SettingKey     TEXT NOT NULL,
                    SettingValue   REAL NOT NULL DEFAULT 0,
                    Description    TEXT,
                    DisplayOrder   INTEGER NOT NULL DEFAULT 0,
                    UNIQUE(Category, SettingKey))");

                // Migration: add HousingLevy column to PayrollDetails if missing
                try { Execute(conn, "SELECT HousingLevy FROM PayrollDetails LIMIT 1"); }
                catch { Execute(conn, "ALTER TABLE PayrollDetails ADD COLUMN HousingLevy REAL NOT NULL DEFAULT 0"); }

                // Migration: add Bonus column to PayrollDetails if missing
                try { Execute(conn, "SELECT Bonus FROM PayrollDetails LIMIT 1"); }
                catch { Execute(conn, "ALTER TABLE PayrollDetails ADD COLUMN Bonus REAL NOT NULL DEFAULT 0"); }

                // ── Bonuses (per-employee per-period awards with audit trail) ──
                Execute(conn, @"CREATE TABLE IF NOT EXISTS Bonuses (
                    Id          INTEGER PRIMARY KEY AUTOINCREMENT,
                    EmployeeId  INTEGER NOT NULL,
                    CategoryId  INTEGER,
                    BonusType   TEXT NOT NULL DEFAULT 'Fixed',
                    Amount      REAL NOT NULL DEFAULT 0,
                    Reason      TEXT,
                    Year        INTEGER NOT NULL,
                    Month       INTEGER NOT NULL,
                    BonusDate   TEXT NOT NULL,
                    ScheduledDate TEXT,
                    Approved    INTEGER NOT NULL DEFAULT 0,
                    AppliedBy   TEXT,
                    CreatedAt   TEXT NOT NULL,
                    FOREIGN KEY (EmployeeId) REFERENCES Employees(Id),
                    FOREIGN KEY (CategoryId) REFERENCES PayrollCategories(Id),
                    UNIQUE(EmployeeId, CategoryId, Year, Month))");

                // ── Advances (salary advances with balance tracking) ──
                Execute(conn, @"CREATE TABLE IF NOT EXISTS Advances (
                    Id               INTEGER PRIMARY KEY AUTOINCREMENT,
                    EmployeeId       INTEGER NOT NULL,
                    Amount           REAL NOT NULL DEFAULT 0,
                    BalanceRemaining REAL NOT NULL DEFAULT 0,
                    IssueDate        TEXT NOT NULL,
                    RepayMonths      INTEGER NOT NULL DEFAULT 1,
                    MonthlyDeduction REAL NOT NULL DEFAULT 0,
                    Reason           TEXT,
                    AppliedBy        TEXT,
                    Status           TEXT NOT NULL DEFAULT 'Active',
                    CreatedAt        TEXT NOT NULL,
                    FOREIGN KEY (EmployeeId) REFERENCES Employees(Id))");

                // ── Loans (employee loans with repayment schedule) ──
                Execute(conn, @"CREATE TABLE IF NOT EXISTS Loans (
                    Id                INTEGER PRIMARY KEY AUTOINCREMENT,
                    EmployeeId        INTEGER NOT NULL,
                    PrincipalAmount   REAL NOT NULL DEFAULT 0,
                    InterestRate      REAL NOT NULL DEFAULT 0,
                    InterestType      TEXT NOT NULL DEFAULT 'Simple',
                    TermMonths        INTEGER NOT NULL DEFAULT 12,
                    MonthlyInstallment REAL NOT NULL DEFAULT 0,
                    BalanceRemaining  REAL NOT NULL DEFAULT 0,
                    StartDate         TEXT NOT NULL,
                    EndDate           TEXT,
                    Status            TEXT NOT NULL DEFAULT 'Active',
                    Reason            TEXT,
                    AppliedBy         TEXT,
                    Suspended         INTEGER NOT NULL DEFAULT 0,
                    CreatedAt         TEXT NOT NULL,
                    FOREIGN KEY (EmployeeId) REFERENCES Employees(Id))");

                // ── Loan Payments (repayment history per payroll run) ──
                Execute(conn, @"CREATE TABLE IF NOT EXISTS LoanPayments (
                    Id            INTEGER PRIMARY KEY AUTOINCREMENT,
                    LoanId        INTEGER NOT NULL,
                    PayrollRunId  INTEGER,
                    Amount        REAL NOT NULL DEFAULT 0,
                    BalanceAfter  REAL NOT NULL DEFAULT 0,
                    PaymentDate   TEXT NOT NULL,
                    PaymentType   TEXT NOT NULL DEFAULT 'Scheduled',
                    Notes         TEXT,
                    FOREIGN KEY (LoanId) REFERENCES Loans(Id),
                    FOREIGN KEY (PayrollRunId) REFERENCES PayrollRuns(Id))");

                // ── Advance Payments (repayment history per payroll run) ──
                Execute(conn, @"CREATE TABLE IF NOT EXISTS AdvancePayments (
                    Id            INTEGER PRIMARY KEY AUTOINCREMENT,
                    AdvanceId     INTEGER NOT NULL,
                    PayrollRunId  INTEGER,
                    Amount        REAL NOT NULL DEFAULT 0,
                    BalanceAfter  REAL NOT NULL DEFAULT 0,
                    PaymentDate   TEXT NOT NULL,
                    PaymentType   TEXT NOT NULL DEFAULT 'Scheduled',
                    Notes         TEXT,
                    FOREIGN KEY (AdvanceId) REFERENCES Advances(Id),
                    FOREIGN KEY (PayrollRunId) REFERENCES PayrollRuns(Id))");

                // ── Recurring Bonuses (scheduled bonuses with frequency) ──
                Execute(conn, @"CREATE TABLE IF NOT EXISTS RecurringBonuses (
                    Id                  INTEGER PRIMARY KEY AUTOINCREMENT,
                    EmployeeId          INTEGER,
                    CategoryId          INTEGER,
                    BonusType           TEXT NOT NULL DEFAULT 'Fixed',
                    Amount              REAL NOT NULL DEFAULT 0,
                    Frequency           TEXT NOT NULL DEFAULT 'Monthly',
                    StartYear           INTEGER NOT NULL,
                    StartMonth          INTEGER NOT NULL,
                    EndYear             INTEGER,
                    EndMonth            INTEGER,
                    NextEffectiveYear   INTEGER NOT NULL,
                    NextEffectiveMonth  INTEGER NOT NULL,
                    Reason              TEXT,
                    Status              TEXT NOT NULL DEFAULT 'Active',
                    AllStaff            INTEGER NOT NULL DEFAULT 0,
                    AppliedBy           TEXT,
                    CreatedAt           TEXT NOT NULL,
                    FOREIGN KEY (EmployeeId) REFERENCES Employees(Id),
                    FOREIGN KEY (CategoryId) REFERENCES PayrollCategories(Id))");

                // ── Employee Payroll Adjustments Ledger (unified source of truth for period-based changes) ──
                Execute(conn, @"CREATE TABLE IF NOT EXISTS EmployeePayrollAdjustments (
                    Id                INTEGER PRIMARY KEY AUTOINCREMENT,
                    EmployeeId        INTEGER NOT NULL,
                    AdjustmentType    TEXT NOT NULL,
                    Category          TEXT NOT NULL,
                    Amount            REAL NOT NULL DEFAULT 0,
                    CalculationMode   TEXT NOT NULL DEFAULT 'Fixed',
                    Recurring         INTEGER NOT NULL DEFAULT 0,
                    StartPeriod       TEXT NOT NULL,
                    EndPeriod         TEXT,
                    Frequency         TEXT NOT NULL DEFAULT 'Monthly',
                    RemainingBalance  REAL,
                    Active            INTEGER NOT NULL DEFAULT 1,
                    Notes             TEXT,
                    CreatedBy         TEXT NOT NULL DEFAULT 'Admin',
                    CreatedAt         TEXT NOT NULL,
                    FOREIGN KEY (EmployeeId) REFERENCES Employees(Id))");

                // Migration: add EmployeePayrollAdjustments columns if schema is old
                try { Execute(conn, "SELECT RemainingBalance FROM EmployeePayrollAdjustments LIMIT 1"); }
                catch { /* table already has correct schema or doesn't exist yet */ }

                // ── Payroll Adjustment Log (tracks which adjustments were applied per run) ──
                Execute(conn, @"CREATE TABLE IF NOT EXISTS PayrollAdjustmentLog (
                    Id              INTEGER PRIMARY KEY AUTOINCREMENT,
                    PayrollRunId    INTEGER NOT NULL,
                    EmployeeId      INTEGER NOT NULL,
                    AdjustmentType  TEXT NOT NULL,
                    SourceTable     TEXT NOT NULL,
                    SourceId        INTEGER NOT NULL,
                    Amount          REAL NOT NULL DEFAULT 0,
                    AppliedAt       TEXT NOT NULL,
                    Notes           TEXT,
                    FOREIGN KEY (PayrollRunId) REFERENCES PayrollRuns(Id),
                    FOREIGN KEY (EmployeeId) REFERENCES Employees(Id))");

                // ── Union / SACCO Memberships ──
                Execute(conn, @"CREATE TABLE IF NOT EXISTS UnionMemberships (
                    Id            INTEGER PRIMARY KEY AUTOINCREMENT,
                    EmployeeId    INTEGER NOT NULL,
                    UnionName     TEXT NOT NULL,
                    ContribType   TEXT NOT NULL DEFAULT 'Fixed',
                    MonthlyAmount REAL NOT NULL DEFAULT 0,
                    Percentage    REAL NOT NULL DEFAULT 0,
                    StartDate     TEXT NOT NULL,
                    EndDate       TEXT,
                    Status        TEXT NOT NULL DEFAULT 'Active',
                    SourcePolicy  TEXT,
                    AppliedBy     TEXT,
                    CreatedAt     TEXT NOT NULL,
                    FOREIGN KEY (EmployeeId) REFERENCES Employees(Id))");

                // ── Payroll Groups (group-level override layer between category defaults and employee overrides) ──
                Execute(conn, @"CREATE TABLE IF NOT EXISTS PayrollGroups (
                    Id          INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name        TEXT NOT NULL UNIQUE,
                    Description TEXT,
                    Priority    INTEGER NOT NULL DEFAULT 0,
                    Active      INTEGER NOT NULL DEFAULT 1,
                    CreatedAt   TEXT NOT NULL DEFAULT (datetime('now')))");

                // ── Payroll Group Rules (per-component overrides within a group) ──
                Execute(conn, @"CREATE TABLE IF NOT EXISTS PayrollGroupRules (
                    Id          INTEGER PRIMARY KEY AUTOINCREMENT,
                    GroupId     INTEGER NOT NULL,
                    CategoryId  INTEGER NOT NULL,
                    CalcMode    TEXT NOT NULL DEFAULT 'Fixed',
                    FixedAmount REAL NOT NULL DEFAULT 0,
                    Percentage  REAL NOT NULL DEFAULT 0,
                    BaseSource  TEXT NOT NULL DEFAULT 'Basic',
                    Active      INTEGER NOT NULL DEFAULT 1,
                    FOREIGN KEY (GroupId)    REFERENCES PayrollGroups(Id),
                    FOREIGN KEY (CategoryId) REFERENCES PayrollCategories(Id))");

                // Migration: add GroupId to Employees
                try { Execute(conn, "SELECT GroupId FROM Employees LIMIT 1"); }
                catch { Execute(conn, "ALTER TABLE Employees ADD COLUMN GroupId INTEGER REFERENCES PayrollGroups(Id)"); }

                // ── Organization Info (dedicated TEXT table — replaces SystemSettings for org data) ──
                Execute(conn, @"CREATE TABLE IF NOT EXISTS OrganizationInfo (
                    Key   TEXT PRIMARY KEY,
                    Value TEXT NOT NULL DEFAULT '')");

                // Seed organization defaults (INSERT OR IGNORE = only first time)
                SeedOrg(conn, "OrgName",     "Maranatha Faith Assemblies");
                SeedOrg(conn, "OrgAddress",  "P.O. Box 61-40400, Migori");
                SeedOrg(conn, "OrgPhone",    "05920447");
                SeedOrg(conn, "OrgEmail",    "maranathakenya4299@gmail.com");
                SeedOrg(conn, "OrgWebsite",  "www.mfakenya.com");
                SeedOrg(conn, "OrgSubtitle", "Payroll Management System");

                // ── Application Users (login profiles) ──
                Execute(conn, @"CREATE TABLE IF NOT EXISTS AppUsers (
                    Id          INTEGER PRIMARY KEY AUTOINCREMENT,
                    Username    TEXT NOT NULL UNIQUE COLLATE NOCASE,
                    Password    TEXT NOT NULL,
                    DisplayName TEXT NOT NULL,
                    Role        TEXT NOT NULL DEFAULT 'Admin',
                    Active      INTEGER NOT NULL DEFAULT 1,
                    CreatedAt   TEXT NOT NULL,
                    LastLogin   TEXT)");

                // Seed default developer account (INSERT OR IGNORE = only first time)
                using (SQLiteCommand cmd = new SQLiteCommand(
                    @"INSERT OR IGNORE INTO AppUsers (Username,Password,DisplayName,Role,Active,CreatedAt)
                      VALUES('jesse',@pw,'Jesse','Developer',1,@now)", conn))
                {
                    cmd.Parameters.AddWithValue("@pw", AppSession.HashPassword("jesse1234"));
                    cmd.Parameters.AddWithValue("@now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                    cmd.ExecuteNonQuery();
                }

                // Seed default admin account
                using (SQLiteCommand cmd2 = new SQLiteCommand(
                    @"INSERT OR IGNORE INTO AppUsers (Username,Password,DisplayName,Role,Active,CreatedAt)
                      VALUES('admin',@pw,'Administrator','Admin',1,@now)", conn))
                {
                    cmd2.Parameters.AddWithValue("@pw", AppSession.HashPassword("admin123"));
                    cmd2.Parameters.AddWithValue("@now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                    cmd2.ExecuteNonQuery();
                }

                // Migration: fix DisplayName if it contained role text
                Execute(conn, "UPDATE AppUsers SET DisplayName='Jesse' WHERE Username='jesse' AND DisplayName='Jesse (Developer)'");

                // ══════════════════════════════════════════════════════
                //  STATUTORY RULES ENGINE TABLES
                // ══════════════════════════════════════════════════════

                Execute(conn, @"CREATE TABLE IF NOT EXISTS StatutoryRuleVersions (
                    Id                  INTEGER PRIMARY KEY AUTOINCREMENT,
                    EffectivePeriod     TEXT NOT NULL,
                    Status              TEXT NOT NULL DEFAULT 'Draft',
                    CreatedBy           TEXT,
                    CreatedAt           TEXT NOT NULL,
                    Notes               TEXT,
                    PreviousVersionId   INTEGER,
                    ApprovedBy          TEXT,
                    ApprovedAt          TEXT)");

                Execute(conn, @"CREATE TABLE IF NOT EXISTS StatutoryRules (
                    Id              INTEGER PRIMARY KEY AUTOINCREMENT,
                    VersionId       INTEGER NOT NULL,
                    Category        TEXT NOT NULL,
                    RuleKey         TEXT NOT NULL,
                    RuleValue       REAL NOT NULL DEFAULT 0,
                    Description     TEXT,
                    DisplayOrder    INTEGER NOT NULL DEFAULT 0,
                    FOREIGN KEY (VersionId) REFERENCES StatutoryRuleVersions(Id))");

                Execute(conn, @"CREATE TABLE IF NOT EXISTS StatutoryTaxBands (
                    Id              INTEGER PRIMARY KEY AUTOINCREMENT,
                    VersionId       INTEGER NOT NULL,
                    BandOrder       INTEGER NOT NULL,
                    LowerLimit      REAL NOT NULL DEFAULT 0,
                    UpperLimit      REAL,
                    Rate            REAL NOT NULL DEFAULT 0,
                    Description     TEXT,
                    Enabled         INTEGER NOT NULL DEFAULT 1,
                    FOREIGN KEY (VersionId) REFERENCES StatutoryRuleVersions(Id))");

                Execute(conn, @"CREATE TABLE IF NOT EXISTS PayrollRunSnapshots (
                    Id              INTEGER PRIMARY KEY AUTOINCREMENT,
                    PayrollRunId    INTEGER NOT NULL,
                    VersionId       INTEGER NOT NULL,
                    RulesJson       TEXT NOT NULL,
                    SnapshotAt      TEXT NOT NULL,
                    FOREIGN KEY (PayrollRunId) REFERENCES PayrollRuns(Id),
                    FOREIGN KEY (VersionId) REFERENCES StatutoryRuleVersions(Id))");

                Execute(conn, @"CREATE TABLE IF NOT EXISTS RuleMigrationLog (
                    Id              INTEGER PRIMARY KEY AUTOINCREMENT,
                    MigratedAt      TEXT NOT NULL,
                    FromTable       TEXT,
                    Notes           TEXT)");

                // Migration: add PreviousVersionId if missing (schema evolution)
                try { Execute(conn, "SELECT PreviousVersionId FROM StatutoryRuleVersions LIMIT 1"); }
                catch { Execute(conn, "ALTER TABLE StatutoryRuleVersions ADD COLUMN PreviousVersionId INTEGER"); }

                try { Execute(conn, "SELECT ApprovedBy FROM StatutoryRuleVersions LIMIT 1"); }
                catch { Execute(conn, "ALTER TABLE StatutoryRuleVersions ADD COLUMN ApprovedBy TEXT"); }

                try { Execute(conn, "SELECT ApprovedAt FROM StatutoryRuleVersions LIMIT 1"); }
                catch { Execute(conn, "ALTER TABLE StatutoryRuleVersions ADD COLUMN ApprovedAt TEXT"); }

                // ── Per-category payroll breakdown (supplements fixed PayrollDetails columns) ──
                Execute(conn, @"CREATE TABLE IF NOT EXISTS PayrollDetailCategories (
                    Id                INTEGER PRIMARY KEY AUTOINCREMENT,
                    PayrollDetailId   INTEGER NOT NULL,
                    CategoryId        INTEGER,
                    CategoryType      TEXT NOT NULL,
                    CategoryName      TEXT NOT NULL,
                    Amount            REAL NOT NULL DEFAULT 0,
                    SourceTable       TEXT,
                    SourceId          INTEGER,
                    FOREIGN KEY (PayrollDetailId) REFERENCES PayrollDetails(Id),
                    FOREIGN KEY (CategoryId)      REFERENCES PayrollCategories(Id))");

                // Migration: add ResolutionSource to PayrollDetailCategories (which layer it came from)
                try { Execute(conn, "SELECT ResolutionSource FROM PayrollDetailCategories LIMIT 1"); }
                catch { Execute(conn, "ALTER TABLE PayrollDetailCategories ADD COLUMN ResolutionSource TEXT"); }

                // Migration: add FormulaTrace to PayrollDetailCategories (full calculation trace)
                try { Execute(conn, "SELECT FormulaTrace FROM PayrollDetailCategories LIMIT 1"); }
                catch { Execute(conn, "ALTER TABLE PayrollDetailCategories ADD COLUMN FormulaTrace TEXT"); }

                // ══════════════════════════════════════════════════════
                //  PAYROLL COMPONENT ENGINE — schema migrations
                // ══════════════════════════════════════════════════════

                // Migration: add Code column to PayrollCategories
                try { Execute(conn, "SELECT Code FROM PayrollCategories LIMIT 1"); }
                catch { Execute(conn, "ALTER TABLE PayrollCategories ADD COLUMN Code TEXT"); }

                // Migration: add IsSystem flag
                try { Execute(conn, "SELECT IsSystem FROM PayrollCategories LIMIT 1"); }
                catch { Execute(conn, "ALTER TABLE PayrollCategories ADD COLUMN IsSystem INTEGER NOT NULL DEFAULT 0"); }

                // Migration: add CalcMode (Fixed, Percentage, Hybrid, TierBand, GlobalRule)
                try { Execute(conn, "SELECT CalcMode FROM PayrollCategories LIMIT 1"); }
                catch { Execute(conn, "ALTER TABLE PayrollCategories ADD COLUMN CalcMode TEXT NOT NULL DEFAULT 'Fixed'"); }

                // Migration: add Percentage value for percentage-based calc modes
                try { Execute(conn, "SELECT Percentage FROM PayrollCategories LIMIT 1"); }
                catch { Execute(conn, "ALTER TABLE PayrollCategories ADD COLUMN Percentage REAL NOT NULL DEFAULT 0"); }

                // Migration: add BaseSource (what the percentage derives from)
                try { Execute(conn, "SELECT BaseSource FROM PayrollCategories LIMIT 1"); }
                catch { Execute(conn, "ALTER TABLE PayrollCategories ADD COLUMN BaseSource TEXT NOT NULL DEFAULT 'Basic'"); }

                // Migration: add DisplayOrder
                try { Execute(conn, "SELECT DisplayOrder FROM PayrollCategories LIMIT 1"); }
                catch { Execute(conn, "ALTER TABLE PayrollCategories ADD COLUMN DisplayOrder INTEGER NOT NULL DEFAULT 0"); }

                // Migration: extend EmployeeCategories with override fields
                try { Execute(conn, "SELECT CalcMode FROM EmployeeCategories LIMIT 1"); }
                catch { Execute(conn, "ALTER TABLE EmployeeCategories ADD COLUMN CalcMode TEXT"); }

                try { Execute(conn, "SELECT Percentage FROM EmployeeCategories LIMIT 1"); }
                catch { Execute(conn, "ALTER TABLE EmployeeCategories ADD COLUMN Percentage REAL NOT NULL DEFAULT 0"); }

                try { Execute(conn, "SELECT IsActive FROM EmployeeCategories LIMIT 1"); }
                catch { Execute(conn, "ALTER TABLE EmployeeCategories ADD COLUMN IsActive INTEGER NOT NULL DEFAULT 1"); }

                try { Execute(conn, "SELECT EffectiveFrom FROM EmployeeCategories LIMIT 1"); }
                catch { Execute(conn, "ALTER TABLE EmployeeCategories ADD COLUMN EffectiveFrom TEXT"); }

                try { Execute(conn, "SELECT EffectiveTo FROM EmployeeCategories LIMIT 1"); }
                catch { Execute(conn, "ALTER TABLE EmployeeCategories ADD COLUMN EffectiveTo TEXT"); }

                try { Execute(conn, "SELECT Notes FROM EmployeeCategories LIMIT 1"); }
                catch { Execute(conn, "ALTER TABLE EmployeeCategories ADD COLUMN Notes TEXT"); }

                // ── Payroll Component Tiers (tier/band based calculation rules) ──
                Execute(conn, @"CREATE TABLE IF NOT EXISTS PayrollComponentTiers (
                    Id              INTEGER PRIMARY KEY AUTOINCREMENT,
                    CategoryId      INTEGER NOT NULL,
                    TierType        TEXT NOT NULL DEFAULT 'SalaryRange',
                    TierKey         TEXT,
                    RangeMin        REAL NOT NULL DEFAULT 0,
                    RangeMax        REAL,
                    FixedAmount     REAL NOT NULL DEFAULT 0,
                    Percentage      REAL NOT NULL DEFAULT 0,
                    BaseSource      TEXT NOT NULL DEFAULT 'Basic',
                    DisplayOrder    INTEGER NOT NULL DEFAULT 0,
                    FOREIGN KEY (CategoryId) REFERENCES PayrollCategories(Id))");

                // ── Seed system default payroll components ──
                SeedSystemComponents(conn);

                // ── Backfill: auto-assign SelectedByDefault categories to existing employees that lack them ──
                try
                {
                    Execute(conn, @"INSERT INTO EmployeeCategories (EmployeeId, CategoryId, Amount)
                        SELECT e.Id, pc.Id, pc.PresumedValue
                        FROM Employees e
                        CROSS JOIN PayrollCategories pc
                        WHERE pc.SelectedByDefault = 1 AND pc.Discontinued = 0
                          AND NOT EXISTS (
                              SELECT 1 FROM EmployeeCategories ec
                              WHERE ec.EmployeeId = e.Id AND ec.CategoryId = pc.Id)");
                }
                catch { /* ignore if tables don't exist yet */ }

                // ── Auto-migrate legacy SystemSettings into rules engine on first run ──
                try
                {
                    using (SQLiteCommand chk = new SQLiteCommand(
                        "SELECT COUNT(*) FROM StatutoryRuleVersions", conn))
                    {
                        int cnt = Convert.ToInt32(chk.ExecuteScalar());
                        if (cnt == 0) StatutoryRulesEngine.MigrateLegacyRules(conn);
                    }
                }
                catch { /* table may not exist on very first run — ignore */ }

                // ── Audit Trail ──
                Execute(conn, @"CREATE TABLE IF NOT EXISTS AuditTrail (
                    Id          INTEGER PRIMARY KEY AUTOINCREMENT,
                    Timestamp   TEXT NOT NULL,
                    AdminUser   TEXT,
                    Action      TEXT NOT NULL,
                    TableName   TEXT,
                    RecordId    INTEGER,
                    EmployeeId  INTEGER,
                    Amount      REAL,
                    PayrollYear INTEGER,
                    PayrollMonth INTEGER,
                    OldValues   TEXT,
                    NewValues   TEXT,
                    Notes       TEXT)");

                // ── Seed default Kenyan 2026 statutory rates ──────
                // NSSF
                Seed(conn, "NSSF", "Tier1Ceiling",  7000,   "Tier I pensionable earnings ceiling",  1);
                Seed(conn, "NSSF", "Tier2Ceiling",  36000,  "Tier I+II combined ceiling",           2);
                Seed(conn, "NSSF", "EmployeeRate",  0.06,   "Employee contribution rate",           3);
                Seed(conn, "NSSF", "EmployerRate",  0.06,   "Employer contribution rate",           4);

                // SHIF
                Seed(conn, "SHIF", "Rate",          0.0275, "SHIF rate (percentage of gross)",      1);

                // Housing Levy (Affordable Housing Levy)
                Seed(conn, "HousingLevy", "Rate",   0.015,  "Housing Levy rate (1.5% of gross)",    1);

                // PAYE
                Seed(conn, "PAYE", "Band1Width",    24000,  "Band 1 width (KES)",                   1);
                Seed(conn, "PAYE", "Band1Rate",     0.10,   "Band 1 rate (10%)",                    2);
                Seed(conn, "PAYE", "Band2Width",    8333,   "Band 2 width (KES)",                   3);
                Seed(conn, "PAYE", "Band2Rate",     0.25,   "Band 2 rate (25%)",                    4);
                Seed(conn, "PAYE", "Band3Width",    467667, "Band 3 width (KES)",                   5);
                Seed(conn, "PAYE", "Band3Rate",     0.30,   "Band 3 rate (30%)",                    6);
                Seed(conn, "PAYE", "Band4Width",    300000, "Band 4 width (KES)",                   7);
                Seed(conn, "PAYE", "Band4Rate",     0.325,  "Band 4 rate (32.5%)",                  8);
                Seed(conn, "PAYE", "Band5Rate",     0.35,   "Band 5 rate (35%) remainder",          9);
                Seed(conn, "PAYE", "PersonalRelief",2400,   "Monthly personal relief (KES)",        10);
                Seed(conn, "PAYE", "NonResidentRate",0.30,  "Non-resident flat tax rate (30%)",     11);

                // NHIF graduated scale (historical, pre-SHIF)
                Seed(conn, "NHIF", "Scale01_UpTo", 5999,       "Bracket 1 upper limit",  1);
                Seed(conn, "NHIF", "Scale01_Amount", 150,      "Bracket 1 amount",       2);
                Seed(conn, "NHIF", "Scale02_UpTo", 7999,       "Bracket 2 upper limit",  3);
                Seed(conn, "NHIF", "Scale02_Amount", 300,      "Bracket 2 amount",       4);
                Seed(conn, "NHIF", "Scale03_UpTo", 11999,      "Bracket 3 upper limit",  5);
                Seed(conn, "NHIF", "Scale03_Amount", 400,      "Bracket 3 amount",       6);
                Seed(conn, "NHIF", "Scale04_UpTo", 14999,      "Bracket 4 upper limit",  7);
                Seed(conn, "NHIF", "Scale04_Amount", 500,      "Bracket 4 amount",       8);
                Seed(conn, "NHIF", "Scale05_UpTo", 19999,      "Bracket 5 upper limit",  9);
                Seed(conn, "NHIF", "Scale05_Amount", 600,      "Bracket 5 amount",       10);
                Seed(conn, "NHIF", "Scale06_UpTo", 24999,      "Bracket 6 upper limit",  11);
                Seed(conn, "NHIF", "Scale06_Amount", 750,      "Bracket 6 amount",       12);
                Seed(conn, "NHIF", "Scale07_UpTo", 29999,      "Bracket 7 upper limit",  13);
                Seed(conn, "NHIF", "Scale07_Amount", 850,      "Bracket 7 amount",       14);
                Seed(conn, "NHIF", "Scale08_UpTo", 34999,      "Bracket 8 upper limit",  15);
                Seed(conn, "NHIF", "Scale08_Amount", 900,      "Bracket 8 amount",       16);
                Seed(conn, "NHIF", "Scale09_UpTo", 39999,      "Bracket 9 upper limit",  17);
                Seed(conn, "NHIF", "Scale09_Amount", 950,      "Bracket 9 amount",       18);
                Seed(conn, "NHIF", "Scale10_UpTo", 44999,      "Bracket 10 upper limit", 19);
                Seed(conn, "NHIF", "Scale10_Amount", 1000,     "Bracket 10 amount",      20);
                Seed(conn, "NHIF", "Scale11_UpTo", 49999,      "Bracket 11 upper limit", 21);
                Seed(conn, "NHIF", "Scale11_Amount", 1100,     "Bracket 11 amount",      22);
                Seed(conn, "NHIF", "Scale12_UpTo", 59999,      "Bracket 12 upper limit", 23);
                Seed(conn, "NHIF", "Scale12_Amount", 1200,     "Bracket 12 amount",      24);
                Seed(conn, "NHIF", "Scale13_UpTo", 69999,      "Bracket 13 upper limit", 25);
                Seed(conn, "NHIF", "Scale13_Amount", 1300,     "Bracket 13 amount",      26);
                Seed(conn, "NHIF", "Scale14_UpTo", 79999,      "Bracket 14 upper limit", 27);
                Seed(conn, "NHIF", "Scale14_Amount", 1400,     "Bracket 14 amount",      28);
                Seed(conn, "NHIF", "Scale15_UpTo", 89999,      "Bracket 15 upper limit", 29);
                Seed(conn, "NHIF", "Scale15_Amount", 1500,     "Bracket 15 amount",      30);
                Seed(conn, "NHIF", "Scale16_UpTo", 99999,      "Bracket 16 upper limit", 31);
                Seed(conn, "NHIF", "Scale16_Amount", 1600,     "Bracket 16 amount",      32);
                Seed(conn, "NHIF", "Scale17_UpTo", 999999999,  "Bracket 17 upper limit (100k+)", 33);
                Seed(conn, "NHIF", "Scale17_Amount", 1700,     "Bracket 17 amount",      34);

                // ── Payroll Config Rules (configurable limits) ──
                Seed(conn, "PayrollConfig", "BonusMaxPercent",     0.50, "Max bonus as percentage of basic salary (50%)",              1);
                Seed(conn, "PayrollConfig", "AdvanceMaxPercent",   0.30, "Max advance as percentage of net salary (30%)",              2);
                Seed(conn, "PayrollConfig", "LoanRepayMaxPercent", 0.40, "Max total loan repayment as percentage of net salary (40%)", 3);
                Seed(conn, "PayrollConfig", "MinNetPayPercent",    0.25, "Minimum net pay as percentage of gross (25%)",               4);
                Seed(conn, "PayrollConfig", "EnableHousingLevy", 0,    "Enable Housing Levy statutory deduction (1=Enabled, 0=Disabled)", 5);

                // Load OrgInfo cache after DB is ready
                OrgInfo.Load();
            }
        }

        // ── Helpers ────────────────────────────────────────

        private static void Execute(SQLiteConnection conn, string sql)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(sql, conn))
                cmd.ExecuteNonQuery();
        }

        private static void Seed(SQLiteConnection conn, string cat, string key, double val, string desc, int order)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"INSERT OR IGNORE INTO SystemSettings (Category,SettingKey,SettingValue,Description,DisplayOrder)
                  VALUES(@c,@k,@v,@d,@o)", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@c", cat));
                cmd.Parameters.Add(new SQLiteParameter("@k", key));
                cmd.Parameters.Add(new SQLiteParameter("@v", val));
                cmd.Parameters.Add(new SQLiteParameter("@d", desc));
                cmd.Parameters.Add(new SQLiteParameter("@o", order));
                cmd.ExecuteNonQuery();
            }
        }

        /// <summary>Update an org setting from an old default to a new value (one-time migration).</summary>
        private static void MigrateOrgValue(SQLiteConnection conn, string key, string oldVal, string newVal)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"UPDATE SystemSettings SET SettingValue=@nv
                  WHERE Category='Organization' AND SettingKey=@k AND SettingValue=@ov", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@nv", newVal));
                cmd.Parameters.Add(new SQLiteParameter("@k",  key));
                cmd.Parameters.Add(new SQLiteParameter("@ov", oldVal));
                cmd.ExecuteNonQuery();
            }
        }

        private static void SeedText(SQLiteConnection conn, string cat, string key, string val, string desc, int order)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"INSERT OR IGNORE INTO SystemSettings (Category,SettingKey,SettingValue,Description,DisplayOrder)
                  VALUES(@c,@k,@v,@d,@o)", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@c", cat));
                cmd.Parameters.Add(new SQLiteParameter("@k", key));
                cmd.Parameters.Add(new SQLiteParameter("@v", val));
                cmd.Parameters.Add(new SQLiteParameter("@d", desc));
                cmd.Parameters.Add(new SQLiteParameter("@o", order));
                cmd.ExecuteNonQuery();
            }
        }

        /// <summary>
        /// Seeds system default payroll components and migrates existing categories
        /// to have proper Code, IsSystem, CalcMode etc.
        /// </summary>
        private static void SeedSystemComponents(SQLiteConnection conn)
        {
            // ── Map existing categories to system codes (one-time migration) ──
            MigrateExistingCategory(conn, "Allowance", "House allow",        "HOUSE_ALLOW",     10);
            MigrateExistingCategory(conn, "Allowance", "Leave allow",        "LEAVE_ALLOW",     20);
            MigrateExistingCategory(conn, "Allowance", "Med allow",          "MED_ALLOW",       30);
            MigrateExistingCategory(conn, "Allowance", "Transport allow",    "TRANSPORT_ALLOW", 40);
            MigrateExistingCategory(conn, "Deduction", "Advance Salary",     "ADVANCE",         10);
            MigrateExistingCategory(conn, "Deduction", "Electricity & Water","ELEC_WATER",      20);
            MigrateExistingCategory(conn, "Deduction", "Loan",               "LOAN",            30);
            MigrateExistingCategory(conn, "Deduction", "Staff union",        "UNION",           40);

            // ── Ensure all system components exist (INSERT OR IGNORE) ──
            // Earnings
            SeedComponent(conn, "HOUSE_ALLOW",     "Allowance", "House Allowance",     "Fixed", 0, 0, "Basic", 1, 10);
            SeedComponent(conn, "MED_ALLOW",       "Allowance", "Medical Allowance",   "Fixed", 0, 0, "Basic", 1, 20);
            SeedComponent(conn, "TRANSPORT_ALLOW", "Allowance", "Transport Allowance", "Fixed", 0, 0, "Basic", 0, 30);
            SeedComponent(conn, "LEAVE_ALLOW",     "Allowance", "Leave Allowance",     "Fixed", 0, 0, "Basic", 1, 40);
            SeedComponent(conn, "OTHER_ALLOW",     "Allowance", "Other Allowances",    "Fixed", 0, 0, "Basic", 0, 90);
            SeedComponent(conn, "OVERTIME",        "Allowance", "Overtime",            "Fixed", 0, 0, "HourlyRate", 0, 50);

            // Deductions (non-statutory — statutory handled by StatutoryRulesEngine)
            SeedComponent(conn, "LOAN",            "Deduction", "Loan",                "Fixed", 0, 0, "Basic", 0, 10);
            SeedComponent(conn, "ADVANCE",         "Deduction", "Salary Advance",      "Fixed", 0, 0, "Basic", 0, 20);
            SeedComponent(conn, "UNION",           "Deduction", "Staff Union",         "Fixed", 0, 0, "Basic", 0, 30);
            SeedComponent(conn, "ELEC_WATER",      "Deduction", "Electricity & Water", "Fixed", 0, 0, "Basic", 0, 40);
            SeedComponent(conn, "OTHER_DED",       "Deduction", "Other Deductions",    "Fixed", 0, 0, "Basic", 0, 90);

            // Statutory (reference only — actual calc uses StatutoryRulesEngine)
            SeedComponent(conn, "NSSF",            "Deduction", "NSSF",                "Percentage", 0, 6, "Gross", 1, 1);
            SeedComponent(conn, "SHIF",            "Deduction", "SHIF",                "Percentage", 0, 2.75, "Gross", 1, 2);
            SeedComponent(conn, "PAYE",            "Deduction", "PAYE",                "TierBand", 0, 0, "Taxable", 1, 3);
            SeedComponent(conn, "HOUSING_LEVY",    "Deduction", "Housing Levy",        "Percentage", 0, 1.5, "Gross", 0, 4);
        }

        private static void MigrateExistingCategory(SQLiteConnection conn, string catType, string name, string code, int order)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"UPDATE PayrollCategories SET Code=@code, IsSystem=1, DisplayOrder=@order
                  WHERE CategoryType=@type AND Name=@name AND (Code IS NULL OR Code='')", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@code", code));
                cmd.Parameters.Add(new SQLiteParameter("@order", order));
                cmd.Parameters.Add(new SQLiteParameter("@type", catType));
                cmd.Parameters.Add(new SQLiteParameter("@name", name));
                cmd.ExecuteNonQuery();
            }
        }

        private static void SeedComponent(SQLiteConnection conn, string code, string catType, string name,
            string calcMode, double presumedValue, double percentage, string baseSource,
            int selectedByDefault, int displayOrder)
        {
            // Only insert if no component with this code exists
            using (SQLiteCommand chk = new SQLiteCommand(
                "SELECT COUNT(*) FROM PayrollCategories WHERE Code=@code", conn))
            {
                chk.Parameters.Add(new SQLiteParameter("@code", code));
                int cnt = Convert.ToInt32(chk.ExecuteScalar());
                if (cnt > 0) return; // already exists
            }

            using (SQLiteCommand cmd = new SQLiteCommand(
                @"INSERT INTO PayrollCategories
                  (CategoryType, Name, StartDate, EndDate, PresumedValue, SelectedByDefault, Fixed, Discontinued,
                   Code, IsSystem, CalcMode, Percentage, BaseSource, DisplayOrder)
                  VALUES(@type, @name, @start, NULL, @pv, @def, 0, 0,
                         @code, 1, @calc, @pct, @base, @order)", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@type", catType));
                cmd.Parameters.Add(new SQLiteParameter("@name", name));
                cmd.Parameters.Add(new SQLiteParameter("@start", "2020-01-01"));
                cmd.Parameters.Add(new SQLiteParameter("@pv", presumedValue));
                cmd.Parameters.Add(new SQLiteParameter("@def", selectedByDefault));
                cmd.Parameters.Add(new SQLiteParameter("@code", code));
                cmd.Parameters.Add(new SQLiteParameter("@calc", calcMode));
                cmd.Parameters.Add(new SQLiteParameter("@pct", percentage));
                cmd.Parameters.Add(new SQLiteParameter("@base", baseSource));
                cmd.Parameters.Add(new SQLiteParameter("@order", displayOrder));
                cmd.ExecuteNonQuery();
            }
        }

        private static void SeedOrg(SQLiteConnection conn, string key, string val)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(
                "INSERT OR IGNORE INTO OrganizationInfo (Key, Value) VALUES(@k, @v)", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@k", key));
                cmd.Parameters.Add(new SQLiteParameter("@v", val));
                cmd.ExecuteNonQuery();
            }
        }

        /// <summary>Read a single setting value.</summary>
        public static double GetSetting(string category, string key, double defaultValue)
        {
            object val = Scalar("SELECT SettingValue FROM SystemSettings WHERE Category=@c AND SettingKey=@k",
                new SQLiteParameter("@c", category),
                new SQLiteParameter("@k", key));
            return (val != null && val != DBNull.Value) ? Convert.ToDouble(val) : defaultValue;
        }

        /// <summary>Read a single setting value using an existing connection (for use inside transactions).</summary>
        public static double GetSetting(SQLiteConnection conn, string category, string key, double defaultValue)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(
                "SELECT SettingValue FROM SystemSettings WHERE Category=@c AND SettingKey=@k", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@c", category));
                cmd.Parameters.Add(new SQLiteParameter("@k", key));
                object val = cmd.ExecuteScalar();
                return (val != null && val != DBNull.Value) ? Convert.ToDouble(val) : defaultValue;
            }
        }

        /// <summary>Read a text setting value.</summary>
        public static string GetTextSetting(string category, string key, string defaultValue)
        {
            object val = Scalar("SELECT SettingValue FROM SystemSettings WHERE Category=@c AND SettingKey=@k",
                new SQLiteParameter("@c", category),
                new SQLiteParameter("@k", key));
            return (val != null && val != DBNull.Value) ? val.ToString() : defaultValue;
        }

        /// <summary>Load all settings for a category as a dictionary.</summary>
        public static Dictionary<string, double> LoadSettings(string category)
        {
            Dictionary<string, double> dict = new Dictionary<string, double>();
            DataTable dt = Query("SELECT SettingKey, SettingValue FROM SystemSettings WHERE Category=@c",
                new SQLiteParameter("@c", category));
            foreach (DataRow row in dt.Rows)
                dict[row["SettingKey"].ToString()] = Convert.ToDouble(row["SettingValue"]);
            return dict;
        }

        // ════════════════════════════════════════════════════════════════════
        //  FEATURE FLAGS — central helpers
        // ════════════════════════════════════════════════════════════════════

        /// <summary>Returns true if Housing Levy is enabled in PayrollConfig settings.</summary>
        public static bool IsHousingLevyEnabled()
        {
            return GetSetting("PayrollConfig", "EnableHousingLevy", 0) >= 1;
        }

        /// <summary>Returns true if Housing Levy is enabled (connection-aware, for use inside transactions).</summary>
        public static bool IsHousingLevyEnabled(SQLiteConnection conn)
        {
            return GetSetting(conn, "PayrollConfig", "EnableHousingLevy", 0) >= 1;
        }

        public static DataTable Query(string sql, params SQLiteParameter[] parms)
        {
            using (SQLiteConnection conn = GetConnection())
            using (SQLiteCommand cmd = new SQLiteCommand(sql, conn))
            {
                if (parms != null) cmd.Parameters.AddRange(parms);
                using (SQLiteDataAdapter da = new SQLiteDataAdapter(cmd))
                {
                    DataTable dt = new DataTable();
                    da.Fill(dt);
                    return dt;
                }
            }
        }

        public static int NonQuery(string sql, params SQLiteParameter[] parms)
        {
            using (SQLiteConnection conn = GetConnection())
            using (SQLiteCommand cmd = new SQLiteCommand(sql, conn))
            {
                if (parms != null) cmd.Parameters.AddRange(parms);
                return cmd.ExecuteNonQuery();
            }
        }

        public static object Scalar(string sql, params SQLiteParameter[] parms)
        {
            using (SQLiteConnection conn = GetConnection())
            using (SQLiteCommand cmd = new SQLiteCommand(sql, conn))
            {
                if (parms != null) cmd.Parameters.AddRange(parms);
                return cmd.ExecuteScalar();
            }
        }

        // ================================================================
        //  AUDIT TRAIL LOGGING
        // ================================================================

        /// <summary>Logs an entry to the AuditTrail table.</summary>
        public static void LogAudit(string action, string tableName, int? recordId,
            int? employeeId, double? amount, int? year, int? month,
            string oldValues, string newValues, string notes, string admin = "System")
        {
            NonQuery(
                @"INSERT INTO AuditTrail (Timestamp, AdminUser, Action, TableName, RecordId,
                  EmployeeId, Amount, PayrollYear, PayrollMonth, OldValues, NewValues, Notes)
                  VALUES(@ts, @admin, @action, @tbl, @rid, @eid, @amt, @yr, @mo, @ov, @nv, @notes)",
                new SQLiteParameter("@ts",     DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")),
                new SQLiteParameter("@admin",  admin ?? "System"),
                new SQLiteParameter("@action", action),
                new SQLiteParameter("@tbl",    (object)tableName ?? DBNull.Value),
                new SQLiteParameter("@rid",    recordId.HasValue ? (object)recordId.Value : DBNull.Value),
                new SQLiteParameter("@eid",    employeeId.HasValue ? (object)employeeId.Value : DBNull.Value),
                new SQLiteParameter("@amt",    amount.HasValue ? (object)amount.Value : DBNull.Value),
                new SQLiteParameter("@yr",     year.HasValue ? (object)year.Value : DBNull.Value),
                new SQLiteParameter("@mo",     month.HasValue ? (object)month.Value : DBNull.Value),
                new SQLiteParameter("@ov",     (object)oldValues ?? DBNull.Value),
                new SQLiteParameter("@nv",     (object)newValues ?? DBNull.Value),
                new SQLiteParameter("@notes",  (object)notes ?? DBNull.Value));
        }

        /// <summary>Logs an audit entry using an existing connection (for use inside transactions).</summary>
        public static void LogAudit(SQLiteConnection conn, string action, string tableName, int? recordId,
            int? employeeId, double? amount, int? year, int? month,
            string oldValues, string newValues, string notes, string admin = "System")
        {
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"INSERT INTO AuditTrail (Timestamp, AdminUser, Action, TableName, RecordId,
                  EmployeeId, Amount, PayrollYear, PayrollMonth, OldValues, NewValues, Notes)
                  VALUES(@ts, @admin, @action, @tbl, @rid, @eid, @amt, @yr, @mo, @ov, @nv, @notes)", conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@ts",     DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")));
                cmd.Parameters.Add(new SQLiteParameter("@admin",  admin ?? "System"));
                cmd.Parameters.Add(new SQLiteParameter("@action", action));
                cmd.Parameters.Add(new SQLiteParameter("@tbl",    (object)tableName ?? DBNull.Value));
                cmd.Parameters.Add(new SQLiteParameter("@rid",    recordId.HasValue ? (object)recordId.Value : DBNull.Value));
                cmd.Parameters.Add(new SQLiteParameter("@eid",    employeeId.HasValue ? (object)employeeId.Value : DBNull.Value));
                cmd.Parameters.Add(new SQLiteParameter("@amt",    amount.HasValue ? (object)amount.Value : DBNull.Value));
                cmd.Parameters.Add(new SQLiteParameter("@yr",     year.HasValue ? (object)year.Value : DBNull.Value));
                cmd.Parameters.Add(new SQLiteParameter("@mo",     month.HasValue ? (object)month.Value : DBNull.Value));
                cmd.Parameters.Add(new SQLiteParameter("@ov",     (object)oldValues ?? DBNull.Value));
                cmd.Parameters.Add(new SQLiteParameter("@nv",     (object)newValues ?? DBNull.Value));
                cmd.Parameters.Add(new SQLiteParameter("@notes",  (object)notes ?? DBNull.Value));
                cmd.ExecuteNonQuery();
            }
        }

        // ================================================================
        //  SEED TEST DATA (Dev Mode)
        // ================================================================
        /// <summary>
        /// Seeds the database with comprehensive test data for development:
        /// departments, positions, bank names, persons, employees,
        /// payroll categories (allowances, deductions, bonuses, personal relief),
        /// and employee-category assignments.
        /// </summary>
        public static void SeedTestData()
        {
            using (SQLiteConnection conn = GetConnection())
            using (SQLiteTransaction tx = conn.BeginTransaction())
            {
                // ── Departments ──────────────────────────────
                string[] depts = { "Administration", "Finance", "Human Resources", "Operations", "IT", "Pastoral", "Outreach" };
                foreach (string d in depts)
                    ExecP(conn, "INSERT OR IGNORE INTO Departments (Name) VALUES(@n)", new SQLiteParameter("@n", d));

                // ── Positions ────────────────────────────────
                string[] positions = { "Senior Pastor", "Associate Pastor", "Administrator", "Accountant",
                    "HR Officer", "Driver", "Secretary", "IT Support", "Cleaner", "Security Guard",
                    "Worship Leader", "Youth Pastor", "Deacon", "Office Assistant",
                    "Choir Director", "Sunday School Teacher", "Finance Manager", "Property Manager",
                    "Media Officer", "Counselor", "Outreach Coordinator", "Children's Pastor",
                    "Women's Ministry Leader", "Men's Ministry Leader", "Events Coordinator",
                    "IT Manager", "Cashier", "Data Entry Clerk", "Receptionist",
                    "Maintenance Technician", "Watchman" };
                foreach (string p in positions)
                    ExecP(conn, "INSERT OR IGNORE INTO Positions (Name) VALUES(@n)", new SQLiteParameter("@n", p));

                // ── Bank Names ───────────────────────────────
                string[] banks = { "Equity Bank", "KCB Bank", "Co-operative Bank", "ABSA Bank",
                    "Standard Chartered", "NCBA Bank", "Family Bank", "I&M Bank" };
                foreach (string b in banks)
                    ExecP(conn, "INSERT OR IGNORE INTO BankNames (Name) VALUES(@n)", new SQLiteParameter("@n", b));

                // ── Look up IDs for linking ──────────────────
                // Build dept/pos/bank ID maps
                System.Collections.Generic.Dictionary<string, int> deptMap = LoadIdMap(conn, "Departments");
                System.Collections.Generic.Dictionary<string, int> posMap  = LoadIdMap(conn, "Positions");
                System.Collections.Generic.Dictionary<string, int> bankMap = LoadIdMap(conn, "BankNames");

                // ── Persons ──────────────────────────────────
                // Each: Name, Gender, Phone, NationalId, PostalAddress, Location, Email, MaritalStatus
                string[][] personData = {
                    new[]{ "John Kamau Njoroge",    "Male",   "0722100200", "12345678", "P.O. Box 100, Nairobi",   "Nairobi",   "john.kamau@email.com",    "Married" },
                    new[]{ "Mary Wanjiku Maina",    "Female", "0733200300", "23456789", "P.O. Box 200, Nairobi",   "Nairobi",   "mary.wanjiku@email.com",  "Single" },
                    new[]{ "Peter Omondi Otieno",   "Male",   "0711300400", "34567890", "P.O. Box 300, Kisumu",    "Kisumu",    "peter.omondi@email.com",  "Married" },
                    new[]{ "Grace Akinyi Odhiambo", "Female", "0700400500", "45678901", "P.O. Box 400, Mombasa",   "Mombasa",   "grace.akinyi@email.com",  "Single" },
                    new[]{ "James Mwangi Kariuki",  "Male",   "0722500600", "56789012", "P.O. Box 500, Nakuru",    "Nakuru",    "james.mwangi@email.com",  "Married" },
                    new[]{ "Faith Njeri Waithaka",  "Female", "0733600700", "67890123", "P.O. Box 600, Eldoret",   "Eldoret",   "faith.njeri@email.com",   "Married" },
                    new[]{ "David Kipchoge Korir",  "Male",   "0711700800", "78901234", "P.O. Box 700, Nairobi",   "Nairobi",   "david.kipchoge@email.com","Single" },
                    new[]{ "Sarah Chebet Rotich",   "Female", "0700800900", "89012345", "P.O. Box 800, Nairobi",   "Nairobi",   "sarah.chebet@email.com",  "Married" },
                    new[]{ "Daniel Mutiso Kioko",   "Male",   "0722900100", "90123456", "P.O. Box 900, Machakos",  "Machakos",  "daniel.mutiso@email.com", "Single" },
                    new[]{ "Ann Muthoni Gitonga",   "Female", "0733100200", "01234567", "P.O. Box 1000, Thika",    "Thika",     "ann.muthoni@email.com",   "Married" },
                    new[]{ "Samuel Onyango Were",   "Male",   "0711200300", "11223344", "P.O. Box 1100, Nairobi",  "Nairobi",   "samuel.onyango@email.com","Married" },
                    new[]{ "Elizabeth Wambui Mugo", "Female", "0700300400", "22334455", "P.O. Box 1200, Nyeri",    "Nyeri",     "elizabeth.wambui@email.com","Single" },
                    new[]{ "Joseph Kibet Langat",   "Male",   "0722400500", "33445566", "P.O. Box 1300, Kericho",  "Kericho",   "joseph.kibet@email.com",  "Married" },
                    new[]{ "Ruth Wangari Ndung'u",  "Female", "0733500600", "44556677", "P.O. Box 1400, Nairobi",  "Nairobi",   "ruth.wangari@email.com",  "Single" },
                    new[]{ "Michael Barasa Wafula",        "Male",   "0711600700", "55667788", "P.O. Box 1500, Bungoma",  "Bungoma",   "michael.barasa@email.com",        "Married" },
                    // ── additional 45 persons (indices 15–59) ──
                    new[]{ "Thomas Ochieng Obiero",        "Male",   "0722600800", "32405671", "P.O. Box 1600, Nairobi",   "Nairobi",   "thomas.ochieng@email.com",        "Married" },
                    new[]{ "Agnes Kamene Mutua",           "Female", "0733700900", "28956743", "P.O. Box 1700, Machakos",  "Machakos",  "agnes.kamene@email.com",          "Single"  },
                    new[]{ "Charles Ndegwa Kamau",         "Male",   "0711800100", "37654821", "P.O. Box 1800, Nairobi",   "Nairobi",   "charles.ndegwa@email.com",        "Married" },
                    new[]{ "Esther Nyambura Mwangi",       "Female", "0700900200", "29847653", "P.O. Box 1900, Nyeri",     "Nyeri",     "esther.nyambura@email.com",       "Single"  },
                    new[]{ "Benjamin Otieno Odhiambo",     "Male",   "0722001300", "31276854", "P.O. Box 2000, Kisumu",    "Kisumu",    "benjamin.otieno@email.com",       "Married" },
                    new[]{ "Lydia Achieng Oloo",           "Female", "0733101400", "25643987", "P.O. Box 2100, Kisumu",    "Kisumu",    "lydia.achieng@email.com",         "Single"  },
                    new[]{ "Nathan Kipkurui Bett",         "Male",   "0711201500", "34521678", "P.O. Box 2200, Eldoret",   "Eldoret",   "nathan.kipkurui@email.com",       "Married" },
                    new[]{ "Christine Wanjiru Kimani",     "Female", "0700301600", "27895432", "P.O. Box 2300, Nairobi",   "Nairobi",   "christine.wanjiru@email.com",     "Married" },
                    new[]{ "Elijah Maina Njeru",           "Male",   "0722401700", "36741295", "P.O. Box 2400, Embu",      "Embu",      "elijah.maina@email.com",          "Single"  },
                    new[]{ "Dorcas Nafula Wekesa",         "Female", "0733501800", "28634571", "P.O. Box 2500, Kakamega",  "Kakamega",  "dorcas.nafula@email.com",         "Married" },
                    new[]{ "Stephen Kamau Mwangi",         "Male",   "0711601900", "30456892", "P.O. Box 2600, Nairobi",   "Nairobi",   "stephen.kamau@email.com",         "Married" },
                    new[]{ "Naomi Jeptoo Sang",            "Female", "0700702000", "24578136", "P.O. Box 2700, Kericho",   "Kericho",   "naomi.jeptoo@email.com",          "Single"  },
                    new[]{ "Joshua Omondi Onyango",        "Male",   "0722802100", "35892467", "P.O. Box 2800, Kisumu",    "Kisumu",    "joshua.omondi@email.com",         "Married" },
                    new[]{ "Deborah Wangui Kamau",         "Female", "0733902200", "27346195", "P.O. Box 2900, Nairobi",   "Nairobi",   "deborah.wangui@email.com",        "Single"  },
                    new[]{ "Philip Kiptoo Chelimo",        "Male",   "0711002300", "33765482", "P.O. Box 3000, Eldoret",   "Eldoret",   "philip.kiptoo@email.com",         "Married" },
                    new[]{ "Martha Njoki Ngugi",           "Female", "0700102400", "26489173", "P.O. Box 3100, Nyeri",     "Nyeri",     "martha.njoki@email.com",          "Single"  },
                    new[]{ "Isaac Oduya Okeyo",            "Male",   "0722202500", "38127564", "P.O. Box 3200, Kisumu",    "Kisumu",    "isaac.oduya@email.com",           "Married" },
                    new[]{ "Tabitha Auma Odhiambo",        "Female", "0733302600", "25731846", "P.O. Box 3300, Kisumu",    "Kisumu",    "tabitha.auma@email.com",          "Single"  },
                    new[]{ "Andrew Kimani Njoroge",        "Male",   "0711402700", "32846715", "P.O. Box 3400, Nairobi",   "Nairobi",   "andrew.kimani@email.com",         "Married" },
                    new[]{ "Priscilla Wanjiku Githinji",   "Female", "0700502800", "27156483", "P.O. Box 3500, Nairobi",   "Nairobi",   "priscilla.wanjiku@email.com",     "Married" },
                    new[]{ "Emmanuel Baraka Mutua",        "Male",   "0722602900", "36245817", "P.O. Box 3600, Machakos",  "Machakos",  "emmanuel.baraka@email.com",       "Single"  },
                    new[]{ "Mercy Cherotich Koech",        "Female", "0733703000", "25438726", "P.O. Box 3700, Kericho",   "Kericho",   "mercy.cherotich@email.com",       "Married" },
                    new[]{ "George Mwenda Mbuthi",         "Male",   "0711803100", "34572618", "P.O. Box 3800, Meru",      "Meru",      "george.mwenda@email.com",         "Married" },
                    new[]{ "Rebecca Wanjiku Thande",       "Female", "0700903200", "29168354", "P.O. Box 3900, Nairobi",   "Nairobi",   "rebecca.wanjiku@email.com",       "Single"  },
                    new[]{ "Caleb Otieno Auma",            "Male",   "0722003300", "37482156", "P.O. Box 4000, Kisumu",    "Kisumu",    "caleb.otieno@email.com",          "Married" },
                    new[]{ "Winnie Njeri Kariuki",         "Female", "0733103400", "25916473", "P.O. Box 4100, Nairobi",   "Nairobi",   "winnie.njeri@email.com",          "Single"  },
                    new[]{ "Timothy Kipchoge Sawe",        "Male",   "0711203500", "31674528", "P.O. Box 4200, Eldoret",   "Eldoret",   "timothy.kipchoge@email.com",      "Married" },
                    new[]{ "Gladys Moraa Mosomi",          "Female", "0700303600", "28435167", "P.O. Box 4300, Kisii",     "Kisii",     "gladys.moraa@email.com",          "Married" },
                    new[]{ "Robert Mwangi Kamau",          "Male",   "0722403700", "36158274", "P.O. Box 4400, Nairobi",   "Nairobi",   "robert.mwangi@email.com",         "Single"  },
                    new[]{ "Purity Wangari Muigai",        "Female", "0733503800", "27643895", "P.O. Box 4500, Nairobi",   "Nairobi",   "purity.wangari@email.com",        "Married" },
                    new[]{ "Vincent Kiprotich Lagat",      "Male",   "0711603900", "34897562", "P.O. Box 4600, Eldoret",   "Eldoret",   "vincent.kiprotich@email.com",     "Single"  },
                    new[]{ "Judith Akinyi Otieno",         "Female", "0700704000", "26175348", "P.O. Box 4700, Kisumu",    "Kisumu",    "judith.akinyi@email.com",         "Married" },
                    new[]{ "Christopher Ndungu Njoroge",   "Male",   "0722804100", "35624817", "P.O. Box 4800, Nairobi",   "Nairobi",   "christopher.ndungu@email.com",    "Married" },
                    new[]{ "Florence Wambua Mutinda",      "Female", "0733904200", "29483176", "P.O. Box 4900, Machakos",  "Machakos",  "florence.wambua@email.com",       "Single"  },
                    new[]{ "Dennis Ochieng Omondi",        "Male",   "0711004300", "38256149", "P.O. Box 5000, Kisumu",    "Kisumu",    "dennis.ochieng@email.com",        "Married" },
                    new[]{ "Carolyne Chebet Mutai",        "Female", "0700104400", "27614835", "P.O. Box 5100, Eldoret",   "Eldoret",   "carolyne.chebet@email.com",       "Married" },
                    new[]{ "Fredrick Waweru Kamau",        "Male",   "0722204500", "33492678", "P.O. Box 5200, Nairobi",   "Nairobi",   "fredrick.waweru@email.com",       "Single"  },
                    new[]{ "Hellen Mwikali Kioko",         "Female", "0733304600", "26957341", "P.O. Box 5300, Machakos",  "Machakos",  "hellen.mwikali@email.com",        "Married" },
                    new[]{ "Patrick Omondi Oluoch",        "Male",   "0711404700", "35178426", "P.O. Box 5400, Kisumu",    "Kisumu",    "patrick.omondi@email.com",        "Married" },
                    new[]{ "Jacinta Njeri Mwangi",         "Female", "0700504800", "28374951", "P.O. Box 5500, Nairobi",   "Nairobi",   "jacinta.njeri@email.com",         "Single"  },
                    new[]{ "Albert Korir Kiprop",          "Male",   "0722604900", "37296814", "P.O. Box 5600, Eldoret",   "Eldoret",   "albert.korir@email.com",          "Married" },
                    new[]{ "Magdalene Wanjiku Mugo",       "Female", "0733705000", "24685173", "P.O. Box 5700, Nairobi",   "Nairobi",   "magdalene.wanjiku@email.com",     "Single"  },
                    new[]{ "Leonard Otieno Awuor",         "Male",   "0711805100", "36914527", "P.O. Box 5800, Kisumu",    "Kisumu",    "leonard.otieno@email.com",        "Married" },
                    new[]{ "Roselyn Cherop Biwott",        "Female", "0700905200", "28547396", "P.O. Box 5900, Eldoret",   "Eldoret",   "roselyn.cherop@email.com",        "Married" },
                    new[]{ "Solomon Mwangi Gitonga",       "Male",   "0722005300", "35261748", "P.O. Box 6000, Nairobi",   "Nairobi",   "solomon.mwangi@email.com",        "Single"  }
                };

                System.Collections.Generic.List<int> personIds = new System.Collections.Generic.List<int>();
                string today = DateTime.Now.ToString("yyyy-MM-dd");

                foreach (string[] pd in personData)
                {
                    // Check if person with this NationalId already exists
                    object existing = null;
                    using (SQLiteCommand chk = new SQLiteCommand(
                        "SELECT Id FROM Persons WHERE NationalId=@nid", conn))
                    {
                        chk.Parameters.Add(new SQLiteParameter("@nid", pd[3]));
                        existing = chk.ExecuteScalar();
                    }

                    if (existing != null && existing != System.DBNull.Value)
                    {
                        personIds.Add(Convert.ToInt32(existing));
                        continue;
                    }

                    ExecP(conn,
                        @"INSERT INTO Persons (PersonName,RegistrationDate,Gender,PhoneNo,NationalId,
                          PostalAddress,Location,Email,MaritalStatus,BriefNotes,Discontinued)
                          VALUES(@name,@date,@gender,@phone,@nid,@addr,@loc,@email,@marital,'Seeded test data',0)",
                        new SQLiteParameter("@name",    pd[0]),
                        new SQLiteParameter("@date",    today),
                        new SQLiteParameter("@gender",  pd[1]),
                        new SQLiteParameter("@phone",   pd[2]),
                        new SQLiteParameter("@nid",     pd[3]),
                        new SQLiteParameter("@addr",    pd[4]),
                        new SQLiteParameter("@loc",     pd[5]),
                        new SQLiteParameter("@email",   pd[6]),
                        new SQLiteParameter("@marital", pd[7]));

                    using (SQLiteCommand cmd = new SQLiteCommand("SELECT last_insert_rowid()", conn))
                        personIds.Add(Convert.ToInt32(cmd.ExecuteScalar()));
                }

                // ── Employees (12 of 15 persons become employees) ──
                // PersonIdx, StaffNo, DeptKey, PosKey, BasicSalary, NssfNo, PinNo, BankKey, BankAcc, ShifNo, NhifNo, Status, IsResident
                object[][] empData = {
                    new object[]{ 0,  "EMP001", "Administration",  "Senior Pastor",    85000,  "NSSF-001", "A001234567P", "Equity Bank",       "0011223344", "SHIF-001", "NHIF-001", "Active",   1 },
                    new object[]{ 1,  "EMP002", "Finance",         "Accountant",       55000,  "NSSF-002", "A002345678Q", "KCB Bank",          "0022334455", "SHIF-002", "NHIF-002", "Active",   1 },
                    new object[]{ 2,  "EMP003", "Operations",      "Driver",           28000,  "NSSF-003", "A003456789R", "Co-operative Bank", "0033445566", "SHIF-003", "NHIF-003", "Active",   1 },
                    new object[]{ 3,  "EMP004", "Human Resources", "HR Officer",       48000,  "NSSF-004", "A004567890S", "ABSA Bank",         "0044556677", "SHIF-004", "NHIF-004", "Active",   1 },
                    new object[]{ 4,  "EMP005", "Administration",  "Administrator",    62000,  "NSSF-005", "A005678901T", "Standard Chartered","0055667788", "SHIF-005", "NHIF-005", "Active",   1 },
                    new object[]{ 5,  "EMP006", "Pastoral",        "Associate Pastor", 70000,  "NSSF-006", "A006789012U", "NCBA Bank",         "0066778899", "SHIF-006", "NHIF-006", "Active",   1 },
                    new object[]{ 6,  "EMP007", "IT",              "IT Support",       45000,  "NSSF-007", "A007890123V", "Equity Bank",       "0077889900", "SHIF-007", "NHIF-007", "Active",   1 },
                    new object[]{ 7,  "EMP008", "Administration",  "Secretary",        32000,  "NSSF-008", "A008901234W", "Family Bank",       "0088990011", "SHIF-008", "NHIF-008", "Active",   1 },
                    new object[]{ 8,  "EMP009", "Operations",      "Security Guard",   22000,  "NSSF-009", "A009012345X", "KCB Bank",          "0099001122", "SHIF-009", "NHIF-009", "Active",   1 },
                    new object[]{ 9,  "EMP010", "Operations",      "Cleaner",          18000,  "NSSF-010", "A010123456Y", "Co-operative Bank", "0100112233", "SHIF-010", "NHIF-010", "Active",   1 },
                    new object[]{ 10, "EMP011", "Pastoral",        "Worship Leader",   38000,  "NSSF-011", "A011234567Z", "I&M Bank",          "0111223344", "SHIF-011", "NHIF-011", "Active",   1 },
                    new object[]{ 11, "EMP012", "Outreach",        "Youth Pastor",              42000,  "NSSF-012", "A012345678A", "ABSA Bank",         "0122334455", "SHIF-012", "NHIF-012", "Inactive", 0 },
                    // ── additional 48 employees for persons 12–59 ──
                    new object[]{ 12, "EMP013", "Finance",         "Finance Manager",           72000,  "NSSF-013", "A013456789B", "Standard Chartered","0130001122", "SHIF-013", "NHIF-013", "Active",   1 },
                    new object[]{ 13, "EMP014", "Administration",  "Receptionist",              28000,  "NSSF-014", "A014567890C", "Equity Bank",       "0140001122", "SHIF-014", "NHIF-014", "Active",   1 },
                    new object[]{ 14, "EMP015", "Pastoral",        "Choir Director",            36000,  "NSSF-015", "A015678901D", "KCB Bank",          "0150001122", "SHIF-015", "NHIF-015", "Active",   1 },
                    new object[]{ 15, "EMP016", "Operations",      "Watchman",                  20000,  "NSSF-016", "A016789012E", "Co-operative Bank", "0160001122", "SHIF-016", "NHIF-016", "Active",   1 },
                    new object[]{ 16, "EMP017", "Administration",  "Office Assistant",          24000,  "NSSF-017", "A017890123F", "Family Bank",       "0170001122", "SHIF-017", "NHIF-017", "Active",   1 },
                    new object[]{ 17, "EMP018", "IT",              "IT Manager",                58000,  "NSSF-018", "A018901234G", "Equity Bank",       "0180001122", "SHIF-018", "NHIF-018", "Active",   1 },
                    new object[]{ 18, "EMP019", "Human Resources", "HR Officer",                46000,  "NSSF-019", "A019012345H", "KCB Bank",          "0190001122", "SHIF-019", "NHIF-019", "Active",   1 },
                    new object[]{ 19, "EMP020", "Outreach",        "Outreach Coordinator",      40000,  "NSSF-020", "A020123456I", "ABSA Bank",         "0200001122", "SHIF-020", "NHIF-020", "Active",   1 },
                    new object[]{ 20, "EMP021", "Pastoral",        "Women's Ministry Leader",   38000,  "NSSF-021", "A021234567J", "NCBA Bank",         "0210001122", "SHIF-021", "NHIF-021", "Active",   1 },
                    new object[]{ 21, "EMP022", "Operations",      "Maintenance Technician",    25000,  "NSSF-022", "A022345678K", "Co-operative Bank", "0220001122", "SHIF-022", "NHIF-022", "Active",   1 },
                    new object[]{ 22, "EMP023", "Administration",  "Data Entry Clerk",          26000,  "NSSF-023", "A023456789L", "Family Bank",       "0230001122", "SHIF-023", "NHIF-023", "Active",   1 },
                    new object[]{ 23, "EMP024", "Pastoral",        "Men's Ministry Leader",     38000,  "NSSF-024", "A024567890M", "I&M Bank",          "0240001122", "SHIF-024", "NHIF-024", "Active",   1 },
                    new object[]{ 24, "EMP025", "Finance",         "Cashier",                   30000,  "NSSF-025", "A025678901N", "Equity Bank",       "0250001122", "SHIF-025", "NHIF-025", "Active",   1 },
                    new object[]{ 25, "EMP026", "Operations",      "Driver",                    28000,  "NSSF-026", "A026789012O", "KCB Bank",          "0260001122", "SHIF-026", "NHIF-026", "Active",   1 },
                    new object[]{ 26, "EMP027", "Human Resources", "Secretary",                 30000,  "NSSF-027", "A027890123P", "ABSA Bank",         "0270001122", "SHIF-027", "NHIF-027", "Active",   1 },
                    new object[]{ 27, "EMP028", "Pastoral",        "Deacon",                    32000,  "NSSF-028", "A028901234Q", "Standard Chartered","0280001122", "SHIF-028", "NHIF-028", "Active",   1 },
                    new object[]{ 28, "EMP029", "Pastoral",        "Sunday School Teacher",     28000,  "NSSF-029", "A029012345R", "NCBA Bank",         "0290001122", "SHIF-029", "NHIF-029", "Active",   1 },
                    new object[]{ 29, "EMP030", "Operations",      "Security Guard",            22000,  "NSSF-030", "A030123456S", "Co-operative Bank", "0300001122", "SHIF-030", "NHIF-030", "Active",   1 },
                    new object[]{ 30, "EMP031", "Administration",  "Office Assistant",          24000,  "NSSF-031", "A031234567T", "Family Bank",       "0310001122", "SHIF-031", "NHIF-031", "Active",   1 },
                    new object[]{ 31, "EMP032", "IT",              "IT Support",                43000,  "NSSF-032", "A032345678U", "Equity Bank",       "0320001122", "SHIF-032", "NHIF-032", "Active",   1 },
                    new object[]{ 32, "EMP033", "Pastoral",        "Children's Pastor",         36000,  "NSSF-033", "A033456789V", "KCB Bank",          "0330001122", "SHIF-033", "NHIF-033", "Active",   1 },
                    new object[]{ 33, "EMP034", "Finance",         "Accountant",                52000,  "NSSF-034", "A034567890W", "ABSA Bank",         "0340001122", "SHIF-034", "NHIF-034", "Active",   1 },
                    new object[]{ 34, "EMP035", "Outreach",        "Youth Pastor",              40000,  "NSSF-035", "A035678901X", "I&M Bank",          "0350001122", "SHIF-035", "NHIF-035", "Active",   1 },
                    new object[]{ 35, "EMP036", "Administration",  "Events Coordinator",        35000,  "NSSF-036", "A036789012Y", "NCBA Bank",         "0360001122", "SHIF-036", "NHIF-036", "Active",   1 },
                    new object[]{ 36, "EMP037", "Pastoral",        "Counselor",                 42000,  "NSSF-037", "A037890123Z", "Standard Chartered","0370001122", "SHIF-037", "NHIF-037", "Active",   1 },
                    new object[]{ 37, "EMP038", "Operations",      "Property Manager",          45000,  "NSSF-038", "A038901234A", "Equity Bank",       "0380001122", "SHIF-038", "NHIF-038", "Active",   1 },
                    new object[]{ 38, "EMP039", "Finance",         "Cashier",                   30000,  "NSSF-039", "A039012345B", "KCB Bank",          "0390001122", "SHIF-039", "NHIF-039", "Active",   1 },
                    new object[]{ 39, "EMP040", "IT",              "IT Support",                44000,  "NSSF-040", "A040123456C", "Co-operative Bank", "0400001122", "SHIF-040", "NHIF-040", "Active",   1 },
                    new object[]{ 40, "EMP041", "Human Resources", "HR Officer",                47000,  "NSSF-041", "A041234567D", "ABSA Bank",         "0410001122", "SHIF-041", "NHIF-041", "Active",   1 },
                    new object[]{ 41, "EMP042", "Pastoral",        "Associate Pastor",          65000,  "NSSF-042", "A042345678E", "Equity Bank",       "0420001122", "SHIF-042", "NHIF-042", "Active",   1 },
                    new object[]{ 42, "EMP043", "Administration",  "Secretary",                 31000,  "NSSF-043", "A043456789F", "KCB Bank",          "0430001122", "SHIF-043", "NHIF-043", "Active",   1 },
                    new object[]{ 43, "EMP044", "Operations",      "Driver",                    27000,  "NSSF-044", "A044567890G", "Family Bank",       "0440001122", "SHIF-044", "NHIF-044", "Active",   1 },
                    new object[]{ 44, "EMP045", "Pastoral",        "Worship Leader",            37000,  "NSSF-045", "A045678901H", "NCBA Bank",         "0450001122", "SHIF-045", "NHIF-045", "Active",   1 },
                    new object[]{ 45, "EMP046", "Outreach",        "Outreach Coordinator",      38000,  "NSSF-046", "A046789012I", "Standard Chartered","0460001122", "SHIF-046", "NHIF-046", "Active",   1 },
                    new object[]{ 46, "EMP047", "Finance",         "Cashier",                   29000,  "NSSF-047", "A047890123J", "Co-operative Bank", "0470001122", "SHIF-047", "NHIF-047", "Active",   1 },
                    new object[]{ 47, "EMP048", "Operations",      "Maintenance Technician",    24000,  "NSSF-048", "A048901234K", "ABSA Bank",         "0480001122", "SHIF-048", "NHIF-048", "Active",   1 },
                    new object[]{ 48, "EMP049", "Administration",  "Receptionist",              27000,  "NSSF-049", "A049012345L", "I&M Bank",          "0490001122", "SHIF-049", "NHIF-049", "Active",   1 },
                    new object[]{ 49, "EMP050", "IT",              "Media Officer",             35000,  "NSSF-050", "A050123456M", "Equity Bank",       "0500001122", "SHIF-050", "NHIF-050", "Active",   1 },
                    new object[]{ 50, "EMP051", "Administration",  "Office Assistant",          23000,  "NSSF-051", "A051234567N", "KCB Bank",          "0510001122", "SHIF-051", "NHIF-051", "Active",   1 },
                    new object[]{ 51, "EMP052", "Operations",      "Security Guard",            22000,  "NSSF-052", "A052345678O", "Co-operative Bank", "0520001122", "SHIF-052", "NHIF-052", "Active",   1 },
                    new object[]{ 52, "EMP053", "Pastoral",        "Sunday School Teacher",     27000,  "NSSF-053", "A053456789P", "ABSA Bank",         "0530001122", "SHIF-053", "NHIF-053", "Active",   1 },
                    new object[]{ 53, "EMP054", "Finance",         "Accountant",                50000,  "NSSF-054", "A054567890Q", "NCBA Bank",         "0540001122", "SHIF-054", "NHIF-054", "Active",   1 },
                    new object[]{ 54, "EMP055", "Pastoral",        "Women's Ministry Leader",   36000,  "NSSF-055", "A055678901R", "Standard Chartered","0550001122", "SHIF-055", "NHIF-055", "Active",   1 },
                    new object[]{ 55, "EMP056", "Operations",      "Watchman",                  19000,  "NSSF-056", "A056789012S", "Family Bank",       "0560001122", "SHIF-056", "NHIF-056", "Active",   1 },
                    new object[]{ 56, "EMP057", "Administration",  "Data Entry Clerk",          25000,  "NSSF-057", "A057890123T", "I&M Bank",          "0570001122", "SHIF-057", "NHIF-057", "Active",   1 },
                    new object[]{ 57, "EMP058", "Pastoral",        "Deacon",                    31000,  "NSSF-058", "A058901234U", "Equity Bank",       "0580001122", "SHIF-058", "NHIF-058", "Active",   1 },
                    new object[]{ 58, "EMP059", "Human Resources", "HR Officer",                45000,  "NSSF-059", "A059012345V", "KCB Bank",          "0590001122", "SHIF-059", "NHIF-059", "Active",   1 },
                    new object[]{ 59, "EMP060", "Operations",      "Cleaner",                   18000,  "NSSF-060", "A060123456W", "Co-operative Bank", "0600001122", "SHIF-060", "NHIF-060", "Active",   1 }
                };

                System.Collections.Generic.List<int> empIds = new System.Collections.Generic.List<int>();
                string empDate = "2024-01-15";

                foreach (object[] ed in empData)
                {
                    int personIdx = Convert.ToInt32(ed[0]);
                    if (personIdx >= personIds.Count) continue;
                    int personId = personIds[personIdx];

                    // Check if employee already exists for this person
                    object existingEmp = null;
                    using (SQLiteCommand chk = new SQLiteCommand(
                        "SELECT Id FROM Employees WHERE PersonId=@pid", conn))
                    {
                        chk.Parameters.Add(new SQLiteParameter("@pid", personId));
                        existingEmp = chk.ExecuteScalar();
                    }
                    if (existingEmp != null && existingEmp != System.DBNull.Value)
                    {
                        empIds.Add(Convert.ToInt32(existingEmp));
                        continue;
                    }

                    int deptId = deptMap.ContainsKey(ed[2].ToString()) ? deptMap[ed[2].ToString()] : 0;
                    int posId  = posMap.ContainsKey(ed[3].ToString())  ? posMap[ed[3].ToString()]  : 0;
                    int bankId = bankMap.ContainsKey(ed[7].ToString()) ? bankMap[ed[7].ToString()] : 0;

                    ExecP(conn,
                        @"INSERT INTO Employees (PersonId,DateEmployed,StaffNo,DepartmentId,PositionId,
                          NssfNo,PinNo,BankAccNo,BankNameId,ShifNo,NhifNo,ReportsTo,BriefNotes,
                          BasicSalary,IsResident,EmployeeStatus)
                          VALUES(@pid,@de,@sno,@did,@posid,@nssf,@pin,@bacc,@bid,@shif,@nhif,NULL,
                          'Seeded test data',@sal,@res,@st)",
                        new SQLiteParameter("@pid",   personId),
                        new SQLiteParameter("@de",    empDate),
                        new SQLiteParameter("@sno",   ed[1]),
                        new SQLiteParameter("@did",   deptId > 0 ? (object)deptId : System.DBNull.Value),
                        new SQLiteParameter("@posid", posId > 0  ? (object)posId  : System.DBNull.Value),
                        new SQLiteParameter("@nssf",  ed[5].ToString()),
                        new SQLiteParameter("@pin",   ed[6].ToString()),
                        new SQLiteParameter("@bacc",  ed[8].ToString()),
                        new SQLiteParameter("@bid",   bankId > 0 ? (object)bankId : System.DBNull.Value),
                        new SQLiteParameter("@shif",  ed[9].ToString()),
                        new SQLiteParameter("@nhif",  ed[10].ToString()),
                        new SQLiteParameter("@sal",   Convert.ToDouble(ed[4])),
                        new SQLiteParameter("@res",   Convert.ToInt32(ed[12])),
                        new SQLiteParameter("@st",    ed[11].ToString()));

                    using (SQLiteCommand cmd = new SQLiteCommand("SELECT last_insert_rowid()", conn))
                        empIds.Add(Convert.ToInt32(cmd.ExecuteScalar()));
                }

                // ── Payroll Categories ───────────────────────
                // Allowances
                string[][] allowances = {
                    new[]{ "Allowance", "House allow",    "5000",  "1", "0" },
                    new[]{ "Allowance", "Leave allow",    "2000",  "1", "0" },
                    new[]{ "Allowance", "Med allow",      "3000",  "1", "0" },
                    new[]{ "Allowance", "Transport allow","1500",  "0", "0" },
                    new[]{ "Allowance", "Airtime allow",  "1000",  "0", "0" }
                };
                // Deductions
                string[][] deductions = {
                    new[]{ "Deduction", "Advance Salary",       "0",    "0", "0" },
                    new[]{ "Deduction", "Electricity & Water",  "500",  "0", "0" },
                    new[]{ "Deduction", "Loan",                 "0",    "0", "0" },
                    new[]{ "Deduction", "Staff union",          "200",  "0", "0" },
                    new[]{ "Deduction", "Welfare Fund",         "300",  "1", "0" }
                };
                // Bonuses
                string[][] bonuses = {
                    new[]{ "Bonus", "Christmas Bonus",   "5000",  "0", "0" },
                    new[]{ "Bonus", "Performance Bonus", "3000",  "0", "0" }
                };
                // Personal Relief
                string[][] reliefs = {
                    new[]{ "PersonalRelief", "Insurance Relief",   "1500", "0", "0" },
                    new[]{ "PersonalRelief", "Disability Exemption","0",   "0", "0" }
                };

                System.Collections.Generic.List<string[][]> allCats = new System.Collections.Generic.List<string[][]>();
                allCats.Add(allowances);
                allCats.Add(deductions);
                allCats.Add(bonuses);
                allCats.Add(reliefs);

                foreach (string[][] catGroup in allCats)
                {
                    foreach (string[] cat in catGroup)
                    {
                        // Check if category already exists
                        object existCat = null;
                        using (SQLiteCommand chk = new SQLiteCommand(
                            "SELECT Id FROM PayrollCategories WHERE CategoryType=@ct AND Name=@n", conn))
                        {
                            chk.Parameters.Add(new SQLiteParameter("@ct", cat[0]));
                            chk.Parameters.Add(new SQLiteParameter("@n",  cat[1]));
                            existCat = chk.ExecuteScalar();
                        }
                        if (existCat != null && existCat != System.DBNull.Value) continue;

                        ExecP(conn,
                            @"INSERT INTO PayrollCategories (CategoryType,Name,StartDate,EndDate,
                              PresumedValue,SelectedByDefault,Fixed,Discontinued)
                              VALUES(@ct,@n,@sd,NULL,@pv,@sd2,@fix,0)",
                            new SQLiteParameter("@ct",  cat[0]),
                            new SQLiteParameter("@n",   cat[1]),
                            new SQLiteParameter("@sd",  "2024-01-01"),
                            new SQLiteParameter("@pv",  double.Parse(cat[2])),
                            new SQLiteParameter("@sd2", int.Parse(cat[3])),
                            new SQLiteParameter("@fix", int.Parse(cat[4])));
                    }
                }

                // ── Employee ↔ Category Assignments ──────────
                // Assign allowances and deductions to employees with varied amounts
                // Get category IDs
                System.Collections.Generic.Dictionary<string, int> catIdMap = new System.Collections.Generic.Dictionary<string, int>();
                using (SQLiteCommand cmd = new SQLiteCommand("SELECT Id, Name FROM PayrollCategories", conn))
                using (SQLiteDataReader rdr = cmd.ExecuteReader())
                {
                    while (rdr.Read())
                        catIdMap[rdr["Name"].ToString()] = Convert.ToInt32(rdr["Id"]);
                }

                // Employee-specific overrides (varied amounts for realism)
                // Format: empIdx, categoryName, amount
                object[][] ecData = {
                    // House allowances (varied by salary level)
                    new object[]{ 0, "House allow",   15000 },  // Senior Pastor
                    new object[]{ 1, "House allow",   8000 },
                    new object[]{ 2, "House allow",   4000 },
                    new object[]{ 3, "House allow",   7000 },
                    new object[]{ 4, "House allow",   10000 },
                    new object[]{ 5, "House allow",   12000 },
                    new object[]{ 6, "House allow",   6000 },
                    new object[]{ 7, "House allow",   4500 },
                    new object[]{ 8, "House allow",   3000 },
                    new object[]{ 9, "House allow",   2500 },
                    new object[]{ 10,"House allow",   5000 },

                    // Transport allowances (some employees)
                    new object[]{ 0, "Transport allow", 5000 },
                    new object[]{ 1, "Transport allow", 3000 },
                    new object[]{ 4, "Transport allow", 4000 },
                    new object[]{ 5, "Transport allow", 3500 },
                    new object[]{ 6, "Transport allow", 2500 },

                    // Airtime (IT and admin)
                    new object[]{ 0, "Airtime allow", 2000 },
                    new object[]{ 4, "Airtime allow", 1500 },
                    new object[]{ 6, "Airtime allow", 1500 },

                    // Medical allowances
                    new object[]{ 0, "Med allow",   5000 },
                    new object[]{ 1, "Med allow",   3000 },
                    new object[]{ 4, "Med allow",   4000 },
                    new object[]{ 5, "Med allow",   4000 },

                    // Leave allowances
                    new object[]{ 0, "Leave allow",  3000 },
                    new object[]{ 1, "Leave allow",  2000 },
                    new object[]{ 4, "Leave allow",  2500 },

                    // Deduction assignments
                    new object[]{ 2, "Loan",               5000 },
                    new object[]{ 6, "Loan",               8000 },
                    new object[]{ 8, "Loan",               3000 },
                    new object[]{ 0, "Staff union",         500 },
                    new object[]{ 1, "Staff union",         500 },
                    new object[]{ 3, "Staff union",         500 },
                    new object[]{ 4, "Staff union",         500 },
                    new object[]{ 2, "Electricity & Water", 800 },
                    new object[]{ 7, "Electricity & Water", 600 },
                    new object[]{ 9, "Electricity & Water", 400 },
                    new object[]{ 1, "Advance Salary",     10000 },
                    new object[]{ 8, "Advance Salary",      5000 },
                    new object[]{ 3, "Welfare Fund",         500 },
                    new object[]{ 5, "Welfare Fund",         500 },
                    new object[]{ 10,"Welfare Fund",         300 },
                    // ── house allowances for employees 12–59 ──
                    new object[]{ 12, "House allow",  10000 },  // Finance Manager
                    new object[]{ 13, "House allow",   4000 },  // Receptionist
                    new object[]{ 14, "House allow",   5500 },  // Choir Director
                    new object[]{ 15, "House allow",   3000 },  // Watchman
                    new object[]{ 16, "House allow",   3500 },  // Office Assistant
                    new object[]{ 17, "House allow",   8000 },  // IT Manager
                    new object[]{ 18, "House allow",   6500 },  // HR Officer
                    new object[]{ 19, "House allow",   6000 },  // Outreach Coordinator
                    new object[]{ 20, "House allow",   5500 },  // Women's Ministry Leader
                    new object[]{ 21, "House allow",   3500 },  // Maintenance Technician
                    new object[]{ 22, "House allow",   3800 },  // Data Entry Clerk
                    new object[]{ 23, "House allow",   5500 },  // Men's Ministry Leader
                    new object[]{ 24, "House allow",   4500 },  // Cashier
                    new object[]{ 25, "House allow",   4000 },  // Driver
                    new object[]{ 26, "House allow",   4500 },  // Secretary (HR)
                    new object[]{ 27, "House allow",   4800 },  // Deacon
                    new object[]{ 28, "House allow",   4000 },  // Sunday School Teacher
                    new object[]{ 29, "House allow",   3000 },  // Security Guard
                    new object[]{ 30, "House allow",   3500 },  // Office Assistant
                    new object[]{ 31, "House allow",   6000 },  // IT Support
                    new object[]{ 32, "House allow",   5500 },  // Children's Pastor
                    new object[]{ 33, "House allow",   7500 },  // Accountant
                    new object[]{ 34, "House allow",   6000 },  // Youth Pastor
                    new object[]{ 35, "House allow",   5000 },  // Events Coordinator
                    new object[]{ 36, "House allow",   6000 },  // Counselor
                    new object[]{ 37, "House allow",   6500 },  // Property Manager
                    new object[]{ 38, "House allow",   4500 },  // Cashier
                    new object[]{ 39, "House allow",   6200 },  // IT Support
                    new object[]{ 40, "House allow",   6800 },  // HR Officer
                    new object[]{ 41, "House allow",  10000 },  // Associate Pastor
                    new object[]{ 42, "House allow",   4600 },  // Secretary
                    new object[]{ 43, "House allow",   3900 },  // Driver
                    new object[]{ 44, "House allow",   5400 },  // Worship Leader
                    new object[]{ 45, "House allow",   5800 },  // Outreach Coordinator
                    new object[]{ 46, "House allow",   4300 },  // Cashier
                    new object[]{ 47, "House allow",   3500 },  // Maintenance Technician
                    new object[]{ 48, "House allow",   4000 },  // Receptionist
                    new object[]{ 49, "House allow",   5000 },  // Media Officer
                    new object[]{ 50, "House allow",   3300 },  // Office Assistant
                    new object[]{ 51, "House allow",   3000 },  // Security Guard
                    new object[]{ 52, "House allow",   4000 },  // Sunday School Teacher
                    new object[]{ 53, "House allow",   7000 },  // Accountant
                    new object[]{ 54, "House allow",   5200 },  // Women's Ministry Leader
                    new object[]{ 55, "House allow",   2800 },  // Watchman
                    new object[]{ 56, "House allow",   3700 },  // Data Entry Clerk
                    new object[]{ 57, "House allow",   4700 },  // Deacon
                    new object[]{ 58, "House allow",   6500 },  // HR Officer
                    new object[]{ 59, "House allow",   2500 },  // Cleaner
                    // ── transport allowances for mobile/senior staff ──
                    new object[]{ 12, "Transport allow", 4000 },
                    new object[]{ 17, "Transport allow", 3500 },
                    new object[]{ 18, "Transport allow", 2500 },
                    new object[]{ 19, "Transport allow", 3000 },
                    new object[]{ 23, "Transport allow", 2500 },
                    new object[]{ 34, "Transport allow", 3000 },
                    new object[]{ 36, "Transport allow", 2500 },
                    new object[]{ 37, "Transport allow", 3500 },
                    new object[]{ 41, "Transport allow", 3500 },
                    new object[]{ 45, "Transport allow", 3000 },
                    new object[]{ 49, "Transport allow", 2000 },
                    // ── staff union memberships ──
                    new object[]{ 12, "Staff union", 500 },
                    new object[]{ 14, "Staff union", 300 },
                    new object[]{ 17, "Staff union", 500 },
                    new object[]{ 19, "Staff union", 400 },
                    new object[]{ 20, "Staff union", 300 },
                    new object[]{ 23, "Staff union", 300 },
                    new object[]{ 27, "Staff union", 300 },
                    new object[]{ 33, "Staff union", 500 },
                    new object[]{ 36, "Staff union", 400 },
                    new object[]{ 37, "Staff union", 500 },
                    new object[]{ 41, "Staff union", 500 },
                    new object[]{ 53, "Staff union", 500 },
                    new object[]{ 58, "Staff union", 400 },
                    // ── welfare fund ──
                    new object[]{ 12, "Welfare Fund", 500 },
                    new object[]{ 17, "Welfare Fund", 500 },
                    new object[]{ 19, "Welfare Fund", 400 },
                    new object[]{ 33, "Welfare Fund", 500 },
                    new object[]{ 37, "Welfare Fund", 500 },
                    new object[]{ 41, "Welfare Fund", 500 },
                    new object[]{ 53, "Welfare Fund", 500 },
                    // ── electricity & water ──
                    new object[]{ 15, "Electricity & Water", 400 },
                    new object[]{ 22, "Electricity & Water", 400 },
                    new object[]{ 30, "Electricity & Water", 400 },
                    new object[]{ 43, "Electricity & Water", 600 },
                    new object[]{ 55, "Electricity & Water", 400 },
                    // ── medical allowances ──
                    new object[]{ 12, "Med allow", 5000 },
                    new object[]{ 17, "Med allow", 4000 },
                    new object[]{ 18, "Med allow", 3000 },
                    new object[]{ 33, "Med allow", 3500 },
                    new object[]{ 41, "Med allow", 4000 },
                    new object[]{ 53, "Med allow", 3500 }
                };

                foreach (object[] ec in ecData)
                {
                    int empIdx = Convert.ToInt32(ec[0]);
                    if (empIdx >= empIds.Count) continue;
                    int empId = empIds[empIdx];
                    string catName = ec[1].ToString();
                    if (!catIdMap.ContainsKey(catName)) continue;
                    int catId = catIdMap[catName];
                    double amt = Convert.ToDouble(ec[2]);

                    // Check if assignment already exists
                    object existEc = null;
                    using (SQLiteCommand chk = new SQLiteCommand(
                        "SELECT Id FROM EmployeeCategories WHERE EmployeeId=@eid AND CategoryId=@cid", conn))
                    {
                        chk.Parameters.Add(new SQLiteParameter("@eid", empId));
                        chk.Parameters.Add(new SQLiteParameter("@cid", catId));
                        existEc = chk.ExecuteScalar();
                    }
                    if (existEc != null && existEc != System.DBNull.Value) continue;

                    ExecP(conn,
                        "INSERT INTO EmployeeCategories (EmployeeId,CategoryId,Amount) VALUES(@eid,@cid,@amt)",
                        new SQLiteParameter("@eid", empId),
                        new SQLiteParameter("@cid", catId),
                        new SQLiteParameter("@amt", amt));
                }

                tx.Commit();
            }
        }

        private static void ExecP(SQLiteConnection conn, string sql, params SQLiteParameter[] parms)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(sql, conn))
            {
                if (parms != null) cmd.Parameters.AddRange(parms);
                cmd.ExecuteNonQuery();
            }
        }

        private static Dictionary<string, int> LoadIdMap(SQLiteConnection conn, string table)
        {
            Dictionary<string, int> map = new Dictionary<string, int>();
            using (SQLiteCommand cmd = new SQLiteCommand("SELECT Id, Name FROM " + table, conn))
            using (SQLiteDataReader rdr = cmd.ExecuteReader())
            {
                while (rdr.Read())
                    map[rdr["Name"].ToString()] = Convert.ToInt32(rdr["Id"]);
            }
            return map;
        }
    }

    // ════════════════════════════════════════════════════════════════════
    //  OrgInfo — cached, in-memory organization details.
    //  Usage:  OrgInfo.Name, OrgInfo.Phone, etc.
    //  Call OrgInfo.Load() to refresh from DB; called automatically at startup.
    //  Call OrgInfo.Save(...) to persist changes and refresh the cache.
    // ════════════════════════════════════════════════════════════════════
    public static class OrgInfo
    {
        private static string _name     = "Maranatha Faith Assemblies";
        private static string _address  = "P.O. Box 61-40400, Migori";
        private static string _phone    = "05920447";
        private static string _email    = "maranathakenya4299@gmail.com";
        private static string _website  = "www.mfakenya.com";
        private static string _subtitle = "Payroll Management System";

        public static string Name     { get { return _name; }     private set { _name = value; } }
        public static string Address  { get { return _address; }  private set { _address = value; } }
        public static string Phone    { get { return _phone; }    private set { _phone = value; } }
        public static string Email    { get { return _email; }    private set { _email = value; } }
        public static string Website  { get { return _website; }  private set { _website = value; } }
        public static string Subtitle { get { return _subtitle; } private set { _subtitle = value; } }

        /// <summary>Reload all values from the OrganizationInfo table.</summary>
        public static void Load()
        {
            try
            {
                DataTable dt = DatabaseHelper.Query("SELECT Key, Value FROM OrganizationInfo");
                foreach (DataRow row in dt.Rows)
                {
                    string key = row["Key"].ToString();
                    string val = row["Value"].ToString();
                    if (string.IsNullOrEmpty(val)) continue;
                    switch (key)
                    {
                        case "OrgName":     Name     = val; break;
                        case "OrgAddress":  Address  = val; break;
                        case "OrgPhone":    Phone    = val; break;
                        case "OrgEmail":    Email    = val; break;
                        case "OrgWebsite":  Website  = val; break;
                        case "OrgSubtitle": Subtitle = val; break;
                    }
                }
            }
            catch { /* first run — table may not exist yet, keep defaults */ }
        }

        /// <summary>Persist all fields and refresh the cache.</summary>
        public static void Save(string name, string address, string phone,
                                string email, string website, string subtitle)
        {
            using (var conn = DatabaseHelper.GetConnection())
            {
                Upsert(conn, "OrgName",     name);
                Upsert(conn, "OrgAddress",  address);
                Upsert(conn, "OrgPhone",    phone);
                Upsert(conn, "OrgEmail",    email);
                Upsert(conn, "OrgWebsite",  website);
                Upsert(conn, "OrgSubtitle", subtitle);
            }
            Load(); // refresh cache immediately
        }

        private static void Upsert(System.Data.SQLite.SQLiteConnection conn, string key, string val)
        {
            using (var cmd = new System.Data.SQLite.SQLiteCommand(
                "INSERT INTO OrganizationInfo (Key, Value) VALUES(@k, @v) " +
                "ON CONFLICT(Key) DO UPDATE SET Value=@v", conn))
            {
                cmd.Parameters.AddWithValue("@k", key);
                cmd.Parameters.AddWithValue("@v", val ?? "");
                cmd.ExecuteNonQuery();
            }
        }

        /// <summary>Formatted single-line details string for headers.</summary>
        public static string DetailsLine
        {
            get { return Address + "  |  Tel: " + Phone + "  |  " + Email + "  |  " + Website; }
        }
    }

    // ════════════════════════════════════════════════════════════════════
    //  AppSession — tracks the currently logged-in user + password helpers.
    // ════════════════════════════════════════════════════════════════════
    public static class AppSession
    {
        public static int    UserId      { get; set; }
        public static string Username    { get; set; }
        public static string DisplayName { get; set; }
        public static string Role        { get; set; } // "Developer" or "Admin"

        static AppSession()
        {
            Username = "";
            DisplayName = "";
            Role = "";
        }

        public static bool IsDeveloper { get { return Role == "Developer"; } }

        /// <summary>Simple SHA256 hash for password storage.</summary>
        public static string HashPassword(string plain)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(plain));
                var sb = new System.Text.StringBuilder();
                foreach (byte b in bytes) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        /// <summary>Try to authenticate. Returns true on success and populates session fields.</summary>
        public static bool Login(string username, string password)
        {
            string hash = HashPassword(password);
            DataTable dt = DatabaseHelper.Query(
                "SELECT Id, Username, DisplayName, Role FROM AppUsers WHERE Username=@u AND Password=@p AND Active=1",
                new System.Data.SQLite.SQLiteParameter("@u", username),
                new System.Data.SQLite.SQLiteParameter("@p", hash));
            if (dt.Rows.Count == 0) return false;

            DataRow row = dt.Rows[0];
            UserId      = Convert.ToInt32(row["Id"]);
            Username    = row["Username"].ToString();
            DisplayName = row["DisplayName"].ToString();
            Role        = row["Role"].ToString();

            // Update last login
            DatabaseHelper.NonQuery("UPDATE AppUsers SET LastLogin=@now WHERE Id=@id",
                new System.Data.SQLite.SQLiteParameter("@now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")),
                new System.Data.SQLite.SQLiteParameter("@id", UserId));

            return true;
        }
    }
}
