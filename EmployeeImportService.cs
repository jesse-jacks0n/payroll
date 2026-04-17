using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.IO;
using System.Text;

namespace payroll
{
    // ════════════════════════════════════════════════════════════════════
    //  EMPLOYEE IMPORT SERVICE
    //  Generates CSV template from existing schema, parses uploaded CSV,
    //  validates against current DB rules, matches existing records,
    //  and creates/updates Person + Employee in a single transaction.
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Status of a single import row after validation.
    /// </summary>
    public enum ImportRowStatus
    {
        CreateNew,       // new person + new employee will be created
        UpdateExisting,  // existing person matched, employee will be updated or created
        Error,           // validation errors — row will be skipped
        Skipped          // explicitly skipped (e.g. duplicate in same file)
    }

    /// <summary>
    /// Holds one parsed row from the import CSV, with validation results.
    /// </summary>
    public class ImportRow
    {
        public int RowNumber { get; set; }

        // ── Person fields ──
        public string PersonName { get; set; }
        public string Gender { get; set; }
        public string PhoneNo { get; set; }
        public string NationalId { get; set; }
        public string PostalAddress { get; set; }
        public string Location { get; set; }
        public string Email { get; set; }
        public string MaritalStatus { get; set; }

        // ── Employee fields ──
        public string StaffNo { get; set; }
        public string DateEmployed { get; set; }
        public string Department { get; set; }
        public string Position { get; set; }
        public string NssfNo { get; set; }
        public string PinNo { get; set; }
        public string BankName { get; set; }
        public string BankAccNo { get; set; }
        public string ShifNo { get; set; }
        public string NhifNo { get; set; }
        public string BasicSalary { get; set; }
        public string EmployeeStatus { get; set; }
        public string EmploymentType { get; set; }
        public string IsResident { get; set; }
        public string PayrollGroup { get; set; }
        public string BriefNotes { get; set; }

        // ── Resolution results ──
        public ImportRowStatus Status { get; set; }
        public List<string> Errors { get; set; }
        public List<string> Warnings { get; set; }
        public string StatusDescription { get; set; }

        // ── Resolved IDs (populated during validation) ──
        public int MatchedPersonId { get; set; }
        public int MatchedEmployeeId { get; set; }
        public int ResolvedDepartmentId { get; set; }
        public int ResolvedPositionId { get; set; }
        public int ResolvedBankNameId { get; set; }
        public int ResolvedGroupId { get; set; }
        public double ResolvedBasicSalary { get; set; }

        public ImportRow()
        {
            Errors = new List<string>();
            Warnings = new List<string>();
            Status = ImportRowStatus.CreateNew;
            MatchedPersonId = -1;
            MatchedEmployeeId = -1;
        }
    }

    /// <summary>
    /// Result of a full import batch operation.
    /// </summary>
    public class ImportBatchResult
    {
        public int TotalRows { get; set; }
        public int Created { get; set; }
        public int Updated { get; set; }
        public int Skipped { get; set; }
        public int Errors { get; set; }
        public List<string> Messages { get; set; }

        public ImportBatchResult()
        {
            Messages = new List<string>();
        }
    }

    public static class EmployeeImportService
    {
        // ════════════════════════════════════════════════════════════
        //  CSV TEMPLATE COLUMNS — derived from existing Person +
        //  Employee schema fields only
        // ════════════════════════════════════════════════════════════

        private static readonly string[] TemplateHeaders = new string[]
        {
            // Person fields
            "PersonName",       // required
            "Gender",           // required (Male / Female)
            "PhoneNo",
            "NationalId",       // used for matching
            "PostalAddress",
            "Location",
            "Email",
            "MaritalStatus",    // Single / Married / Divorced / Widowed

            // Employee fields
            "StaffNo",
            "DateEmployed",     // yyyy-MM-dd
            "Department",       // name — looked up in Departments table
            "Position",         // name — looked up in Positions table
            "NssfNo",
            "PinNo",            // KRA PIN
            "BankName",         // name — looked up in BankNames table
            "BankAccNo",
            "ShifNo",
            "NhifNo",
            "BasicSalary",      // required for payroll
            "EmployeeStatus",   // Active / Inactive / Terminated / On Leave (default: Active)
            "EmploymentType",   // Permanent / Contract / Casual / Probation / Intern (default: Permanent)
            "IsResident",       // Yes / No (default: No)
            "PayrollGroup",     // name — looked up in PayrollGroups table
            "BriefNotes"
        };

        // ════════════════════════════════════════════════════════════
        //  GENERATE CSV TEMPLATE
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Generates a CSV template file with headers and sample/instruction row.
        /// Returns the full path to the generated file.
        /// </summary>
        public static string GenerateTemplate(string outputPath)
        {
            StringBuilder sb = new StringBuilder();

            // Header row
            sb.AppendLine(string.Join(",", TemplateHeaders));

            // Instruction row (so the admin understands each column)
            string[] instructions = new string[]
            {
                "John Doe (REQUIRED)",
                "Male or Female (REQUIRED)",
                "0712345678",
                "12345678 (used for matching)",
                "P.O. Box 123",
                "Nairobi",
                "john@example.com",
                "Single / Married / Divorced / Widowed",
                "EMP001",
                "2026-01-15 (yyyy-MM-dd)",
                "Finance (must exist in system)",
                "Accountant (must exist in system)",
                "NSSF number",
                "A012345678Z (KRA PIN)",
                "KCB (must exist in system)",
                "1234567890",
                "SHIF number",
                "NHIF number",
                "50000 (REQUIRED for payroll)",
                "Active (default if blank)",
                "Permanent (default if blank)",
                "No (default if blank)",
                "Group name (optional)",
                "Any notes"
            };

            // Wrap each instruction in quotes for CSV safety
            for (int i = 0; i < instructions.Length; i++)
                instructions[i] = "\"" + instructions[i].Replace("\"", "\"\"") + "\"";

            sb.AppendLine(string.Join(",", instructions));

            File.WriteAllText(outputPath, sb.ToString(), Encoding.UTF8);
            return outputPath;
        }

        /// <summary>
        /// Generates a template pre-filled with current lookup values for reference.
        /// The second sheet/section lists valid Departments, Positions, BankNames, and PayrollGroups.
        /// </summary>
        public static string GenerateTemplateWithReference(string outputDir)
        {
            string templatePath = Path.Combine(outputDir, "Employee_Import_Template.csv");
            GenerateTemplate(templatePath);

            // Also generate a reference CSV with valid lookup values
            string refPath = Path.Combine(outputDir, "Employee_Import_Reference.csv");
            StringBuilder sb = new StringBuilder();

            sb.AppendLine("\"REFERENCE: Valid lookup values for the import template\"");
            sb.AppendLine();

            // Departments
            sb.AppendLine("\"=== DEPARTMENTS ===\"");
            DataTable depts = DatabaseHelper.Query("SELECT Name FROM Departments ORDER BY Name");
            foreach (DataRow r in depts.Rows)
                sb.AppendLine("\"" + r["Name"].ToString().Replace("\"", "\"\"") + "\"");
            sb.AppendLine();

            // Positions
            sb.AppendLine("\"=== POSITIONS ===\"");
            DataTable positions = DatabaseHelper.Query("SELECT Name FROM Positions ORDER BY Name");
            foreach (DataRow r in positions.Rows)
                sb.AppendLine("\"" + r["Name"].ToString().Replace("\"", "\"\"") + "\"");
            sb.AppendLine();

            // Bank Names
            sb.AppendLine("\"=== BANK NAMES ===\"");
            DataTable banks = DatabaseHelper.Query("SELECT Name FROM BankNames ORDER BY Name");
            foreach (DataRow r in banks.Rows)
                sb.AppendLine("\"" + r["Name"].ToString().Replace("\"", "\"\"") + "\"");
            sb.AppendLine();

            // Payroll Groups
            sb.AppendLine("\"=== PAYROLL GROUPS ===\"");
            DataTable groups = DatabaseHelper.Query("SELECT Name FROM PayrollGroups WHERE Active=1 ORDER BY Name");
            foreach (DataRow r in groups.Rows)
                sb.AppendLine("\"" + r["Name"].ToString().Replace("\"", "\"\"") + "\"");
            sb.AppendLine();

            // Valid values for coded fields
            sb.AppendLine("\"=== GENDER ===\"");
            sb.AppendLine("Male");
            sb.AppendLine("Female");
            sb.AppendLine();
            sb.AppendLine("\"=== MARITAL STATUS ===\"");
            sb.AppendLine("Single");
            sb.AppendLine("Married");
            sb.AppendLine("Divorced");
            sb.AppendLine("Widowed");
            sb.AppendLine();
            sb.AppendLine("\"=== EMPLOYEE STATUS ===\"");
            sb.AppendLine("Active");
            sb.AppendLine("Inactive");
            sb.AppendLine("Terminated");
            sb.AppendLine("\"On Leave\"");
            sb.AppendLine();
            sb.AppendLine("\"=== EMPLOYMENT TYPE ===\"");
            sb.AppendLine("Permanent");
            sb.AppendLine("Contract");
            sb.AppendLine("Casual");
            sb.AppendLine("Probation");
            sb.AppendLine("Intern");

            File.WriteAllText(refPath, sb.ToString(), Encoding.UTF8);

            return templatePath;
        }

        // ════════════════════════════════════════════════════════════
        //  PARSE CSV FILE
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Parses a CSV file into ImportRow objects (no DB validation yet).
        /// </summary>
        public static List<ImportRow> ParseCsv(string filePath)
        {
            List<ImportRow> rows = new List<ImportRow>();
            string[] lines = File.ReadAllLines(filePath, Encoding.UTF8);

            if (lines.Length < 2) return rows; // header only or empty

            // Parse header to get column indices
            string[] headers = ParseCsvLine(lines[0]);
            Dictionary<string, int> colMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < headers.Length; i++)
            {
                string h = headers[i].Trim().Trim('"').Trim();
                if (!colMap.ContainsKey(h))
                    colMap[h] = i;
            }

            for (int lineIdx = 1; lineIdx < lines.Length; lineIdx++)
            {
                string line = lines[lineIdx].Trim();
                if (string.IsNullOrEmpty(line)) continue;

                string[] fields = ParseCsvLine(line);

                ImportRow row = new ImportRow { RowNumber = lineIdx + 1 };

                row.PersonName    = GetField(fields, colMap, "PersonName");
                row.Gender        = GetField(fields, colMap, "Gender");
                row.PhoneNo       = GetField(fields, colMap, "PhoneNo");
                row.NationalId    = GetField(fields, colMap, "NationalId");
                row.PostalAddress = GetField(fields, colMap, "PostalAddress");
                row.Location      = GetField(fields, colMap, "Location");
                row.Email         = GetField(fields, colMap, "Email");
                row.MaritalStatus = GetField(fields, colMap, "MaritalStatus");

                row.StaffNo       = GetField(fields, colMap, "StaffNo");
                row.DateEmployed  = GetField(fields, colMap, "DateEmployed");
                row.Department    = GetField(fields, colMap, "Department");
                row.Position      = GetField(fields, colMap, "Position");
                row.NssfNo        = GetField(fields, colMap, "NssfNo");
                row.PinNo         = GetField(fields, colMap, "PinNo");
                row.BankName      = GetField(fields, colMap, "BankName");
                row.BankAccNo     = GetField(fields, colMap, "BankAccNo");
                row.ShifNo        = GetField(fields, colMap, "ShifNo");
                row.NhifNo        = GetField(fields, colMap, "NhifNo");
                row.BasicSalary   = GetField(fields, colMap, "BasicSalary");
                row.EmployeeStatus = GetField(fields, colMap, "EmployeeStatus");
                row.EmploymentType = GetField(fields, colMap, "EmploymentType");
                row.IsResident    = GetField(fields, colMap, "IsResident");
                row.PayrollGroup  = GetField(fields, colMap, "PayrollGroup");
                row.BriefNotes    = GetField(fields, colMap, "BriefNotes");

                // Skip rows that look like instruction/sample rows
                if (row.PersonName.Contains("REQUIRED") || row.PersonName.Contains("John Doe"))
                    continue;

                // Skip completely empty rows
                if (string.IsNullOrEmpty(row.PersonName) && string.IsNullOrEmpty(row.NationalId)
                    && string.IsNullOrEmpty(row.Gender))
                    continue;

                rows.Add(row);
            }

            return rows;
        }

        // ════════════════════════════════════════════════════════════
        //  VALIDATE + MATCH (preview step, no DB writes)
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Validates all parsed rows against the current database state.
        /// Resolves lookups, matches existing persons/employees, flags errors.
        /// </summary>
        public static void ValidateAll(List<ImportRow> rows)
        {
            // Pre-load lookup tables for performance
            Dictionary<string, int> departments = LoadLookup("Departments");
            Dictionary<string, int> positions   = LoadLookup("Positions");
            Dictionary<string, int> bankNames   = LoadLookup("BankNames");
            Dictionary<string, int> payrollGroups = LoadPayrollGroups();

            // Pre-load existing persons by NationalId for matching
            Dictionary<string, int> personsByNatId = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            DataTable existingPersons = DatabaseHelper.Query(
                "SELECT Id, NationalId FROM Persons WHERE NationalId IS NOT NULL AND NationalId <> ''");
            foreach (DataRow r in existingPersons.Rows)
                personsByNatId[r["NationalId"].ToString().Trim()] = Convert.ToInt32(r["Id"]);

            // Pre-load existing employees by PersonId
            Dictionary<int, int> employeesByPersonId = new Dictionary<int, int>();
            DataTable existingEmployees = DatabaseHelper.Query("SELECT Id, PersonId FROM Employees");
            foreach (DataRow r in existingEmployees.Rows)
                employeesByPersonId[Convert.ToInt32(r["PersonId"])] = Convert.ToInt32(r["Id"]);

            // Track NationalIds in current batch to detect duplicates within the file
            HashSet<string> batchNatIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (ImportRow row in rows)
            {
                row.Errors.Clear();
                row.Warnings.Clear();
                row.Status = ImportRowStatus.CreateNew;

                // ── Required field validation (same as PersonForm + EmployeeForm) ──

                if (string.IsNullOrEmpty(row.PersonName.Trim()))
                    row.Errors.Add("PersonName is required.");

                if (string.IsNullOrEmpty(row.Gender.Trim()))
                    row.Errors.Add("Gender is required.");
                else if (row.Gender.Trim() != "Male" && row.Gender.Trim() != "Female")
                    row.Errors.Add("Gender must be 'Male' or 'Female'. Got: '" + row.Gender.Trim() + "'");

                // Email validation (same as PersonForm — only if provided)
                if (!string.IsNullOrEmpty(row.Email.Trim()) && !row.Email.Contains("@"))
                    row.Errors.Add("Invalid email address: '" + row.Email.Trim() + "'");

                // MaritalStatus validation
                if (!string.IsNullOrEmpty(row.MaritalStatus.Trim()))
                {
                    string ms = row.MaritalStatus.Trim();
                    if (ms != "Single" && ms != "Married" && ms != "Divorced" && ms != "Widowed")
                        row.Warnings.Add("Unrecognized marital status: '" + ms + "'. Will be stored as-is.");
                }

                // ── BasicSalary validation ──
                if (!string.IsNullOrEmpty(row.BasicSalary.Trim()))
                {
                    double sal;
                    if (!double.TryParse(row.BasicSalary.Trim(), out sal) || sal < 0)
                        row.Errors.Add("BasicSalary must be a valid non-negative number. Got: '" + row.BasicSalary.Trim() + "'");
                    else
                        row.ResolvedBasicSalary = sal;
                }
                else
                {
                    row.Warnings.Add("BasicSalary is empty. Employee will have 0 basic salary.");
                    row.ResolvedBasicSalary = 0;
                }

                // ── EmployeeStatus validation ──
                if (!string.IsNullOrEmpty(row.EmployeeStatus.Trim()))
                {
                    string es = row.EmployeeStatus.Trim();
                    if (es != "Active" && es != "Inactive" && es != "Terminated" && es != "On Leave")
                        row.Warnings.Add("Unrecognized employee status: '" + es + "'. Defaulting to 'Active'.");
                }

                // ── EmploymentType validation ──
                if (!string.IsNullOrEmpty(row.EmploymentType.Trim()))
                {
                    string et = row.EmploymentType.Trim();
                    if (et != "Permanent" && et != "Contract" && et != "Casual" && et != "Probation" && et != "Intern")
                        row.Warnings.Add("Unrecognized employment type: '" + et + "'. Defaulting to 'Permanent'.");
                }

                // ── DateEmployed validation ──
                if (!string.IsNullOrEmpty(row.DateEmployed.Trim()))
                {
                    DateTime dt;
                    if (!DateTime.TryParse(row.DateEmployed.Trim(), out dt))
                        row.Errors.Add("Invalid date format for DateEmployed: '" + row.DateEmployed.Trim() + "'. Use yyyy-MM-dd.");
                }

                // ── Lookup resolution ──
                if (!string.IsNullOrEmpty(row.Department.Trim()))
                {
                    if (departments.ContainsKey(row.Department.Trim()))
                        row.ResolvedDepartmentId = departments[row.Department.Trim()];
                    else
                        row.Warnings.Add("Department '" + row.Department.Trim() + "' not found. Will be skipped (employee will have no department).");
                }

                if (!string.IsNullOrEmpty(row.Position.Trim()))
                {
                    if (positions.ContainsKey(row.Position.Trim()))
                        row.ResolvedPositionId = positions[row.Position.Trim()];
                    else
                        row.Warnings.Add("Position '" + row.Position.Trim() + "' not found. Will be skipped.");
                }

                if (!string.IsNullOrEmpty(row.BankName.Trim()))
                {
                    if (bankNames.ContainsKey(row.BankName.Trim()))
                        row.ResolvedBankNameId = bankNames[row.BankName.Trim()];
                    else
                        row.Warnings.Add("Bank '" + row.BankName.Trim() + "' not found. Will be skipped.");
                }

                if (!string.IsNullOrEmpty(row.PayrollGroup.Trim()))
                {
                    if (payrollGroups.ContainsKey(row.PayrollGroup.Trim()))
                        row.ResolvedGroupId = payrollGroups[row.PayrollGroup.Trim()];
                    else
                        row.Warnings.Add("Payroll group '" + row.PayrollGroup.Trim() + "' not found. Will be skipped.");
                }

                // ── Person matching by NationalId ──
                string natId = row.NationalId != null ? row.NationalId.Trim() : "";
                if (natId.Length > 0)
                {
                    // Check for duplicate in same batch
                    if (batchNatIds.Contains(natId))
                    {
                        row.Warnings.Add("Duplicate NationalId '" + natId + "' in this import batch. Only the first occurrence will be processed as new; this one will update.");
                    }
                    batchNatIds.Add(natId);

                    // Match against existing persons
                    if (personsByNatId.ContainsKey(natId))
                    {
                        row.MatchedPersonId = personsByNatId[natId];
                        row.Status = ImportRowStatus.UpdateExisting;

                        // Check if employee exists for this person
                        if (employeesByPersonId.ContainsKey(row.MatchedPersonId))
                        {
                            row.MatchedEmployeeId = employeesByPersonId[row.MatchedPersonId];
                            row.StatusDescription = "Person matched (ID: " + natId + "). Employee record will be updated.";
                        }
                        else
                        {
                            row.StatusDescription = "Person matched (ID: " + natId + "). New employee record will be created.";
                        }
                    }
                    else
                    {
                        row.StatusDescription = "New person + employee will be created.";
                    }
                }
                else
                {
                    row.Warnings.Add("No NationalId provided. Cannot match to existing person. New record will be created.");
                    row.StatusDescription = "New person + employee will be created (no ID for matching).";
                }

                // ── Set final status ──
                if (row.Errors.Count > 0)
                {
                    row.Status = ImportRowStatus.Error;
                    row.StatusDescription = "BLOCKED: " + string.Join("; ", row.Errors.ToArray());
                }
            }
        }

        // ════════════════════════════════════════════════════════════
        //  COMMIT IMPORT (actual DB writes)
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Commits all valid rows to the database. Creates Person + Employee
        /// records in a single transaction. Returns a summary result.
        /// </summary>
        public static ImportBatchResult CommitImport(List<ImportRow> rows)
        {
            ImportBatchResult result = new ImportBatchResult();
            result.TotalRows = rows.Count;

            using (SQLiteConnection conn = DatabaseHelper.GetConnection())
            using (SQLiteTransaction txn = conn.BeginTransaction())
            {
                try
                {
                    foreach (ImportRow row in rows)
                    {
                        if (row.Status == ImportRowStatus.Error)
                        {
                            result.Errors++;
                            result.Messages.Add("Row " + row.RowNumber + ": Skipped (validation errors).");
                            continue;
                        }

                        if (row.Status == ImportRowStatus.Skipped)
                        {
                            result.Skipped++;
                            continue;
                        }

                        try
                        {
                            int personId;
                            bool isUpdate = row.MatchedPersonId > 0;

                            if (isUpdate)
                            {
                                // Update existing person
                                personId = row.MatchedPersonId;
                                UpdatePerson(conn, row);
                            }
                            else
                            {
                                // Create new person
                                personId = CreatePerson(conn, row);
                            }

                            if (row.MatchedEmployeeId > 0)
                            {
                                // Update existing employee
                                UpdateEmployee(conn, row, personId);
                                result.Updated++;
                                result.Messages.Add("Row " + row.RowNumber + ": Updated " + row.PersonName.Trim());
                            }
                            else
                            {
                                // Create new employee
                                CreateEmployee(conn, row, personId);
                                if (isUpdate)
                                {
                                    result.Updated++;
                                    result.Messages.Add("Row " + row.RowNumber + ": Linked existing person " + row.PersonName.Trim() + " as employee.");
                                }
                                else
                                {
                                    result.Created++;
                                    result.Messages.Add("Row " + row.RowNumber + ": Created " + row.PersonName.Trim());
                                }
                            }

                            // Auto-assign SelectedByDefault categories to new employees
                            if (row.MatchedEmployeeId <= 0)
                            {
                                int empId = GetLastInsertId(conn);
                                AutoAssignDefaultCategories(conn, empId);
                            }
                        }
                        catch (Exception ex)
                        {
                            result.Errors++;
                            result.Messages.Add("Row " + row.RowNumber + ": ERROR — " + ex.Message);
                        }
                    }

                    txn.Commit();

                    // Audit log
                    try
                    {
                        using (SQLiteConnection auditConn = DatabaseHelper.GetConnection())
                        {
                            DatabaseHelper.LogAudit(auditConn, "BulkImport", "Employees", 0,
                                null, null, null, null, null, null,
                                "Bulk import completed: " + result.Created + " created, " +
                                result.Updated + " updated, " + result.Errors + " errors out of " +
                                result.TotalRows + " rows.",
                                AppSession.Username);
                        }
                    }
                    catch { /* audit failure should not block import */ }
                }
                catch (Exception ex)
                {
                    txn.Rollback();
                    result.Messages.Add("TRANSACTION ROLLED BACK: " + ex.Message);
                    result.Errors = result.TotalRows;
                    result.Created = 0;
                    result.Updated = 0;
                }
            }

            return result;
        }

        // ════════════════════════════════════════════════════════════
        //  DB OPERATIONS — reuse existing schema exactly
        // ════════════════════════════════════════════════════════════

        private static int CreatePerson(SQLiteConnection conn, ImportRow row)
        {
            string regDate = DateTime.Now.ToString("yyyy-MM-dd");

            using (SQLiteCommand cmd = new SQLiteCommand(
                @"INSERT INTO Persons
                  (PersonName, RegistrationDate, Gender, PhoneNo, NationalId,
                   PostalAddress, Location, Email, MaritalStatus, BriefNotes, Discontinued)
                  VALUES(@name, @regDate, @gender, @phone, @natId,
                         @postal, @loc, @email, @marital, @notes, 0)", conn))
            {
                cmd.Parameters.AddWithValue("@name", row.PersonName.Trim());
                cmd.Parameters.AddWithValue("@regDate", regDate);
                cmd.Parameters.AddWithValue("@gender", row.Gender.Trim());
                cmd.Parameters.AddWithValue("@phone", row.PhoneNo != null ? row.PhoneNo.Trim() : "");
                cmd.Parameters.AddWithValue("@natId", row.NationalId != null ? row.NationalId.Trim() : "");
                cmd.Parameters.AddWithValue("@postal", row.PostalAddress != null ? row.PostalAddress.Trim() : "");
                cmd.Parameters.AddWithValue("@loc", row.Location != null ? row.Location.Trim() : "");
                cmd.Parameters.AddWithValue("@email", row.Email != null ? row.Email.Trim() : "");
                cmd.Parameters.AddWithValue("@marital", row.MaritalStatus != null ? row.MaritalStatus.Trim() : "");
                cmd.Parameters.AddWithValue("@notes", "");
                cmd.ExecuteNonQuery();
            }

            return GetLastInsertId(conn);
        }

        private static void UpdatePerson(SQLiteConnection conn, ImportRow row)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"UPDATE Persons SET
                  PersonName=@name, Gender=@gender, PhoneNo=@phone,
                  PostalAddress=@postal, Location=@loc, Email=@email,
                  MaritalStatus=@marital
                  WHERE Id=@id", conn))
            {
                cmd.Parameters.AddWithValue("@name", row.PersonName.Trim());
                cmd.Parameters.AddWithValue("@gender", row.Gender.Trim());
                cmd.Parameters.AddWithValue("@phone", row.PhoneNo != null ? row.PhoneNo.Trim() : "");
                cmd.Parameters.AddWithValue("@postal", row.PostalAddress != null ? row.PostalAddress.Trim() : "");
                cmd.Parameters.AddWithValue("@loc", row.Location != null ? row.Location.Trim() : "");
                cmd.Parameters.AddWithValue("@email", row.Email != null ? row.Email.Trim() : "");
                cmd.Parameters.AddWithValue("@marital", row.MaritalStatus != null ? row.MaritalStatus.Trim() : "");
                cmd.Parameters.AddWithValue("@id", row.MatchedPersonId);
                cmd.ExecuteNonQuery();
            }
        }

        private static void CreateEmployee(SQLiteConnection conn, ImportRow row, int personId)
        {
            string dateEmp = !string.IsNullOrEmpty(row.DateEmployed) && row.DateEmployed.Trim().Length > 0
                ? DateTime.Parse(row.DateEmployed.Trim()).ToString("yyyy-MM-dd")
                : DateTime.Now.ToString("yyyy-MM-dd");

            string status = !string.IsNullOrEmpty(row.EmployeeStatus) && row.EmployeeStatus.Trim().Length > 0
                ? row.EmployeeStatus.Trim() : "Active";

            string empType = !string.IsNullOrEmpty(row.EmploymentType) && row.EmploymentType.Trim().Length > 0
                ? row.EmploymentType.Trim() : "Permanent";

            int isResident = (!string.IsNullOrEmpty(row.IsResident) &&
                (row.IsResident.Trim().Equals("Yes", StringComparison.OrdinalIgnoreCase) ||
                 row.IsResident.Trim() == "1")) ? 1 : 0;

            using (SQLiteCommand cmd = new SQLiteCommand(
                @"INSERT INTO Employees
                  (PersonId, DateEmployed, StaffNo, DepartmentId, PositionId,
                   NssfNo, PinNo, BankAccNo, BankNameId, ShifNo, NhifNo,
                   ReportsTo, BriefNotes, EmployeeStatus, BasicSalary, IsResident,
                   EmploymentType, TerminationDate, GroupId)
                  VALUES(@personId, @dateEmp, @staffNo, @deptId, @posId,
                         @nssfNo, @pinNo, @bankAcc, @bankId, @shifNo, @nhifNo,
                         @rptTo, @notes, @status, @basic, @resident,
                         @empType, @termDate, @groupId)", conn))
            {
                cmd.Parameters.AddWithValue("@personId", personId);
                cmd.Parameters.AddWithValue("@dateEmp", dateEmp);
                cmd.Parameters.AddWithValue("@staffNo", row.StaffNo != null ? row.StaffNo.Trim() : "");
                cmd.Parameters.AddWithValue("@deptId", row.ResolvedDepartmentId > 0 ? (object)row.ResolvedDepartmentId : DBNull.Value);
                cmd.Parameters.AddWithValue("@posId", row.ResolvedPositionId > 0 ? (object)row.ResolvedPositionId : DBNull.Value);
                cmd.Parameters.AddWithValue("@nssfNo", row.NssfNo != null ? row.NssfNo.Trim() : "");
                cmd.Parameters.AddWithValue("@pinNo", row.PinNo != null ? row.PinNo.Trim() : "");
                cmd.Parameters.AddWithValue("@bankAcc", row.BankAccNo != null ? row.BankAccNo.Trim() : "");
                cmd.Parameters.AddWithValue("@bankId", row.ResolvedBankNameId > 0 ? (object)row.ResolvedBankNameId : DBNull.Value);
                cmd.Parameters.AddWithValue("@shifNo", row.ShifNo != null ? row.ShifNo.Trim() : "");
                cmd.Parameters.AddWithValue("@nhifNo", row.NhifNo != null ? row.NhifNo.Trim() : "");
                cmd.Parameters.AddWithValue("@rptTo", DBNull.Value);
                cmd.Parameters.AddWithValue("@notes", row.BriefNotes != null ? row.BriefNotes.Trim() : "");
                cmd.Parameters.AddWithValue("@status", status);
                cmd.Parameters.AddWithValue("@basic", row.ResolvedBasicSalary);
                cmd.Parameters.AddWithValue("@resident", isResident);
                cmd.Parameters.AddWithValue("@empType", empType);
                cmd.Parameters.AddWithValue("@termDate", DBNull.Value);
                cmd.Parameters.AddWithValue("@groupId", row.ResolvedGroupId > 0 ? (object)row.ResolvedGroupId : DBNull.Value);
                cmd.ExecuteNonQuery();
            }
        }

        private static void UpdateEmployee(SQLiteConnection conn, ImportRow row, int personId)
        {
            string dateEmp = !string.IsNullOrEmpty(row.DateEmployed) && row.DateEmployed.Trim().Length > 0
                ? DateTime.Parse(row.DateEmployed.Trim()).ToString("yyyy-MM-dd")
                : null;

            string status = !string.IsNullOrEmpty(row.EmployeeStatus) && row.EmployeeStatus.Trim().Length > 0
                ? row.EmployeeStatus.Trim() : null;

            string empType = !string.IsNullOrEmpty(row.EmploymentType) && row.EmploymentType.Trim().Length > 0
                ? row.EmploymentType.Trim() : null;

            // Only update fields that were provided (non-empty)
            StringBuilder sql = new StringBuilder("UPDATE Employees SET PersonId=@personId");
            List<SQLiteParameter> parms = new List<SQLiteParameter>();
            parms.Add(new SQLiteParameter("@personId", personId));

            if (!string.IsNullOrEmpty(row.StaffNo))
            { sql.Append(",StaffNo=@staffNo"); parms.Add(new SQLiteParameter("@staffNo", row.StaffNo.Trim())); }

            if (dateEmp != null)
            { sql.Append(",DateEmployed=@dateEmp"); parms.Add(new SQLiteParameter("@dateEmp", dateEmp)); }

            if (row.ResolvedDepartmentId > 0)
            { sql.Append(",DepartmentId=@deptId"); parms.Add(new SQLiteParameter("@deptId", row.ResolvedDepartmentId)); }

            if (row.ResolvedPositionId > 0)
            { sql.Append(",PositionId=@posId"); parms.Add(new SQLiteParameter("@posId", row.ResolvedPositionId)); }

            if (!string.IsNullOrEmpty(row.NssfNo))
            { sql.Append(",NssfNo=@nssfNo"); parms.Add(new SQLiteParameter("@nssfNo", row.NssfNo.Trim())); }

            if (!string.IsNullOrEmpty(row.PinNo))
            { sql.Append(",PinNo=@pinNo"); parms.Add(new SQLiteParameter("@pinNo", row.PinNo.Trim())); }

            if (!string.IsNullOrEmpty(row.BankAccNo))
            { sql.Append(",BankAccNo=@bankAcc"); parms.Add(new SQLiteParameter("@bankAcc", row.BankAccNo.Trim())); }

            if (row.ResolvedBankNameId > 0)
            { sql.Append(",BankNameId=@bankId"); parms.Add(new SQLiteParameter("@bankId", row.ResolvedBankNameId)); }

            if (!string.IsNullOrEmpty(row.ShifNo))
            { sql.Append(",ShifNo=@shifNo"); parms.Add(new SQLiteParameter("@shifNo", row.ShifNo.Trim())); }

            if (!string.IsNullOrEmpty(row.NhifNo))
            { sql.Append(",NhifNo=@nhifNo"); parms.Add(new SQLiteParameter("@nhifNo", row.NhifNo.Trim())); }

            if (!string.IsNullOrEmpty(row.BriefNotes))
            { sql.Append(",BriefNotes=@notes"); parms.Add(new SQLiteParameter("@notes", row.BriefNotes.Trim())); }

            if (status != null)
            { sql.Append(",EmployeeStatus=@status"); parms.Add(new SQLiteParameter("@status", status)); }

            if (row.ResolvedBasicSalary > 0)
            { sql.Append(",BasicSalary=@basic"); parms.Add(new SQLiteParameter("@basic", row.ResolvedBasicSalary)); }

            if (!string.IsNullOrEmpty(row.IsResident))
            {
                int isRes = (row.IsResident.Trim().Equals("Yes", StringComparison.OrdinalIgnoreCase) ||
                    row.IsResident.Trim() == "1") ? 1 : 0;
                sql.Append(",IsResident=@resident");
                parms.Add(new SQLiteParameter("@resident", isRes));
            }

            if (empType != null)
            { sql.Append(",EmploymentType=@empType"); parms.Add(new SQLiteParameter("@empType", empType)); }

            if (row.ResolvedGroupId > 0)
            { sql.Append(",GroupId=@groupId"); parms.Add(new SQLiteParameter("@groupId", row.ResolvedGroupId)); }

            sql.Append(" WHERE Id=@id");
            parms.Add(new SQLiteParameter("@id", row.MatchedEmployeeId));

            using (SQLiteCommand cmd = new SQLiteCommand(sql.ToString(), conn))
            {
                cmd.Parameters.AddRange(parms.ToArray());
                cmd.ExecuteNonQuery();
            }
        }

        /// <summary>
        /// Auto-assigns SelectedByDefault categories to a new employee
        /// (same logic as DatabaseHelper.InitializeDatabase backfill).
        /// </summary>
        private static void AutoAssignDefaultCategories(SQLiteConnection conn, int employeeId)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(
                @"INSERT INTO EmployeeCategories (EmployeeId, CategoryId, Amount)
                  SELECT @eid, pc.Id, pc.PresumedValue
                  FROM PayrollCategories pc
                  WHERE pc.SelectedByDefault = 1 AND pc.Discontinued = 0
                    AND NOT EXISTS (
                        SELECT 1 FROM EmployeeCategories ec
                        WHERE ec.EmployeeId = @eid AND ec.CategoryId = pc.Id)", conn))
            {
                cmd.Parameters.AddWithValue("@eid", employeeId);
                cmd.ExecuteNonQuery();
            }
        }

        // ════════════════════════════════════════════════════════════
        //  HELPERS
        // ════════════════════════════════════════════════════════════

        private static int GetLastInsertId(SQLiteConnection conn)
        {
            using (SQLiteCommand cmd = new SQLiteCommand("SELECT last_insert_rowid()", conn))
                return Convert.ToInt32(cmd.ExecuteScalar());
        }

        private static Dictionary<string, int> LoadLookup(string table)
        {
            Dictionary<string, int> map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            DataTable dt = DatabaseHelper.Query("SELECT Id, Name FROM " + table + " ORDER BY Name");
            foreach (DataRow r in dt.Rows)
            {
                string name = r["Name"].ToString().Trim();
                if (!map.ContainsKey(name))
                    map[name] = Convert.ToInt32(r["Id"]);
            }
            return map;
        }

        private static Dictionary<string, int> LoadPayrollGroups()
        {
            Dictionary<string, int> map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            DataTable dt = DatabaseHelper.Query(
                "SELECT Id, Name FROM PayrollGroups WHERE Active=1 ORDER BY Name");
            foreach (DataRow r in dt.Rows)
            {
                string name = r["Name"].ToString().Trim();
                if (!map.ContainsKey(name))
                    map[name] = Convert.ToInt32(r["Id"]);
            }
            return map;
        }

        private static string GetField(string[] fields, Dictionary<string, int> colMap, string colName)
        {
            int idx;
            if (!colMap.TryGetValue(colName, out idx)) return "";
            if (idx >= fields.Length) return "";
            return fields[idx].Trim().Trim('"').Trim();
        }

        /// <summary>
        /// Parses a single CSV line, handling quoted fields with commas and escaped quotes.
        /// </summary>
        private static string[] ParseCsvLine(string line)
        {
            List<string> fields = new List<string>();
            bool inQuotes = false;
            StringBuilder current = new StringBuilder();

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];

                if (inQuotes)
                {
                    if (c == '"')
                    {
                        // Check for escaped quote ("") 
                        if (i + 1 < line.Length && line[i + 1] == '"')
                        {
                            current.Append('"');
                            i++; // skip next quote
                        }
                        else
                        {
                            inQuotes = false; // end of quoted field
                        }
                    }
                    else
                    {
                        current.Append(c);
                    }
                }
                else
                {
                    if (c == '"')
                    {
                        inQuotes = true;
                    }
                    else if (c == ',')
                    {
                        fields.Add(current.ToString());
                        current.Clear();
                    }
                    else
                    {
                        current.Append(c);
                    }
                }
            }

            fields.Add(current.ToString());
            return fields.ToArray();
        }

        /// <summary>
        /// Builds a DataTable for preview grid from validated ImportRows.
        /// </summary>
        public static DataTable BuildPreviewTable(List<ImportRow> rows)
        {
            DataTable dt = new DataTable();
            dt.Columns.Add("#", typeof(int));
            dt.Columns.Add("Status", typeof(string));
            dt.Columns.Add("PersonName", typeof(string));
            dt.Columns.Add("Gender", typeof(string));
            dt.Columns.Add("NationalId", typeof(string));
            dt.Columns.Add("Phone", typeof(string));
            dt.Columns.Add("StaffNo", typeof(string));
            dt.Columns.Add("Department", typeof(string));
            dt.Columns.Add("Position", typeof(string));
            dt.Columns.Add("BasicSalary", typeof(string));
            dt.Columns.Add("Emp Status", typeof(string));
            dt.Columns.Add("Details", typeof(string));

            int idx = 0;
            foreach (ImportRow row in rows)
            {
                idx++;
                string statusText;
                switch (row.Status)
                {
                    case ImportRowStatus.CreateNew:      statusText = "\u2795 Create"; break;
                    case ImportRowStatus.UpdateExisting:  statusText = "\u270F Update"; break;
                    case ImportRowStatus.Error:           statusText = "\u274C Error";  break;
                    case ImportRowStatus.Skipped:         statusText = "\u23ED Skipped"; break;
                    default:                             statusText = "?";             break;
                }

                string details = row.StatusDescription ?? "";
                if (row.Warnings.Count > 0)
                    details += (details.Length > 0 ? " | " : "") + "Warnings: " + string.Join("; ", row.Warnings.ToArray());

                dt.Rows.Add(
                    idx,
                    statusText,
                    row.PersonName,
                    row.Gender,
                    row.NationalId,
                    row.PhoneNo,
                    row.StaffNo,
                    row.Department,
                    row.Position,
                    row.BasicSalary,
                    !string.IsNullOrEmpty(row.EmployeeStatus) ? row.EmployeeStatus : "Active",
                    details
                );
            }

            return dt;
        }
    }
}

