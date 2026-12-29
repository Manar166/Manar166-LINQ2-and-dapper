using LmsLinq;
using LmsLinq.Data;
using LmsLinq.Models;
using System.Numerics;
Console.OutputEncoding = System.Text.Encoding.UTF8;

// Pure C# (.NET 10) in-memory LMS — practice LINQ against real-shaped data.
var db = LmsDb.CreateSeeded(seed: 42);

//Q-1

var readyCourses = db.CourseList
    .Where(course => course.Code.StartsWith("AI",StringComparison.OrdinalIgnoreCase)&&course.IsActive && course.CreditHours >= 3 && course.Modules.Any(module => module.IsPublished))
    .Select(course => new
    {
        course.Code,
        course.Title,
        course.CreditHours,
        PublishedModules = course.Modules.Count(module => module.IsPublished)


    })
    .OrderByDescending(course => course.CreditHours)
    .ThenBy(course => course.Title);


foreach (var course in readyCourses)
{
    Console.WriteLine(
        $"{course.Code} | {course.Title} | " +
        $"{course.CreditHours} | {course.PublishedModules}");
}




//Q-2

Console.WriteLine("===============================Q-02=================");

var csInstructors = db.CourseList
    .Where(course=>course.Department.Code == "CS")
    .SelectMany(course=>course.Sections)
    .Where(section => section.Term.TermCode == "2026-SPRING")
    .SelectMany(section=>section.Instructors,
                (section, assignment) => new 
                {
                    Section=section,
                    Instructor= assignment.Instructor
                }
    
    )

   .GroupBy(item => item.Instructor)
   .Select(group => new {
          FullName= group.Key.User.FirstName +" " + group.Key.User.LastName,
       AcademicTitle = group.Key.AcademicTitle,
          Sections = group.Count(),

       DifferentCourses = group.Select(item => item.Section.CourseId).Distinct().Count()
            
   })
    .OrderByDescending(instructor => instructor.Sections);

foreach (var instructor in csInstructors)
{
    Console.WriteLine(
        $"{instructor.FullName} | " +
        $"{instructor.AcademicTitle} | " +
        $"{instructor.Sections} | " +
        $"{instructor.DifferentCourses}");
}

Console.WriteLine("===============================Q-03=================");

// Q03

var averageScores = db.EnrollmentList

    .Where(enrollment => enrollment.FinalScore != null)

    .GroupBy(enrollment => new
    {
        enrollment.Section.Term.TermCode,

        enrollment.Section.Term.StartDate,

        DepartmentCode =
            enrollment.Section.Course.Department.Code
    })

    .Where(group => group.Count() >= 50)

    .Select(group => new
    {
        group.Key.TermCode,

        group.Key.StartDate,

        group.Key.DepartmentCode,

        Graded = group.Count(),

        AverageScore = group.Average(enrollment =>
            enrollment.FinalScore)
    })

    .OrderBy(department => department.StartDate)

    .ThenByDescending(department => department.AverageScore);


// Print

foreach (var department in averageScores)
{
    Console.WriteLine(
        $"{department.TermCode} | " +
        $"{department.DepartmentCode} | " +
        $"{department.Graded} | " +
        $"{department.AverageScore:F2}");
}


Console.WriteLine("===============================Q-04=================");


var debtStudents = db.InvoiceList
    .AggregateBy(invoice=>invoice.Student,
                 (Invoices: 0, TotalDebt: 0m),
                 (total,invoice)=>(total.Invoices +1, total.TotalDebt += invoice.TotalAmount - invoice.PaidAmount))
    .Where(item => item.Value.TotalDebt > 15000)
       .Select(item => new
       {
           item.Key.StudentNumber,
           StudentName = item.Key.User.FirstName + " " +
                      item.Key.User.LastName,
           item.Value.Invoices,
           item.Value.TotalDebt
       })
  .OrderByDescending(item => item.TotalDebt);

foreach (var student in debtStudents)
{
    Console.WriteLine(
        $"{student.StudentNumber} | " +
        $"{student.StudentName} | " +
        $"{student.Invoices} | " +
        $"{student.TotalDebt:F2}");
}


//var debtStudents = db.StudentList
//    .SelectMany(student => student.Invoices)
//    .Where(invoice => invoice.TotalAmount - invoice.PaidAmount > 0)
//    .GroupBy(invoice => invoice.Student)
//    .Select(group => new
//    {
//        group.Key.StudentNumber,
//        group.Key.User.FirstName,
//        group.Key.User.LastName,
//        TotalDebt = group.Sum(invoice => invoice.TotalAmount - invoice.PaidAmount),
//        Invoices = group.Count()
//    })
//    .Where(group=>group.TotalDebt>15000)
//    .OrderByDescending(student => student.TotalDebt);




Console.WriteLine("===============================Q-05=================");

var termFinance=db.AcademicTermList
            .LeftJoin(
                    db.InvoiceList,
                    term=>term.Id,
                    invoice=>invoice.TermId,
                    (term, invoices) => new {Term=term, Invoices=invoices }
            )
            .GroupBy(item => item.Term)
            .Select(group => new { 
                    group.Key.TermCode,
                    group.Key.Id,
                    Invoices=group.Count(item=>item.Invoices!=null),
                    Billed=group.Sum(item=>item.Invoices?.TotalAmount ?? 0),
                    Collected=group.Sum(item => item.Invoices?.PaidAmount ?? 0)

            })
            .OrderBy(term => term.Id);

foreach (var term in termFinance)
{
    Console.WriteLine(
        $"{term.TermCode} | " +
        $"{term.Invoices} | " +
        $"{term.Billed:N0} | " +
        $"{term.Collected:N0}");
}

Console.WriteLine("===============================Q-06=================");

var failedThenPassed = db.EnrollmentList
            .Where(enrollment => enrollment.EnrollmentStatus.Code == "FAILED")
            .SelectMany(failed => failed.Student.Enrollments
                        .Where(enrollment => enrollment.EnrollmentStatus.Code == "COMPLETED"
                             && enrollment.Section.CourseId == failed.Section.CourseId
                             && enrollment.Section.Term.StartDate > failed.Section.Term.StartDate
                             && enrollment.FinalScore >= enrollment.Section.Course.PassingScore),
                    (failed, enrollment) => new { Failed = failed, Passed = enrollment })

            .Select(item => new
            {
                item.Failed.Student.StudentNumber,
                item.Failed.Section.Course.Code,
                FailedIn = item.Failed.Section.Term.TermCode,
                PassedIn = item.Passed.Section.Term.TermCode,
                item.Passed.FinalScore
            });

foreach (var student in failedThenPassed)
{
    Console.WriteLine(
        $"{student.StudentNumber} | {student.Code} | " +
        $"{student.FailedIn} | {student.PassedIn} | " +
        $"{student.FinalScore:F2}");
}


Console.WriteLine("===============================Q-07=================");

var completedCouses = db.EnrollmentList
    .Where(enrollment => enrollment.Student.StudentNumber == "S202000001" && enrollment.EnrollmentStatus.Code == "COMPLETED")
    .Select(enrollment=>enrollment.Section.CourseId);

var incompleteCourses = db.StudentList
             .Where(student => student.StudentNumber == "S202000001")
             .SelectMany(student => student.Memberships)
              .Where(membership => membership.IsActive && !membership.IsDeleted)
              .SelectMany(membership => membership.Program.ProgramCourses)
              .Where(programCourse => programCourse.IsRequired)
              .ExceptBy(completedCouses, programCourse => programCourse.CourseId)
            .Select(programCourse => new
             {
                 programCourse.RecommendedTerm,
                 programCourse.Course.Code,
                 programCourse.Course.Title
             })
                .OrderBy(course => course.RecommendedTerm)
                .ThenBy(course => course.Code);

foreach (var course in incompleteCourses)
{
    Console.WriteLine(
        $"{course.RecommendedTerm} | {course.Code} | {course.Title}");
}


Console.WriteLine("===============================Q-08=================");

var busiestSection = db.SectionList
    .Where(section => section.Term.TermCode == "2026-SPRING")
    .SelectMany(section => section.Enrollments)
    .Where(enrollment => enrollment.EnrollmentStatus.Code == "ENROLLED")
    .GroupBy(enrollment => enrollment.Section)
    .MaxBy(group => group.Count())?.Key;


if (busiestSection is not null)
{
    var instructors = busiestSection.Instructors
        .Select(instructor => new
        {
            Role = "Instructor",
            Email = instructor.Instructor.User.Email
        });
    var students = busiestSection.Enrollments
       .Where(enrollment =>
           enrollment.EnrollmentStatus.Code == "ENROLLED")
       .Select(enrollment => new
       {
           Role = "Student",
           Email = enrollment.Student.User.Email
       });

    var recipients = instructors
        .UnionBy(students, person => person.Email);

    foreach (var person in recipients)
    {
        Console.WriteLine(
            $"{busiestSection.SectionCode} | " +
            $"{person.Role} | " +
            $"{person.Email}");
    }
}

Console.WriteLine("===============================Q-09=================");
// Q-09 (very hard)


// Step 1: Create Lookup 

var gradedEnrollmentsLookup = db.EnrollmentList

    .Where(enrollment => enrollment.FinalScore != null)

    .ToLookup(enrollment => (
        enrollment.StudentId,
        enrollment.Section.CourseId));


// Step 2: Get current CS enrollments

var missingPrerequisites = db.EnrollmentList

    .Where(enrollment =>

        enrollment.Section.Term.TermCode == "2026-SPRING" &&

        enrollment.Section.Course.Department.Code == "CS" &&

        enrollment.EnrollmentStatus.Code == "ENROLLED")


    // Step 3: Get prerequisites each enrollment with it's Prequisite

    .SelectMany(
        enrollment => enrollment.Section.Course.Prerequisites,

        (enrollment, prerequisite) => new
        {
            Enrollment = enrollment,

            Prerequisite = prerequisite
        })


    // Step 4: Check if prerequisite was never passed

    .Where(item =>

        !gradedEnrollmentsLookup[
            (
                item.Enrollment.StudentId,

                item.Prerequisite.PrerequisiteCourseId
            )
        ].Any(attempt =>

            attempt.FinalScore >=
            item.Prerequisite.MinimumGradePercent))


    // Step 5: Select required data

    .Select(item => new
    {
        item.Enrollment.Student.StudentNumber,

        EnrolledCourse =
            item.Enrollment.Section.Course.Code,

        MissingPrerequisite =
            item.Prerequisite.PrerequisiteCourse.Code,

        MinimumGrade =
            item.Prerequisite.MinimumGradePercent
    })


    .OrderBy(item => item.EnrolledCourse)

    .ThenBy(item => item.StudentNumber);


// Print

foreach (var item in missingPrerequisites)
{
    Console.WriteLine(
        $"{item.StudentNumber} | " +
        $"{item.EnrolledCourse} | " +
        $"{item.MissingPrerequisite} | " +
        $"{item.MinimumGrade}");
}


Console.WriteLine("===============================Q-10=================");


var Sections = db.SectionList
    .Where(section => section.Term.TermCode == "2026-SPRING")
    .ToDictionary(section => section.Id);


var OverDuSections = Sections.Values
    .Select(section => new
    {
        section.SectionCode,
        CourseCode = section.Course.Code,
        section.Capacity,
        Enrolled = section.Enrollments.Count(enrollment => enrollment.EnrollmentStatus.CountsTowardCapacity),

    })
    .Where(item => item.Enrolled > item.Capacity)
    .Select(section => new
    {
        section.SectionCode,
        section.CourseCode,
        section.Capacity,
        section.Enrolled,
        OverBy = section.Enrolled - section.Capacity
    })
    .OrderByDescending(section => section.OverBy);


foreach (var item in OverDuSections)
{
    Console.WriteLine(
        $"{item.SectionCode} | {item.CourseCode} | " +
        $"{item.Capacity} | {item.Enrolled} | {item.OverBy}");
}



Console.WriteLine("===============================Q-11=================");

// Q11

var gradedEnrollments = db.EnrollmentList
    .Where(enrollment =>
        enrollment.Section.Term.TermCode == "2025-SPRING" &&
        enrollment.Section.Course.Department.Code == "CS" &&
        !string.IsNullOrWhiteSpace(enrollment.FinalGrade))
    .ToList();

var result = gradedEnrollments
    .CountBy(enrollment => enrollment.FinalGrade!)
    .Select(grade => new
    {
        Grade = grade.Key,
        Students = grade.Value,
        Percent = grade.Value * 100.0 / gradedEnrollments.Count
    })
    .OrderBy(item => item.Grade)
    .ToList();

foreach (var item in result)
{
    Console.WriteLine(
        $"{item.Grade} | {item.Students} | {item.Percent:F1}%");
}

Console.WriteLine("===============================Q-12=================");

// Q12

var studyPaths = db.ProgramList

    .Where(program => program.IsActive)

    .Select(program => new
    {
        ProgramCode = program.Code,

        StudyPath = program.ProgramCourses

            .Where(programCourse => programCourse.IsRequired)

            .OrderBy(programCourse => programCourse.RecommendedTerm)

            .ThenBy(programCourse => programCourse.Course.Code)

            .Take(5)

            .Select(programCourse => programCourse.Course.Code)

            .Aggregate((path, code) => path + " → " + code)
    })

    .OrderBy(program => program.ProgramCode);


foreach (var program in studyPaths)
{
    Console.WriteLine(
        $"{program.ProgramCode} | {program.StudyPath}");
}

Console.WriteLine("===============================Q-13=================");


var scadularer=db.CourseList
    .Where(course=> course.Department.Code=="CS"&&course.Sections.Count()>1)
    .Select(course=>new
    {
        CourseCode=course.Code,
        Sections=course.Sections.Where(section=>section.Term.TermCode== "2026-SPRING")
    })
    .Where(course => course.Sections.Count() > 1)
    .Select(course => new 
            {
             CourseCode = course.CourseCode,

        Busiest = course.Sections.MaxBy(section=>section.Enrollments.Count()),
        Quietest = course.Sections.MinBy(section => section.Enrollments.Count())
    })
      .OrderBy(course => course.CourseCode);

foreach (var item in scadularer)
{
    Console.WriteLine(
        $"{item.CourseCode} | " +
        $"{item.Busiest!.SectionCode} | " +
        $"{item.Busiest.Enrollments.Count()} | " +
        $"{item.Quietest!.SectionCode} | " +
        $"{item.Quietest.Enrollments.Count()}");
}

Console.WriteLine("===============================Q-14=================");


var Examstudents = db.EnrollmentList
        .Where(enrollment => enrollment.Section.Course.Code == "CS101" && enrollment.EnrollmentStatus.Code == "ENROLLED"&& enrollment.Section.Term.TermCode == "2026-SPRING")
        .OrderBy(enrollment => enrollment.Student.User.LastName)
        .ThenBy(enrollment => enrollment.Student.User.FirstName)
        .Chunk(40)
        .Select((hall, index) => new
        {
            Hall = $"Hall {index + 1}",
            Seats = hall.Length,
            First = hall.First().Student.StudentNumber,
            Last = hall.Last().Student.StudentNumber

        });

foreach (var item in Examstudents)
{
    Console.WriteLine(
        $"{item.Hall} | {item.Seats} | " +
        $"{item.First} | {item.Last}");
}
Console.WriteLine("===============================Q-15=================");

int PageSize = 10;
int PageNumber = 3;

var LeaderBoardGpa = db.StudentList.Where(student => student.CurrentGpa.HasValue)
            .OrderByDescending(student => student.CurrentGpa)
            .ThenBy(student => student.StudentNumber)
            .Index()
            .Select(item => new
            {
                Rank = item.Index + 1,
                item.Item.StudentNumber,
                FullName = item.Item.User.FirstName + " " + item.Item.User.LastName,
                item.Item.CurrentGpa,

            });


var page3= LeaderBoardGpa
            .Skip((PageNumber - 1) * PageSize)
            .Take(PageSize);


var rank100 = LeaderBoardGpa.ElementAtOrDefault(99);


foreach (var student in page3)
{
    Console.WriteLine(
        $"{student.Rank} | {student.StudentNumber} | " +
        $"{student.FullName} | {student.CurrentGpa}");
}

if (rank100 != null)
{
    Console.WriteLine(
        $"{rank100.Rank} | {rank100.StudentNumber} | " +
        $"{rank100.FullName} | {rank100.CurrentGpa}");
}
Console.WriteLine("===============================Q-16=================");

var mostGradedCourse = db.EnrollmentList
    .Where(enrollment => enrollment.FinalScore != null)
    .GroupBy(enrollment => enrollment.Section.Course)
    .MaxBy(group => group.Count());



if (mostGradedCourse != null)
{
    var LastFiveTerms = mostGradedCourse
        .GroupBy(group => group.Section.Term)
        .Select(group => new
        {
            group.Key.TermCode,
            group.Key.StartDate,
            Average = group.Average(enrollment => enrollment.FinalScore)

        })
        .OrderBy(term => term.StartDate)
        .TakeLast(5)
        .ToList();

    var Theresult= LastFiveTerms.Zip(LastFiveTerms.Skip(1), (previous, current) => new
    {

        CourseCode= mostGradedCourse.Key.Code,
        TermCode=current.TermCode,
        AverageScore = current.Average,
        Change = current.Average - previous.Average




    });
    foreach (var term in Theresult)
    {
        Console.WriteLine(
            $"{term.CourseCode} | " +
            $"{term.TermCode} | " +
            $"{term.AverageScore:F2} | " +
            $"{term.Change:+0.00;-0.00;0.00}");
    }



}




Console.WriteLine("===============================Q-17=================");

var PaidByWallet = db.PaymentList
    .Where(payment => payment.PaymentMethod.Code == "WALLET")
    .Select(payment => payment.Invoice.StudentId)
    .ToHashSet();

var studentsWallet = db.StudentList
    .Where(student => PaidByWallet.Contains(student.Id)
           && student.Invoices.Any(invoice => invoice.PaidAmount < invoice.TotalAmount))
    .Select(student => new {
        student.StudentNumber,
        FullName=student.User.FirstName+" " + student.User.LastName,
        OpenInvoices=student.Invoices.Count(invoice => invoice.PaidAmount < invoice.TotalAmount),
        Remaining=student.Invoices.Where(invoice => invoice.PaidAmount < invoice.TotalAmount)
                   .Sum(invoice => invoice.TotalAmount-invoice.PaidAmount )

    })
   .OrderByDescending(student => student.Remaining);


// Print

foreach (var student in studentsWallet)
{
    Console.WriteLine(
        $"{student.StudentNumber} | " +
        $"{student.FullName} | " +
        $"{student.OpenInvoices} | " +
        $"{student.Remaining:N0}");
}

Console.WriteLine("===============================Q-18=================");


var atRiskStudents = db.EnrollmentList
    .OrderByDescending(enrollment=>enrollment.EnrolledAtUtc)
    .DistinctBy(enrollment => enrollment.StudentId)
    .Where(enrollment => enrollment.EnrollmentStatus.Code == "DROPPED" || enrollment.EnrollmentStatus.Code == "WITHDRAWN")
    .Select(enrollment => new
    {
        enrollment.Student.StudentNumber,
        CourseCode = enrollment.Section.Course.Code,
        Status = enrollment.EnrollmentStatus.Name,
        EnrolledOn = enrollment.EnrolledAtUtc
    })
    .OrderBy(student => student.StudentNumber);

foreach (var student in atRiskStudents)
{
    Console.WriteLine(
        $"{student.StudentNumber} | " +
        $"{student.CourseCode} | " +
        $"{student.Status} | " +
        $"{student.EnrolledOn:yyyy-MM-dd}");
}

Console.WriteLine("===============================Q-19=================");
// Q19

var hardestQuestions = db.AttemptAnswerList

    .Where(answer => answer.SelectedChoice != null)

    .GroupBy(answer => answer.Question)

    .Where(group => group.Count() >= 50)

    .Select(group => new
    {
        QuestionId = group.Key.Id,

        Prompt = group.Key.Prompt.Length > 30
            ? group.Key.Prompt[..30] + "…"
            : group.Key.Prompt,

        Answers = group.Count(),

        CorrectPercent = group.Count(answer =>
            answer.SelectedChoice!.IsCorrect)
            * 100.0 / group.Count()
    })

    .OrderBy(question => question.CorrectPercent)

    .Take(10);


// Print

foreach (var question in hardestQuestions)
{
    Console.WriteLine(
        $"{question.QuestionId} | " +
        $"{question.Prompt} | " +
        $"{question.Answers} | " +
        $"{question.CorrectPercent:F1}%");
}



Console.WriteLine("===============================Q-20=================");

// Q20

var studentsCourses = db.StudentList

    .SelectMany(student => student.Memberships)

    .Where(membership =>
        membership.IsActive &&
        !membership.IsDeleted)

    .Select(membership => new
    {
        membership.Student,

        membership.Program,

        RequiredCourses = membership.Program.ProgramCourses

            .Where(programCourse =>
                programCourse.IsRequired &&
                programCourse.RecommendedTerm == 1)
    });


var passedStudents = studentsCourses

    .Where(item => item.RequiredCourses.Any())

    .Where(item => item.RequiredCourses.All(course =>

        item.Student.Enrollments.Any(enrollment =>

            enrollment.Section.CourseId == course.CourseId &&

            enrollment.FinalScore >= course.Course.PassingScore)))

    .Select(item => new
    {
        ProgramCode = item.Program.Code,

        item.Student.StudentNumber,

        StudentName = item.Student.User.FirstName + " " +
                      item.Student.User.LastName,

        FirstTermCourses = item.RequiredCourses.Count()
    })

    .OrderBy(item => item.ProgramCode)

    .ThenBy(item => item.StudentNumber);


foreach (var student in passedStudents)
{
    Console.WriteLine(
        $"{student.ProgramCode} | " +
        $"{student.StudentNumber} | " +
        $"{student.StudentName} | " +
        $"{student.FirstTermCourses}");
}





// gpa > 2


// selectMany => allow projection
// source => studentProfile
// target => ernrollments
var names = db.DepartmentList
    .Where(d => d.Code == "CS")
    .SelectMany(d => d.Courses)
    .SelectMany(c => c.Sections)
    .Where(s => s.Term.TermCode == "2026-SPRING")
    .SelectMany(s => s.Instructors)
    .Select(t => t.Instructor.User.FirstName)
    .Distinct();