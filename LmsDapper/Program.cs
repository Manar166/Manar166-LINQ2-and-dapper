using ClosedXML.Excel;
using Dapper;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Wordprocessing;
using LmsDapper;
using LmsLinq.Models;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;


var configuration = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json")
                .Build();

var connectionString = configuration.GetConnectionString("DefaultConnection") ??
    throw new InvalidOperationException();


using var connection = new SqlConnection(connectionString);




// D01

await SearchCourses("CS", "data", 3, 1);

await SearchCourses(null, null, null, 2);

async Task SearchCourses(
    string? departmentCode,
    string? title,
    decimal? minimumHours,
    int pageNumber)
{

    int pageSize = 10;
    var parameters = new DynamicParameters();
    var sql =
         """
            SELECT
                   Course.Code,
                   Course.Title,
                   Course.CreditHours,
                   Department.Name AS DepartmentName
                   FROM academic.Courses as course
                   INNER JOIN academic.Departments as Department
                         ON Course.DepartmentId = Department.Id
                   WHERE 1=1

        """;

    if (!string.IsNullOrWhiteSpace(departmentCode))
    {
        sql += " AND Department.Code=@DepartmentCode";
        parameters.Add("DepartmentCode", departmentCode);

    }

    if (!string.IsNullOrWhiteSpace(title))
    {
        sql += " AND Course.Title Like @Title";
        parameters.Add("Title", $"%{title}%");
    }

    if (minimumHours.HasValue)
    {
        sql+= " AND Course.CreditHours >= @MinimumHours";
        parameters.Add("MinimumHours", minimumHours);
    }

    sql += """ 
             ORDER BY Course.Title,Course.Id
            OFFSET (@PageNumber-1) * @PageSize ROWS
            FETCH NEXT @PageSize ROWS ONLY;


           """;
    parameters.Add("PageNumber", pageNumber);
    parameters.Add("PageSize", pageSize);

    var courses = await connection.QueryAsync<CourseRow>(sql, parameters);

    Console.WriteLine(
       "Page | Course Code | Course Title | Credit Hours | Department");

    foreach (var course in courses)
    {
        Console.WriteLine(
            $"{pageNumber} | " +
            $"{course.Code} | " +
            $"{course.Title} | " +
            $"{course.CreditHours} | " +
            $"{course.DepartmentName}");
    }
}



//D-02

Console.WriteLine("===============================D-02=================");


var ExistingEmail = await connection.QueryFirstAsync<string>(
    """
        SELECT Top(1) Email
        FROM [identity].Users
        WHERE Users.Email is not null
    """

    );

await Login(ExistingEmail);
await Login("ghost@simulation.academy");

async Task Login(string email)
{


    string sql = """
    SELECT Id,FirstName,Status
    FROM [identity].[Users]
    WHERE Email = @Email
    """;

    var user = await connection.QuerySingleOrDefaultAsync<LoginUser>(
        sql,
        new { Email = email }
    );


    if (user != null)
    {
        Console.WriteLine($"Welcome, {user.FirstName}");
    }
    else
    {
        Console.WriteLine("Wrong e-mail or password");
    }

}

// Email must uniquely identify a user
// QuerySingleOrDefaultAsync returns null if no user exists
// and throws an exception if multiple users have the same email
// QueryFirstOrDefaultAsync would hide duplicate emails

Console.WriteLine("===============================D-03=================");

// D03

Console.WriteLine("Run | Step | Output");

string courseCode = "CS999";

// Step 1: Check

int? courseId = await connection.QueryFirstOrDefaultAsync<int?>(
    """
    SELECT Id
    FROM academic.Courses
    WHERE Code = @Code
    """,
    new { Code = courseCode });

string run = courseId == null ? "first" : "second";


// Step 2: Create

if (courseId == null)
{
    courseId = await connection.ExecuteScalarAsync<int>(
        """
        INSERT INTO academic.Courses
            (Code, Title, CreditHours, DepartmentId)

        OUTPUT INSERTED.Id

        VALUES
        (
            @Code,
            @Title,
            @CreditHours,
            (
                SELECT Id
                FROM academic.Departments
                WHERE Code = @DepartmentCode
            )
        )
        """,
        new
        {
            Code = courseCode,
            Title = "Cloud Security",
            CreditHours = 3m,
            DepartmentCode = "CS"
        });

    Console.WriteLine(
        $"{run} | create | created {courseCode}, Id {courseId}");
}
else
{
    Console.WriteLine(
        $"{run} | create | {courseCode} already exists (Id {courseId})");
}


// Step 3: Update

int rowsUpdated = await connection.ExecuteAsync(
    """
    UPDATE academic.Courses
    SET Title = @Title,
        CreditHours = @CreditHours
    WHERE Id = @Id
      AND (Title <> @Title OR CreditHours <> @CreditHours)
    """,
    new
    {
        Id = courseId,
        Title = "Cloud Security Engineering",
        CreditHours = 4m
    });


// Step 4: Report

Console.WriteLine(rowsUpdated == 0
    ? $"{run} | update | 0 rows updated: already up to date"
    : $"{run} | update | {rowsUpdated} row updated");


// Step 5: Verify

var course = await connection.QuerySingleAsync<RegistrarCourseRow>(
    """
    SELECT Code, Title, CreditHours
    FROM academic.Courses
    WHERE Id = @Id
    """,
    new { Id = courseId });

Console.WriteLine(
    $"{run} | verify | {course.Code} | " +
    $"{course.Title} | {course.CreditHours:0.##} h");


Console.WriteLine("===============================D-04=================");


// D04
await ShowDashboard();

async Task ShowDashboard()
{
    using var connection = new SqlConnection(connectionString);

    var dashboard = await connection.QuerySingleAsync<Dashboard>(
        """
        SELECT
            (SELECT COUNT(*)
             FROM [identity].StudentProfiles s
             JOIN [identity].Users u ON u.Id = s.UserId
             WHERE u.Status = @ActiveUser AND u.IsDeleted = @IsDeleted) AS ActiveStudents,

            (SELECT COUNT(*)
             FROM delivery.Sections
             WHERE Status = @OpenSection
               AND TermId = (SELECT TOP (1) Id
                             FROM delivery.AcademicTerms
                             WHERE Status = @CurrentTerm
                             ORDER BY StartDate DESC)) AS OpenSections,

            (SELECT COUNT(*)
             FROM finance.Invoices
             WHERE PaidAmount < TotalAmount) AS UnpaidInvoices
        """,
        new { ActiveUser = 1, OpenSection = 1, CurrentTerm = 1 , IsDeleted =false});

    Console.WriteLine("Active Students | Open Sections | Unpaid Invoices");
    Console.WriteLine($"{dashboard.ActiveStudents} | {dashboard.OpenSections} | {dashboard.UnpaidInvoices}");
}

Console.WriteLine("===============================D-05=================");


var currentTermId = await connection.ExecuteScalarAsync<int?>(
    """
    SELECT TOP (1) Id
    FROM delivery.AcademicTerms
    WHERE Status = @Status
    ORDER BY StartDate DESC
    """,
    new { Status = 1 });
var stopwatch = Stopwatch.StartNew();
var sections = await connection.QueryAsync<Section>(
    "SELECT * FROM delivery.Sections WHERE TermId = @TermId",
    new { TermId = currentTermId });

foreach (var section in sections)
{
    var sectionCourse = await connection.QueryFirstAsync<Course>(
        "SELECT * FROM academic.Courses WHERE Id = @Id",
        new { Id = section.CourseId });

    var students = await connection.ExecuteScalarAsync<int>(
        "SELECT COUNT(*) FROM delivery.Enrollments WHERE SectionId = @Id",
        new { Id = section.Id });
    
    Console.WriteLine(
        $"{section.SectionCode} | {sectionCourse.Code} | " +
        $"{sectionCourse.Title} | {students}");
}

stopwatch.Stop();


// THE problem is writing two queries in foreach N+1 problem
//this cause 2N+1 trips to database which makes the application very slow 2526 ms to retrive data
// The new version uses JOIN and GROUP BY to retrieve
// the same data in a single database round trip 246 ms 


Console.WriteLine("============================after fix=================");

var stopwatch2 = Stopwatch.StartNew();

var newAnswerResult = await connection.QueryAsync<SectionReport>(
    """
    SELECT s.SectionCode,
    c.Code AS CourseCode,
    c.Title AS CourseTitle,
    COUNT(e.Id) AS StudentsCount
    FROM delivery.Sections as s
    INNER JOIN academic.Courses AS c
        ON s.CourseId=c.Id
    LEFT JOIN delivery.Enrollments AS e
        ON s.Id = e.SectionId
    WHERE TermId = @TermId
    GROUP BY s.Id, s.SectionCode, c.Code, c.Title

    """,
    new { TermId = currentTermId });

foreach (var item in newAnswerResult)
{
    Console.WriteLine(
    $"{item.SectionCode} | {item.CourseCode} | " +
    $"{item.CourseTitle} | {item.StudentsCount}");
}
stopwatch2.Stop();

Console.WriteLine($"before it takes {stopwatch.ElapsedMilliseconds} ms");

Console.WriteLine($" after it takes {stopwatch2.ElapsedMilliseconds} ms");

Console.WriteLine("===============================D-06=================");

var sectionsWithCourses = await connection.QueryAsync<Section, Course, Section>(
    """
    SELECT 
        s.Id,
        s.SectionCode,
        s.CourseId,
        s.TermId,

        c.Id,
        c.Code,
        c.Title,
        c.CreditHours
    
    FROM [delivery].[Sections] AS S
    INNER JOIN [academic].[Courses] AS C
    ON S.CourseId=C.Id
    WHERE s.TermId = @TermId

    """,
    (section, course) =>
    {
        section.Course = course;
        return section;
    }


    , new { TermId = currentTermId });


foreach (var section in sectionsWithCourses)
{
    Console.WriteLine(
        $"{section.SectionCode} - {section.Course.Title}");


}


// Dapper uses "Id" as the default splitOn column
// The Section columns come first
// followed by the Course columns starting with c.Id
// Dapper maps the row into two objects
// and the mapping function assigns Course to Section

Console.WriteLine("===============================D-07==============================================");

var unpaidInvoices = await connection.QueryAsync<Invoice, StudentProfile, User, Invoice>(

    """
    
    SELECT TOP(@Take)
            I.Id,I.InvoiceNumber,I.PaidAmount,I.TotalAmount

            ,S.StudentNumber,
            
            U.FirstName,U.LastName,U.Email
    FROM [finance].[Invoices] AS I
    INNER JOIN [identity].[StudentProfiles] AS S
            ON I.StudentId=S.Id
    INNER JOIN [identity].[Users] AS U
            ON U.Id=S.UserId
    WHERE I.PaidAmount<I.TotalAmount and I.TermId=@Term
    ORDER BY I.TotalAmount-I.PaidAmount DESC 


    """
    , (invoice, student, user) =>
    {
        invoice.Student = student;
        student.User = user;
        return invoice;
    }
    , new { Term = currentTermId, Take = 10 }, splitOn: "StudentNumber,FirstName");

//print

if (unpaidInvoices.Count() > 0)
{

    foreach (var invoice in unpaidInvoices)
    {
        Console.WriteLine(
            $"{invoice.InvoiceNumber} | " +
            $"{invoice.Student.StudentNumber} | " +
            $"{invoice.Student.User.FirstName} " +
            $"{invoice.Student.User.LastName} | " +
            $"{invoice.Student.User.Email} | " +
            $"{invoice.TotalAmount - invoice.PaidAmount:N2}");
    }
}
else { Console.WriteLine("no invoices "); }

// Without splitOn, Dapper uses "Id" as the default
// split column. In this query, StudentProfile starts
// at StudentNumber and User starts at FirstName.
// Removing splitOn causes a multi-mapping exception.





Console.WriteLine("========================================D-08================================");


// D08

if (connection.State != System.Data.ConnectionState.Open)
{
    await connection.OpenAsync();
}

var oldestInvoice = await connection.QueryFirstOrDefaultAsync<Invoice>(
    """
    SELECT TOP (1)
        Id,
        InvoiceNumber,
        TotalAmount,
        PaidAmount,
        CurrencyCode
    FROM finance.Invoices
    WHERE PaidAmount < TotalAmount
    ORDER BY COALESCE(IssuedAtUtc, CreatedAtUtc), Id
    """);

if (oldestInvoice != null)
{
    var cashierId =
    await connection.QueryFirstOrDefaultAsync<long?>(
        """
        SELECT TOP (1) U.Id
        FROM finance.Payments AS P
        INNER JOIN [identity].Users AS U
            ON P.CreatedByUserId = U.Id
        ORDER BY P.Id
        """);

    if (cashierId == null)
    {
        Console.WriteLine("No cashier found.");
        return;
    }
    decimal initialRemaining =
        oldestInvoice.TotalAmount - oldestInvoice.PaidAmount;

    if (initialRemaining > 500m)
    {
        // Try 1: Pay 500
        var remaining = await PayAsync(500m);

        if (remaining.HasValue && remaining.Value > 0)
        {
            // Try 2: Pay too much
            await PayAsync(remaining.Value + 100m);

            // Try 3: Pay zero
            await PayAsync(0m);

            // Try 4: Pay the rest
            await PayAsync(remaining.Value);
        }
    }
    else
    {
        Console.WriteLine(
            "The oldest invoice must have more than 500 remaining " +
            "to demonstrate all four attempts.");
    }

    async Task<decimal?> PayAsync(decimal amount)
    {
        // Step 1: Validate
        if (amount <= 0)
        {
            Console.WriteLine(
                "rejected: amount must be more than 0");

            return null;
        }

        // Start Transaction
        using var transaction = connection.BeginTransaction();

        try
        {
            // Count payments before insertion
            var paymentsBefore =
                await connection.ExecuteScalarAsync<int>(
                    """
                    SELECT COUNT(*)
                    FROM finance.Payments
                    WHERE InvoiceId = @InvoiceId
                    """,
                    new { InvoiceId = oldestInvoice.Id },
                    transaction: transaction);

            // Step 3: Insert Payment
            var paymentId =
                await connection.ExecuteScalarAsync<long>(
                    """
                    INSERT INTO finance.Payments
                    (
                        InvoiceId,
                        PaymentMethodId,
                        Amount,
                        CurrencyCode,
                        PaidAtUtc,
                        CreatedByUserId,
                        CreatedAtUtc,
                        Kind,
                        Status
                    )
                    OUTPUT INSERTED.Id
                    VALUES
                    (
                        @InvoiceId,
                        @PaymentMethodId,
                        @Amount,
                        @CurrencyCode,
                        @PaidAtUtc,
                        @CreatedByUserId,
                        @CreatedAtUtc,
                        @Kind,
                        @Status
                    )
                    """,
                    new
                    {
                        InvoiceId = oldestInvoice.Id,
                        PaymentMethodId = 1,
                        Amount = amount,
                        CurrencyCode = oldestInvoice.CurrencyCode,
                        PaidAtUtc = DateTime.UtcNow,
                        CreatedByUserId = cashierId.Value,
                        CreatedAtUtc = DateTime.UtcNow,
                        Kind = 1,
                        Status = 2
                    },
                    transaction: transaction);

            // Step 4: Update Invoice
            var rowsUpdated = await connection.ExecuteAsync(
                """
                UPDATE finance.Invoices
                SET PaidAmount = PaidAmount + @Amount
                WHERE Id = @Id
                AND TotalAmount - PaidAmount >= @Amount
                """,
                new
                {
                    Id = oldestInvoice.Id,
                    Amount = amount
                },
                transaction: transaction);

            // Step 5: Rollback if the update failed
            if (rowsUpdated == 0)
            {
                transaction.Rollback();

                // Step 6: Prove that nothing was saved
                var paymentsAfter =
                    await connection.ExecuteScalarAsync<int>(
                        """
                        SELECT COUNT(*)
                        FROM finance.Payments
                        WHERE InvoiceId = @InvoiceId
                        """,
                        new { InvoiceId = oldestInvoice.Id });

                Console.WriteLine(
                    "rolled back: payment is more than " +
                    $"the remaining amount (payments still {paymentsAfter})");

                Console.WriteLine(
                    $"Before: {paymentsBefore} | After: {paymentsAfter}");

                return null;
            }

            // Get remaining amount
            var remaining =
                await connection.ExecuteScalarAsync<decimal>(
                    """
                    SELECT TotalAmount - PaidAmount
                    FROM finance.Invoices
                    WHERE Id = @Id
                    """,
                    new { Id = oldestInvoice.Id },
                    transaction: transaction);

            // Update invoice status
            await connection.ExecuteAsync(
                """
                UPDATE finance.Invoices
                SET Status = @Status
                WHERE Id = @Id
                """,
                new
                {
                    Id = oldestInvoice.Id,
                    Status = remaining == 0 ? 3 : 2
                },
                transaction: transaction);

            // Save all operations
            transaction.Commit();

            // Print result
            if (remaining == 0)
            {
                Console.WriteLine(
                    $"payment {paymentId} recorded, " +
                    $"invoice {oldestInvoice.InvoiceNumber} is fully paid");
            }
            else
            {
                Console.WriteLine(
                    $"payment {paymentId} recorded, " +
                    $"remaining {remaining:N2} {oldestInvoice.CurrencyCode}");
            }

            return remaining;
        }
        catch
        {
            if (transaction.Connection != null)
            {
                transaction.Rollback();
            }

            throw;
        }
    }
}
else
{
    Console.WriteLine("No unpaid invoices found.");
}
    


 Console.WriteLine("========================================D-09================================");

// D09

var termStats = await connection.QueryAsync<TermStats>(
    """
    SELECT
        T.TermCode,

        SUM(CASE
            WHEN ES.Code = @Enrolled THEN 1
            ELSE 0
        END) AS Enrolled,

        SUM(CASE
            WHEN ES.Code = @Completed THEN 1
            ELSE 0
        END) AS Completed,

        SUM(CASE
            WHEN ES.Code = @Failed THEN 1
            ELSE 0
        END) AS Failed,

        AVG(E.FinalScore) AS AverageScore

    FROM delivery.Enrollments AS E

    INNER JOIN delivery.Sections AS S
        ON E.SectionId = S.Id

    INNER JOIN academic.Courses AS C
        ON S.CourseId = C.Id

    INNER JOIN delivery.AcademicTerms AS T
        ON S.TermId = T.Id

    INNER JOIN ref.EnrollmentStatuses AS ES
        ON E.EnrollmentStatusId = ES.Id

    WHERE C.Code = @CourseCode

    GROUP BY T.TermCode

    HAVING COUNT(*) >= @MinEnrollments

    ORDER BY T.TermCode
    """,
    new
    {
        CourseCode = "CS101",
        Enrolled = "ENROLLED",
        Completed = "COMPLETED",
        Failed = "FAILED",
        MinEnrollments = 20
    });



foreach (var term in termStats)
{
    Console.WriteLine(
        $"{term.TermCode} | " +
        $"{term.Enrolled} | " +
        $"{term.Completed} | " +
        $"{term.Failed} | " +
        $"{term.AverageScore:F2}");
}
Console.WriteLine("========================================D-10================================");
// D10

string[] codes = ["CS999", "OLD101", "OLD102"];

string retireSql =
    """
    UPDATE academic.Courses
    SET IsActive = @Inactive
    WHERE Code IN @Codes
    AND IsActive = @Active
    """;

var parameters = new
{
    Codes = codes,
    Active = true,
    Inactive = false
};

// First run
var firstRun = await connection.ExecuteAsync(
    retireSql,
    parameters);

Console.WriteLine($"First run: {firstRun} courses retired.");

// Second run
var secondRun = await connection.ExecuteAsync(
    retireSql,
    parameters);

Console.WriteLine($"Second run: {secondRun} courses retired.");


Console.WriteLine("========================================B-01================================");
// B01 - Bulk Job

// Initialize RepoDb

BulkHelper.Initialize();


// Step 1 - Read Excel

string filePath = Path.Combine(
    AppContext.BaseDirectory,
    "..", "..", "..", "..",
    "LmsLinq",
    "student-updates.xlsx");

using var workbook = new XLWorkbook(filePath);

var worksheet = workbook.Worksheet("Students");

var rows = worksheet.RowsUsed().Skip(1);


// Step 3 - Load existing students

var existingStudents =
    await connection.QueryAsync<StudentBulkUpdate>(
        """
        SELECT StudentNumber, CurrentGpa
        FROM [identity].StudentProfiles
        """);


// HashSet for checking student numbers

var studentNumbers = existingStudents
    .Select(student => student.StudentNumber)
    .ToHashSet(StringComparer.OrdinalIgnoreCase);


// Dictionary for keeping original GPA

var currentGpas = existingStudents.ToDictionary(
    student => student.StudentNumber,
    student => student.CurrentGpa,
    StringComparer.OrdinalIgnoreCase);


// Dictionary for removing duplicates

var validUpdates =
    new Dictionary<string, StudentBulkUpdate>(
        StringComparer.OrdinalIgnoreCase);


// Counters

int rowsInFile = 0;
int rejected = 0;
int invalidGpa = 0;
int unknownStudents = 0;
int duplicatesRemoved = 0;


// Read Excel rows

foreach (var row in rows)
{
    rowsInFile++;


    // Step 1 & 2 - Read and clean data

    string studentNumber =
        row.Cell(1).GetString().Trim();

    string gpaText =
        row.Cell(2).GetString().Trim();

    string phone =
        row.Cell(3).GetFormattedString().Trim();

    decimal? gpa = null;


    // Step 2 - Validate GPA

    if (!string.IsNullOrWhiteSpace(gpaText))
    {
        if (!row.Cell(2).TryGetValue<decimal>(
                out decimal parsedGpa)
            || parsedGpa < 0
            || parsedGpa > 4)
        {
            rejected++;
            invalidGpa++;

            Console.WriteLine($"Row {row.RowNumber()}: Invalid GPA");


            continue;
        }

        gpa = parsedGpa;
    }


    // Step 3 - Check student number

    if (!studentNumbers.Contains(studentNumber))
    {
        rejected++;
        unknownStudents++;

        Console.WriteLine($"Row {row.RowNumber()}: Unknown student number");


        continue;
    }


    // Step 4 - Empty GPA: keep current GPA

    if (gpa == null)
    {
        gpa = currentGpas[studentNumber];
    }


    // Step 4 - Empty phone: save NULL

    string? emergencyPhone =
        string.IsNullOrWhiteSpace(phone)
            ? null
            : phone;


    // Step 5 - Check duplicate students

    if (validUpdates.ContainsKey(studentNumber))
    {
        duplicatesRemoved++;
    }


    // Last valid row wins

    validUpdates[studentNumber] = new StudentBulkUpdate
    {
        StudentNumber = studentNumber,

        CurrentGpa = gpa,

        EmergencyContactPhone = emergencyPhone
    };
}


// Convert Dictionary values to List

var updates = validUpdates.Values.ToList();


// Step 6 - Bulk Update


// Open connection

if (connection.State != ConnectionState.Open)
{
    await connection.OpenAsync();
}


// Start transaction

using var bulkTransaction = connection.BeginTransaction();

int updatedRows;

try
{
    // Call BulkHelper instead of RepoDb directly

    updatedRows = updates.Count == 0
                        ? 0
                        : await BulkHelper.UpdateStudentsAsync(
                            connection,
                            updates,
                            bulkTransaction);


    // Save all changes

    bulkTransaction.Commit();
}
catch
{
    // Rollback if any error occurs

    if (bulkTransaction.Connection != null)
    {
        bulkTransaction.Rollback();
    }

    throw;
}


// Step 7 - Report

Console.WriteLine($"Rows in file: {rowsInFile:N0}");

Console.WriteLine(
    $"Rejected: {rejected} " +
    $"({unknownStudents} unknown student number, " +
    $"{invalidGpa} invalid GPA)");

Console.WriteLine(
    $"Duplicates removed: {duplicatesRemoved}");

Console.WriteLine(
    $"Sent to database: {updates.Count:N0}");

Console.WriteLine(
    $"Updated in database: {updatedRows:N0}");



public class TermStats
{
    public string TermCode { get; set; } = "";

    public int Enrolled { get; set; }

    public int Completed { get; set; }

    public int Failed { get; set; }

    public decimal? AverageScore { get; set; }
}

record CourseRow(
     string Code,
     string Title,
     decimal CreditHours,
     string DepartmentName);


class LoginUser
{
    public long Id { get; set; }
    public string FirstName { get; set; } = "";
    public byte Status { get; set; }
}

record RegistrarCourseRow(
    string Code,
    string Title,
    decimal CreditHours);

record Dashboard(int ActiveStudents, int OpenSections, int UnpaidInvoices);

public class SectionReport
{
    public string SectionCode { get; set; } = "";
    public string CourseCode { get; set; } = "";
    public string CourseTitle { get; set; } = "";
    public int StudentsCount { get; set; }
}