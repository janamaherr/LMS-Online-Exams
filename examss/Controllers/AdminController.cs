using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using examss.Models;
using examss.Data;
using System.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory.Database;
using Microsoft.EntityFrameworkCore;
using System.Configuration;
using static System.Runtime.InteropServices.JavaScript.JSType;
using Microsoft.AspNetCore.Authorization;

namespace examss.Controllers
{
    public class AdminController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration configuration;
        private readonly ILogger<HomeController> _logger;
        public AdminController(IConfiguration configuration, ILogger<HomeController> logger, AppDbContext context)
        {
            this.configuration = configuration;
            _logger = logger;
            _context = context;
        }
        [Authorize(Roles = "Admin")]
        public IActionResult AdminPage(int page = 1, int pageSize = 5, string search = "")
        {
            List<User> users = new List<User>();
            bool hasMoreRecords = false;

            string connectionString = configuration.GetConnectionString("DefaultConnection");

            using (SqlConnection connection = new SqlConnection(connectionString))
            {
                connection.Open();

                // Get records for current page
                string query = @"
            SELECT user_id, email, password
            FROM [User] 
            WHERE (@Search IS NULL OR email LIKE '%' + @Search + '%')
            ORDER BY user_id
            OFFSET @Offset ROWS 
            FETCH NEXT @FetchRows ROWS ONLY";

                using (var command = new SqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@Search", string.IsNullOrEmpty(search) ? DBNull.Value : (object)search);
                    command.Parameters.AddWithValue("@Offset", (page - 1) * pageSize);
                    command.Parameters.AddWithValue("@FetchRows", pageSize + 1);

                    using (var reader = command.ExecuteReader())
                    {
                        int count = 0;
                        while (reader.Read())
                        {
                            if (users.Count < pageSize)
                            {
                                users.Add(new User
                                {
                                    UserId = reader.GetInt32(0),
                                    Email = reader.GetString(1),
                                    Password = reader.GetString(2)
                                });
                            }
                            else
                            {
                                hasMoreRecords = true;
                                break;
                            }
                        }
                    }
                }
            }

            ViewBag.CurrentPage = page;
            ViewBag.HasMoreRecords = hasMoreRecords;
            return View(users);
        }

        [Authorize(Roles = "Admin")]
        public IActionResult createexam()
        {
            return View(); // This will render CreateExam.cshtml
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        public IActionResult CreateExam(string name, string description, DateTime date)
        {
            string connectionString = configuration.GetConnectionString("DefaultConnection");

            try
            {
                using (SqlConnection connection = new SqlConnection(connectionString))
                {
                    connection.Open();
                    using (var command = new SqlCommand(
                        "INSERT INTO [Exam] (admin_id, name, description, date) " +
                        "VALUES (@admin_id, @name, @description, @date)",
                        connection))
                    {
                        command.Parameters.AddWithValue("@admin_id", 1); // Replace with actual admin ID
                        command.Parameters.AddWithValue("@name", name);
                        command.Parameters.AddWithValue("@description", description ?? (object)DBNull.Value);
                        command.Parameters.AddWithValue("@date", date);
                        command.ExecuteNonQuery();
                    }
                }

                TempData["SuccessMessage"] = "Exam created successfully!";
                return RedirectToAction("ViewExams");
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error creating exam: {ex.Message}";
                return RedirectToAction("CreateExam");
            }
        }

        [Authorize(Roles = "Admin")]
        public IActionResult ViewExams(int examPage = 1, int examPageSize = 5, string examSearch = "")
        {
            List<Exam> exams = new List<Exam>();
            bool examHasMoreRecords = false;

            string connectionString = configuration.GetConnectionString("DefaultConnection");

            using (SqlConnection connection = new SqlConnection(connectionString))
            {
                connection.Open();

                // First, update all exam grades with the sum of question points
                string updateQuery = @"
            UPDATE e
            SET e.exam_grade = (
                SELECT COALESCE(SUM(q.question_points), 0)
                FROM Questions q
                WHERE q.exam_id = e.exam_id
            )
            FROM Exam e";

                using (var updateCommand = new SqlCommand(updateQuery, connection))
                {
                    updateCommand.ExecuteNonQuery();
                }

                // Then fetch the paginated exam data
                string selectQuery = @"
            SELECT exam_id, admin_id, name, description, date, exam_grade
            FROM [Exam] 
            WHERE (@Search IS NULL OR 
                  name LIKE '%' + @Search + '%' OR 
                  description LIKE '%' + @Search + '%')
            ORDER BY exam_id
            OFFSET @Offset ROWS 
            FETCH NEXT @FetchRows ROWS ONLY";

                using (var command = new SqlCommand(selectQuery, connection))
                {
                    command.Parameters.AddWithValue("@Search", string.IsNullOrEmpty(examSearch) ? DBNull.Value : (object)examSearch);
                    command.Parameters.AddWithValue("@Offset", (examPage - 1) * examPageSize);
                    command.Parameters.AddWithValue("@FetchRows", examPageSize + 1);

                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            if (exams.Count < examPageSize)
                            {
                                exams.Add(new Exam
                                {
                                    ExamId = reader.GetInt32(0),
                                    AdminId = reader.GetInt32(1),
                                    Name = reader.GetString(2),
                                    description = reader.IsDBNull(3) ? null : reader.GetString(3),
                                    date = reader.GetDateTime(4),
                                    exam_grade = reader.IsDBNull(5) ? 0 : reader.GetInt32(5)
                                });
                            }
                            else
                            {
                                examHasMoreRecords = true;
                                break;
                            }
                        }
                    }
                }
            }

            ViewBag.ExamCurrentPage = examPage;
            ViewBag.ExamHasMoreRecords = examHasMoreRecords;
            ViewBag.ExamSearch = examSearch;
            return View(exams);
        }
        [Authorize(Roles = "Admin")]
        public IActionResult AddQuestions(int examId)
        {
            ViewBag.ExamId = examId;
            return View();
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        public async Task<IActionResult> AddQuestions(int examId, string questionText, int questionPoints, string questionType,
           List<string> options, List<int> correctOptionIndices, IFormFile questionImage, string shortAnswer)
        {
            string connectionString = configuration.GetConnectionString("DefaultConnection");
            string imagePath = null;

            try
            {
                // Handle image upload if present
                if (questionImage != null && questionImage.Length > 0)
                {
                    var uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "question-images");
                    if (!Directory.Exists(uploadsFolder))
                    {
                        Directory.CreateDirectory(uploadsFolder);
                    }

                    var uniqueFileName = Guid.NewGuid().ToString() + "_" + questionImage.FileName;
                    var filePath = Path.Combine(uploadsFolder, uniqueFileName);

                    using (var fileStream = new FileStream(filePath, FileMode.Create))
                    {
                        await questionImage.CopyToAsync(fileStream);
                    }

                    imagePath = "/question-images/" + uniqueFileName;
                }

                using (SqlConnection connection = new SqlConnection(connectionString))
                {
                    connection.Open();
                    using (var transaction = connection.BeginTransaction())
                    {
                        try
                        {
                            // Insert question with type and image path
                            int questionId;
                            using (var cmd = new SqlCommand(
                                @"INSERT INTO Questions (exam_id, question_text, question_points, question_type, image_path) 
                      OUTPUT INSERTED.question_id
                      VALUES (@examId, @questionText, @questionPoints, @questionType, @imagePath)",
                                connection, transaction))
                            {
                                cmd.Parameters.AddWithValue("@examId", examId);
                                cmd.Parameters.AddWithValue("@questionText", questionText);
                                cmd.Parameters.AddWithValue("@questionPoints", questionPoints);
                                cmd.Parameters.AddWithValue("@questionType", questionType);
                                cmd.Parameters.AddWithValue("@imagePath", imagePath ?? (object)DBNull.Value);
                                questionId = (int)cmd.ExecuteScalar();
                            }

                            // Handle different question types
                            if (questionType == "Single MCQ" || questionType == "Multiple MCQ" || questionType == "True/False")
                            {
                                // For True/False, we always use these options
                                if (questionType == "True/False")
                                {
                                    options = new List<string> { "True", "False" };
                                    // If no correct answer was selected, default to True (index 0)
                                    if (correctOptionIndices == null || correctOptionIndices.Count == 0)
                                    {
                                        correctOptionIndices = new List<int> { 0 };
                                    }
                                }

                                // Validate we have options
                                if (options == null || options.Count == 0)
                                {
                                    throw new Exception("Options are required for this question type");
                                }

                                // Insert all options
                                for (int i = 0; i < options.Count; i++)
                                {
                                    using (var cmd = new SqlCommand(
                                        @"INSERT INTO Options (question_id, option_text, correct_answer)
                              VALUES (@questionId, @optionText, @isCorrect)",
                                        connection, transaction))
                                    {
                                        cmd.Parameters.AddWithValue("@questionId", questionId);
                                        cmd.Parameters.AddWithValue("@optionText", options[i]);
                                        cmd.Parameters.AddWithValue("@isCorrect",
                                            correctOptionIndices != null && correctOptionIndices.Contains(i));
                                        cmd.ExecuteNonQuery();
                                    }
                                }
                            }
                            else if (questionType == "Short Answer" && !string.IsNullOrEmpty(shortAnswer))
                            {
                                using (var cmd = new SqlCommand(
                                    @"INSERT INTO Options (question_id, option_text, correct_answer)
                          VALUES (@questionId, @optionText, @isCorrect)",
                                    connection, transaction))
                                {
                                    cmd.Parameters.AddWithValue("@questionId", questionId);
                                    cmd.Parameters.AddWithValue("@optionText", shortAnswer);
                                    cmd.Parameters.AddWithValue("@isCorrect", true);
                                    cmd.ExecuteNonQuery();
                                }
                            }

                            transaction.Commit();
                            TempData["SuccessMessage"] = "Question added successfully!";
                            return RedirectToAction("ViewExams");
                        }
                        catch (Exception ex)
                        {
                            transaction.Rollback();
                            // Delete uploaded image if transaction fails
                            if (imagePath != null)
                            {
                                var filePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", imagePath.TrimStart('/'));
                                if (System.IO.File.Exists(filePath))
                                {
                                    System.IO.File.Delete(filePath);
                                }
                            }
                            TempData["ErrorMessage"] = $"Error: {ex.Message}";
                            return RedirectToAction("AddQuestions", new { examId });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // Delete uploaded image if operation fails
                if (imagePath != null)
                {
                    var filePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", imagePath.TrimStart('/'));
                    if (System.IO.File.Exists(filePath))
                    {
                        System.IO.File.Delete(filePath);
                    }
                }
                TempData["ErrorMessage"] = $"Error: {ex.Message}";
                return RedirectToAction("AddQuestions", new { examId });
            }
        }
        [Authorize(Roles = "Admin")]
        public IActionResult ViewQuestions(int examId, int questionPage = 1, int questionPageSize = 3, string questionSearch = "")
        {
            var questions = new List<Questions>();
            bool hasMoreRecords = false;

            string connectionString = configuration.GetConnectionString("DefaultConnection");
            int totalRecords;
            using (SqlConnection connection = new SqlConnection(connectionString))
            {
                connection.Open();

                // First, get the total count for pagination
                string countQuery = @"
SELECT COUNT(*) 
FROM Questions 
WHERE exam_id = @ExamId
AND (@Search IS NULL OR 
     question_text LIKE '%' + @Search + '%' OR 
     CAST(question_points AS VARCHAR) LIKE '%' + @Search + '%' OR
     question_type LIKE '%' + @Search + '%')";

                using (var countCommand = new SqlCommand(countQuery, connection))
                {
                    countCommand.Parameters.AddWithValue("@ExamId", examId);
                    countCommand.Parameters.AddWithValue("@Search", string.IsNullOrEmpty(questionSearch) ? DBNull.Value : (object)questionSearch);
                    totalRecords = (int)countCommand.ExecuteScalar();
                }

                // Calculate hasMoreRecords
                hasMoreRecords = (questionPage * questionPageSize) < totalRecords;

                // Get paginated questions - now including image_path
                string questionQuery = @"
SELECT 
    q.question_id, 
    q.question_text,
    q.question_points, 
    q.question_type,
    q.exam_id,
    q.image_path
FROM Questions q
WHERE q.exam_id = @ExamId
AND (@Search IS NULL OR 
     q.question_text LIKE '%' + @Search + '%' OR 
     CAST(q.question_points AS VARCHAR) LIKE '%' + @Search + '%' OR
     q.question_type LIKE '%' + @Search + '%')
ORDER BY q.question_id
OFFSET @Offset ROWS 
FETCH NEXT @PageSize ROWS ONLY";

                List<int> questionIds = new List<int>();

                using (var questionCommand = new SqlCommand(questionQuery, connection))
                {
                    questionCommand.Parameters.AddWithValue("@ExamId", examId);
                    questionCommand.Parameters.AddWithValue("@Search", string.IsNullOrEmpty(questionSearch) ? DBNull.Value : (object)questionSearch);
                    questionCommand.Parameters.AddWithValue("@Offset", (questionPage - 1) * questionPageSize);
                    questionCommand.Parameters.AddWithValue("@PageSize", questionPageSize);

                    using (var reader = questionCommand.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var question = new Questions
                            {
                                QuestionId = reader.GetInt32(0),
                                QuestionText = reader.GetString(1),
                                QuestionPoints = reader.GetInt32(2),
                                QuestionType = reader.GetString(3),
                                ExamId = reader.GetInt32(4),
                                ImagePath = reader.IsDBNull(5) ? null : reader.GetString(5),
                                Options = new List<Options>()
                            };
                            questions.Add(question);
                            questionIds.Add(question.QuestionId);
                        }
                    }
                }

                // Get options for the questions in one query
                if (questionIds.Any())
                {
                    string optionsQuery = @"
SELECT 
    options_id,
    option_text,
    correct_answer,
    question_id
FROM Options
WHERE question_id IN (" + string.Join(",", questionIds) + @")
ORDER BY question_id, options_id";

                    using (var optionsCommand = new SqlCommand(optionsQuery, connection))
                    {
                        using (var reader = optionsCommand.ExecuteReader())
                        {
                            var optionsDict = questions.ToDictionary(q => q.QuestionId, q => q.Options);

                            while (reader.Read())
                            {
                                var questionId = reader.GetInt32(3);
                                if (optionsDict.TryGetValue(questionId, out var optionsList))
                                {
                                    optionsList.Add(new Options
                                    {
                                        OptionId = reader.GetInt32(0),
                                        OptionText = reader.GetString(1),
                                        CorrectAnswer = reader.GetBoolean(2),
                                        QuestionId = questionId
                                    });
                                }
                            }
                        }
                    }
                }
            }

            ViewBag.ExamId = examId;
            ViewBag.QuestionsCurrentPage = questionPage;
            ViewBag.QuestionsTotalPages = (int)Math.Ceiling((double)totalRecords / questionPageSize);
            ViewBag.QuestionsHasMoreRecords = hasMoreRecords;
            ViewBag.QuestionsSearch = questionSearch;
            ViewBag.QuestionsPageSize = questionPageSize;

            return View(questions);
        }
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult DeleteExam(int id)
        {
            string connectionString = configuration.GetConnectionString("DefaultConnection");

            try
            {
                using (SqlConnection connection = new SqlConnection(connectionString))
                {
                    connection.Open();

                    // Delete answers related to questions in this exam
                    string deleteAnswersSql = @"
                DELETE FROM Answer 
                WHERE question_id IN (
                    SELECT question_id FROM Questions WHERE exam_id = @ExamId
                )";

                    using (SqlCommand cmd = new SqlCommand(deleteAnswersSql, connection))
                    {
                        cmd.Parameters.AddWithValue("@ExamId", id);
                        cmd.ExecuteNonQuery();
                    }

                    // Delete from Takes (student exam attempts)
                    string deleteTakesSql = "DELETE FROM Takes WHERE exam_id = @ExamId";

                    using (SqlCommand cmd = new SqlCommand(deleteTakesSql, connection))
                    {
                        cmd.Parameters.AddWithValue("@ExamId", id);
                        cmd.ExecuteNonQuery();
                    }

                    // Delete options for questions
                    string deleteOptionsSql = @"
                DELETE FROM Options 
                WHERE question_id IN (
                    SELECT question_id FROM Questions WHERE exam_id = @ExamId
                )";

                    using (SqlCommand cmd = new SqlCommand(deleteOptionsSql, connection))
                    {
                        cmd.Parameters.AddWithValue("@ExamId", id);
                        cmd.ExecuteNonQuery();
                    }

                    // Delete questions
                    string deleteQuestionsSql = "DELETE FROM Questions WHERE exam_id = @ExamId";

                    using (SqlCommand cmd = new SqlCommand(deleteQuestionsSql, connection))
                    {
                        cmd.Parameters.AddWithValue("@ExamId", id);
                        cmd.ExecuteNonQuery();
                    }

                    // Delete the exam itself
                    string deleteExamSql = "DELETE FROM Exam WHERE exam_id = @ExamId";

                    using (SqlCommand cmd = new SqlCommand(deleteExamSql, connection))
                    {
                        cmd.Parameters.AddWithValue("@ExamId", id);
                        int affectedRows = cmd.ExecuteNonQuery();

                        if (affectedRows > 0)
                        {
                            TempData["SuccessMessage"] = "Exam and related data deleted successfully!";
                        }
                        else
                        {
                            TempData["ErrorMessage"] = "Exam not found!";
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error deleting exam: {ex.Message}";
            }

            return RedirectToAction("ViewExams");
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult DeleteQuestion(int id, int examId)
        {
            string connectionString = configuration.GetConnectionString("DefaultConnection");

            try
            {
                using (SqlConnection connection = new SqlConnection(connectionString))
                {
                    connection.Open();

                    // First delete all options for this question
                    string deleteOptionsSql = "DELETE FROM Options WHERE question_id = @QuestionId";
                    using (SqlCommand optionsCommand = new SqlCommand(deleteOptionsSql, connection))
                    {
                        optionsCommand.Parameters.AddWithValue("@QuestionId", id);
                        optionsCommand.ExecuteNonQuery();
                    }

                    // Then delete the question itself
                    string deleteQuestionSql = "DELETE FROM Questions WHERE question_id = @QuestionId";
                    using (SqlCommand questionCommand = new SqlCommand(deleteQuestionSql, connection))
                    {
                        questionCommand.Parameters.AddWithValue("@QuestionId", id);
                        int affectedRows = questionCommand.ExecuteNonQuery();

                        if (affectedRows > 0)
                        {
                            TempData["SuccessMessage"] = "Question deleted successfully!";
                        }
                        else
                        {
                            TempData["ErrorMessage"] = "Question not found!";
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error deleting question: {ex.Message}";
            }

            return RedirectToAction("viewquestions", new { examId = examId });
        }



        // GET: Edit Exam
        [Authorize(Roles = "Admin")]
        public IActionResult EditExam(int id)
        {
            string connectionString = configuration.GetConnectionString("DefaultConnection");
            Exam exam = null;

            using (SqlConnection connection = new SqlConnection(connectionString))
            {
                connection.Open();
                string query = "SELECT exam_id, admin_id, name, description, date FROM [Exam] WHERE exam_id = @ExamId";

                using (var command = new SqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@ExamId", id);

                    using (var reader = command.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            exam = new Exam
                            {
                                ExamId = reader.GetInt32(0),
                                AdminId = reader.GetInt32(1),
                                Name = reader.GetString(2),
                                description = reader.IsDBNull(3) ? null : reader.GetString(3),
                                date = reader.GetDateTime(4)
                            };
                        }
                    }
                }
            }

            if (exam == null)
            {
                TempData["ErrorMessage"] = "Exam not found";
                return RedirectToAction("ViewExams");
            }

            return View(exam);
        }

        // POST: Edit Exam
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult EditExam(int id, Exam exam)
        {
            if (id != exam.ExamId)
            {
                TempData["ErrorMessage"] = "Exam ID mismatch";
                return RedirectToAction("ViewExams");
            }

            string connectionString = configuration.GetConnectionString("DefaultConnection");

            try
            {
                using (SqlConnection connection = new SqlConnection(connectionString))
                {
                    connection.Open();
                    string query = @"
                UPDATE [Exam] 
                SET name = @Name, 
                    description = @Description, 
                    date = @Date 
                WHERE exam_id = @ExamId";

                    using (var command = new SqlCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@Name", exam.Name);
                        command.Parameters.AddWithValue("@Description", exam.description ?? (object)DBNull.Value);
                        command.Parameters.AddWithValue("@Date", exam.date);
                        command.Parameters.AddWithValue("@ExamId", exam.ExamId);

                        int affectedRows = command.ExecuteNonQuery();

                        if (affectedRows == 0)
                        {
                            TempData["ErrorMessage"] = "No changes were made to the exam";
                            return RedirectToAction("ViewExams");
                        }
                    }
                }

                TempData["SuccessMessage"] = "Exam updated successfully!";
                return RedirectToAction("ViewExams");
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error updating exam: {ex.Message}";
                return View(exam);
            }
        }
        [Authorize(Roles = "Admin")]
        public IActionResult EditQuestion(int id, int examId)
        {
            try
            {
                var questionWithOptions = GetQuestionWithOptions(id);
                if (questionWithOptions == null)
                {
                    TempData["ErrorMessage"] = "Question not found";
                    return RedirectToAction("ViewQuestions", new { examId });
                }

                ViewBag.OriginalExamId = questionWithOptions.ExamId;
                ViewBag.ExamId = examId;
                ViewBag.QuestionType = questionWithOptions.QuestionType;

                // For Short Answer, get the expected answer if it exists
                if ((questionWithOptions.QuestionType == "Short Answer" || questionWithOptions.QuestionType == "Long Answer")
                    && questionWithOptions.Options.Any())
                {
                    ViewBag.ShortAnswer = questionWithOptions.Options.First().OptionText;
                }

                return View(questionWithOptions);
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error loading question: {ex.Message}";
                return RedirectToAction("ViewQuestions", new { examId });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> EditQuestion(
            int id,
            int examId,
            Questions question,
            string questionType,
            List<string> options,
            List<int> correctOptionIndices,
            string shortAnswer,
            IFormFile questionImage)
        {
            if (id != question.QuestionId)
            {
                TempData["ErrorMessage"] = "Question ID mismatch";
                return RedirectToAction("ViewQuestions", new { examId });
            }

            // Validate based on question type
            if (questionType == "Single MCQ" || questionType == "Multiple MCQ" || questionType == "True/False")
            {
                if (options == null || options.Count < 2)
                {
                    TempData["ErrorMessage"] = "At least two options are required";
                    return RedirectToAction("EditQuestion", new { id, examId });
                }

                if (questionType == "Single MCQ" && (correctOptionIndices == null || correctOptionIndices.Count != 1))
                {
                    TempData["ErrorMessage"] = "Single MCQ requires exactly one correct answer";
                    return RedirectToAction("EditQuestion", new { id, examId });
                }

                if (questionType == "True/False" && (correctOptionIndices == null || correctOptionIndices.Count != 1))
                {
                    TempData["ErrorMessage"] = "True/False requires exactly one correct answer";
                    return RedirectToAction("EditQuestion", new { id, examId });
                }
            }

            string connectionString = configuration.GetConnectionString("DefaultConnection");
            string imagePath = null;

            try
            {
                // Handle image upload if present
                if (questionImage != null && questionImage.Length > 0)
                {
                    var uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "question-images");
                    if (!Directory.Exists(uploadsFolder))
                    {
                        Directory.CreateDirectory(uploadsFolder);
                    }

                    var uniqueFileName = Guid.NewGuid().ToString() + "_" + questionImage.FileName;
                    var filePath = Path.Combine(uploadsFolder, uniqueFileName);

                    using (var fileStream = new FileStream(filePath, FileMode.Create))
                    {
                        await questionImage.CopyToAsync(fileStream);
                    }

                    imagePath = "/question-images/" + uniqueFileName;
                }

                using (SqlConnection connection = new SqlConnection(connectionString))
                {
                    connection.Open();
                    using (var transaction = connection.BeginTransaction())
                    {
                        try
                        {
                            // Update question
                            using (var cmd = new SqlCommand(
                                @"UPDATE Questions 
                        SET question_text = @questionText, 
                            question_points = @questionPoints,
                            question_type = @questionType,
                            image_path = COALESCE(@imagePath, image_path)
                        WHERE question_id = @questionId",
                                connection, transaction))
                            {
                                cmd.Parameters.AddWithValue("@questionText", question.QuestionText);
                                cmd.Parameters.AddWithValue("@questionPoints", question.QuestionPoints);
                                cmd.Parameters.AddWithValue("@questionType", questionType);
                                cmd.Parameters.AddWithValue("@questionId", id);
                                cmd.Parameters.AddWithValue("@imagePath",
                                    string.IsNullOrEmpty(imagePath) ? DBNull.Value : (object)imagePath);
                                cmd.ExecuteNonQuery();
                            }

                            // Delete existing options
                            using (var cmd = new SqlCommand(
                                "DELETE FROM Options WHERE question_id = @questionId",
                                connection, transaction))
                            {
                                cmd.Parameters.AddWithValue("@questionId", id);
                                cmd.ExecuteNonQuery();
                            }

                            // Handle different question types
                            if (questionType == "Single MCQ" || questionType == "Multiple MCQ" || questionType == "True/False")
                            {
                                // For True/False, use standard options
                                if (questionType == "True/False")
                                {
                                    options = new List<string> { "True", "False" };
                                }

                                // Insert options
                                for (int i = 0; i < options.Count; i++)
                                {
                                    using (var cmd = new SqlCommand(
                                        @"INSERT INTO Options (question_id, option_text, correct_answer)
                                VALUES (@questionId, @optionText, @isCorrect)",
                                        connection, transaction))
                                    {
                                        cmd.Parameters.AddWithValue("@questionId", id);
                                        cmd.Parameters.AddWithValue("@optionText", options[i]);
                                        cmd.Parameters.AddWithValue("@isCorrect",
                                            correctOptionIndices != null && correctOptionIndices.Contains(i));
                                        cmd.ExecuteNonQuery();
                                    }
                                }
                            }
                            else if ((questionType == "Short Answer" || questionType == "Long Answer")
                                && !string.IsNullOrEmpty(shortAnswer))
                            {
                                // Store expected answer as an option
                                using (var cmd = new SqlCommand(
                                    @"INSERT INTO Options (question_id, option_text, correct_answer)
                            VALUES (@questionId, @optionText, @isCorrect)",
                                    connection, transaction))
                                {
                                    cmd.Parameters.AddWithValue("@questionId", id);
                                    cmd.Parameters.AddWithValue("@optionText", shortAnswer);
                                    cmd.Parameters.AddWithValue("@isCorrect", true);
                                    cmd.ExecuteNonQuery();
                                }
                            }

                            transaction.Commit();
                            TempData["SuccessMessage"] = "Question updated successfully!";
                            return RedirectToAction("ViewQuestions", new { examId });
                        }
                        catch (Exception ex)
                        {
                            transaction.Rollback();
                            // Delete uploaded image if transaction fails
                            if (!string.IsNullOrEmpty(imagePath))
                            {
                                var filePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", imagePath.TrimStart('/'));
                                if (System.IO.File.Exists(filePath))
                                {
                                    System.IO.File.Delete(filePath);
                                }
                            }
                            TempData["ErrorMessage"] = $"Error updating question: {ex.Message}";
                            return RedirectToAction("EditQuestion", new { id, examId });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // Delete uploaded image if operation fails
                if (!string.IsNullOrEmpty(imagePath))
                {
                    var filePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", imagePath.TrimStart('/'));
                    if (System.IO.File.Exists(filePath))
                    {
                        System.IO.File.Delete(filePath);
                    }
                }
                TempData["ErrorMessage"] = $"Error: {ex.Message}";
                return RedirectToAction("EditQuestion", new { id, examId });
            }
        }

        [Authorize(Roles = "Admin")]
        private Questions GetQuestionWithOptions(int questionId)
        {
            string connectionString = configuration.GetConnectionString("DefaultConnection");
            Questions question = null;

            using (SqlConnection connection = new SqlConnection(connectionString))
            {
                connection.Open();

                string query = @"
SELECT 
    q.question_id, 
    q.question_text,
    q.question_points, 
    q.exam_id,
    q.question_type,
    o.options_id,
    o.option_text,
    o.correct_answer
FROM 
    Questions q
LEFT JOIN 
    Options o ON q.question_id = o.question_id
WHERE 
    q.question_id = @QuestionId
ORDER BY 
    o.options_id";

                using (var command = new SqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@QuestionId", questionId);

                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            if (question == null)
                            {
                                question = new Questions
                                {
                                    QuestionId = reader.GetInt32(0),
                                    QuestionText = reader.GetString(1),
                                    QuestionPoints = reader.GetInt32(2),
                                    ExamId = reader.GetInt32(3),
                                    QuestionType = reader.GetString(4),
                                    Options = new List<Options>()
                                };
                            }

                            if (!reader.IsDBNull(5)) // Check if options exist
                            {
                                question.Options.Add(new Options
                                {
                                    OptionId = reader.GetInt32(5),
                                    OptionText = reader.GetString(6),
                                    CorrectAnswer = reader.GetBoolean(7),
                                    QuestionId = questionId
                                });
                            }
                        }
                    }
                }
            }

            return question;
        }

        public IActionResult UserExams(int userId)
        {
            List<UserExamViewModel> userExams = new List<UserExamViewModel>();

            string connectionString = configuration.GetConnectionString("DefaultConnection");

            using (SqlConnection connection = new SqlConnection(connectionString))
            {
                connection.Open();

                // Get distinct exams that the user has answered questions for along with grades
                string query = @"
            SELECT e.exam_id, e.name, e.description, e.date,
                   (SELECT SUM(q.question_points) 
                    FROM Questions q 
                    WHERE q.exam_id = e.exam_id) AS total_exam_grade,
                   (SELECT SUM(a.user_score) 
                    FROM Answer a 
                    WHERE a.user_id = @UserId AND a.exam_id = e.exam_id) AS user_grade
            FROM Answer a
            JOIN Exam e ON a.exam_id = e.exam_id
            WHERE a.user_id = @UserId
            GROUP BY e.exam_id, e.name, e.description, e.date";

                using (var command = new SqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@UserId", userId);

                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            userExams.Add(new UserExamViewModel
                            {
                                ExamId = reader.GetInt32(0),
                                ExamName = reader.GetString(1),
                                ExamDescription = reader.IsDBNull(2) ? null : reader.GetString(2),
                                ExamDate = reader.GetDateTime(3),
                                TotalExamGrade = reader.IsDBNull(4) ? 0 : reader.GetInt32(4),
                                UserGrade = reader.IsDBNull(5) ? 0 : reader.GetInt32(5)
                            });
                        }
                    }
                }

                // Update the Takes table with the calculated grades
                foreach (var exam in userExams)
                {
                    string updateTakesQuery = @"
                IF EXISTS (SELECT 1 FROM Takes WHERE user_id = @UserId AND exam_id = @ExamId)
                BEGIN
                    UPDATE Takes 
                    SET [total grade] = @UserGrade 
                    WHERE user_id = @UserId AND exam_id = @ExamId
                END
                ELSE
                BEGIN
                    INSERT INTO Takes (user_id, exam_id, [total grade])
                    VALUES (@UserId, @ExamId, @UserGrade)
                END";

                    using (var updateCommand = new SqlCommand(updateTakesQuery, connection))
                    {
                        updateCommand.Parameters.AddWithValue("@UserId", userId);
                        updateCommand.Parameters.AddWithValue("@ExamId", exam.ExamId);
                        updateCommand.Parameters.AddWithValue("@UserGrade", exam.UserGrade);
                        updateCommand.ExecuteNonQuery();
                    }
                }
            }

            ViewBag.UserId = userId;
            return View(userExams);
        }
        public IActionResult ViewExamAnswers(int userId, int examId)
        {
            List<QuestionAnswerViewModel> answers = new List<QuestionAnswerViewModel>();

            string connectionString = configuration.GetConnectionString("DefaultConnection");

            using (SqlConnection connection = new SqlConnection(connectionString))
            {
                connection.Open();

                string query = @"
            SELECT 
                a.answer_id, 
                q.question_id, 
                q.question_text, 
                q.question_points, 
                a.user_answer, 
                a.user_score,
                (SELECT STRING_AGG(o.option_text, ', ') 
                 FROM Options o 
                 WHERE o.question_id = q.question_id AND o.correct_answer = 1) AS correct_answers
            FROM Answer a
            JOIN Questions q ON a.question_id = q.question_id
            WHERE a.user_id = @UserId AND a.exam_id = @ExamId
            ORDER BY q.question_id";

                using (var command = new SqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@UserId", userId);
                    command.Parameters.AddWithValue("@ExamId", examId);

                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            answers.Add(new QuestionAnswerViewModel
                            {
                                AnswerId = reader.GetInt32(0),
                                QuestionId = reader.GetInt32(1),
                                QuestionText = reader.GetString(2),
                                QuestionPoints = reader.GetInt32(3),
                                UserAnswer = reader.GetString(4),
                                UserScore = reader.GetInt32(5),
                                CorrectAnswer = reader.IsDBNull(6) ? null : reader.GetString(6)
                            });
                        }
                    }
                }
            }

            // Get exam details for the header
            using (SqlConnection connection = new SqlConnection(connectionString))
            {
                connection.Open();
                string examQuery = "SELECT name, description FROM Exam WHERE exam_id = @ExamId";
                using (var command = new SqlCommand(examQuery, connection))
                {
                    command.Parameters.AddWithValue("@ExamId", examId);
                    using (var reader = command.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            ViewBag.ExamName = reader.GetString(0);
                            ViewBag.ExamDescription = reader.IsDBNull(1) ? null : reader.GetString(1);
                        }
                    }
                }
            }

            ViewBag.UserId = userId;
            ViewBag.ExamId = examId;
            return View(answers);
        }

    [HttpPost]
public IActionResult GradeAnswers(int userId, int examId, List<AnswerScoreModel> answers)
{
    if (answers == null || !answers.Any())
    {
        return RedirectToAction("UserExams", new { userId = userId });
    }

    string connectionString = configuration.GetConnectionString("DefaultConnection");

    using (SqlConnection connection = new SqlConnection(connectionString))
    {
        connection.Open();

        // Start a transaction
        using (var transaction = connection.BeginTransaction())
        {
            try
            {
                // Update each answer's score
                foreach (var answer in answers)
                {
                    string updateQuery = "UPDATE Answer SET user_score = @UserScore WHERE answer_id = @AnswerId";
                    using (var command = new SqlCommand(updateQuery, connection, transaction))
                    {
                        command.Parameters.AddWithValue("@UserScore", answer.UserScore);
                        command.Parameters.AddWithValue("@AnswerId", answer.AnswerId);
                        command.ExecuteNonQuery();
                    }
                }

                // Calculate and update total grade in Takes table
                string totalGradeQuery = @"
                    IF EXISTS (SELECT 1 FROM Takes WHERE user_id = @UserId AND exam_id = @ExamId)
                    BEGIN
                        UPDATE Takes 
                        SET [total grade] = (
                            SELECT SUM(user_score) 
                            FROM Answer 
                            WHERE user_id = @UserId AND exam_id = @ExamId
                        )
                        WHERE user_id = @UserId AND exam_id = @ExamId
                    END
                    ELSE
                    BEGIN
                        INSERT INTO Takes (user_id, exam_id, [total grade])
                        VALUES (@UserId, @ExamId, (
                            SELECT SUM(user_score) 
                            FROM Answer 
                            WHERE user_id = @UserId AND exam_id = @ExamId
                        ))
                    END";
                
                using (var command = new SqlCommand(totalGradeQuery, connection, transaction))
                {
                    command.Parameters.AddWithValue("@UserId", userId);
                    command.Parameters.AddWithValue("@ExamId", examId);
                    command.ExecuteNonQuery();
                }

                transaction.Commit();
                TempData["SuccessMessage"] = "Grades updated successfully!";
            }
            catch
            {
                transaction.Rollback();
                TempData["ErrorMessage"] = "An error occurred while saving grades.";
            }
        }
    }

            return RedirectToAction("UserExams", new { userId = userId });
        }

        private int GetTakesIdForAnswer(int answerId)
        {
            string connectionString = configuration.GetConnectionString("DefaultConnection");
            using (SqlConnection connection = new SqlConnection(connectionString))
            {
                connection.Open();
                string query = @"
            SELECT t.takes_id 
            FROM Takes t
            JOIN Answer a ON t.exam_id = a.exam_id AND t.user_id = a.user_id
            WHERE a.answer_id = @AnswerId";

                using (var command = new SqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@AnswerId", answerId);
                    return (int)command.ExecuteScalar();
                }
            }
        }
    }
}
