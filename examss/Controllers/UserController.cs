using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using examss.Models;
using examss.Data;
using System.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory.Database;
using Microsoft.EntityFrameworkCore;
using System.Configuration;
using static System.Runtime.InteropServices.JavaScript.JSType;


namespace examss.Controllers
{
    public class UserController : Controller
    {
        
        private readonly AppDbContext _context;
        private readonly IConfiguration configuration;
        private readonly ILogger<HomeController> _logger;
        public UserController(IConfiguration configuration, ILogger<HomeController> logger, AppDbContext context)
        {
            this.configuration = configuration;
            _logger = logger;
            _context = context;
        }
        [Authorize(Roles = "User")]
        public IActionResult UserPage(int examPage = 1, int examPageSize = 5, string examSearch = "")
        {
            List<Exam> exams = new List<Exam>();
            bool examHasMoreRecords = false;

            string connectionString = configuration.GetConnectionString("DefaultConnection");

            using (SqlConnection connection = new SqlConnection(connectionString))
            {
                connection.Open();
                string query = @"
        SELECT exam_id, admin_id, name, description, date
        FROM [Exam] 
        WHERE (@Search IS NULL OR 
               name LIKE '%' + @Search + '%' OR 
               description LIKE '%' + @Search + '%')
        ORDER BY exam_id
        OFFSET @Offset ROWS 
        FETCH NEXT @FetchRows ROWS ONLY";

                using (var command = new SqlCommand(query, connection))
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
                                    date = reader.GetDateTime(4)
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



        [HttpGet]
        [Authorize(Roles = "User")]
        public IActionResult TakeExam(int examId)
        {
            // Get user ID from session - ensure it's stored as int
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!userId.HasValue)
            {
                return RedirectToAction("Login", "Account");
            }

            // Get exam details
            var exam = GetExam(examId);
            if (exam == null)
            {
                return NotFound();
            }

            // Get questions with options
            var questions = GetExamQuestions(examId);

            ViewBag.Exam = exam;
            return View(questions);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TakeExam(int id, Dictionary<int, string> userAnswers, Dictionary<int, IFormFile> longAnswerFiles)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!userId.HasValue)
            {
                return RedirectToAction("Login", "Account");
            }

            string connectionString = configuration.GetConnectionString("DefaultConnection");

            using (SqlConnection connection = new SqlConnection(connectionString))
            {
                await connection.OpenAsync();
                using (var transaction = connection.BeginTransaction())
                {
                    try
                    {
                        // Process file uploads
                        var filePaths = new Dictionary<int, string>();
                        if (longAnswerFiles != null && longAnswerFiles.Count > 0)
                        {
                            foreach (var fileEntry in longAnswerFiles)
                            {
                                var questionId = fileEntry.Key;
                                var file = fileEntry.Value;

                                if (file != null && file.Length > 0)
                                {
                                    // Validate file size (5MB max)
                                    if (file.Length > 5 * 1024 * 1024)
                                    {
                                        throw new Exception("File size cannot exceed 5MB");
                                    }

                                    // Validate file type
                                    var fileExt = Path.GetExtension(file.FileName).ToLower();
                                    if (fileExt != ".pdf")
                                    {
                                        throw new Exception("Only PDF files are allowed");
                                    }

                                    var uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads");
                                    if (!Directory.Exists(uploadsFolder))
                                    {
                                        Directory.CreateDirectory(uploadsFolder);
                                    }

                                    var uniqueFileName = Guid.NewGuid().ToString() + "_" + file.FileName;
                                    var filePath = Path.Combine(uploadsFolder, uniqueFileName);
                                    using (var fileStream = new FileStream(filePath, FileMode.Create))
                                    {
                                        await file.CopyToAsync(fileStream);
                                    }

                                    filePaths.Add(questionId, "/uploads/" + uniqueFileName);
                                }
                            }
                        }

                        foreach (var answer in userAnswers)
                        {
                            var questionId = answer.Key;
                            var userAnswer = answer.Value;

                            // Get question details
                            var question = GetQuestion(connection, transaction, questionId);
                            if (question == null) continue;

                            // Calculate score based on question type
                            int score = 0;
                            if (question.QuestionType == "SingleMcq" || question.QuestionType == "True/False")
                            {
                                // For SingleMcq/TrueFalse, check if selected option is correct
                                score = await CheckOptionCorrectness(connection, transaction,
                                    int.Parse(userAnswer)) ? question.QuestionPoints : 0;
                            }
                            else if (question.QuestionType == "Short Answer")
                            {
                                // For short answer, we might implement manual grading later
                                score = 0; // Initially 0 until graded
                            }

                            // Combine text answer with file path if available
                            var fullAnswer = userAnswer;
                            if (filePaths.TryGetValue(questionId, out var filePath))
                            {
                                if (!string.IsNullOrEmpty(fullAnswer))
                                {
                                    fullAnswer += $" [Attachment: {filePath}]";
                                }
                                else
                                {
                                    fullAnswer = $"[Attachment: {filePath}]";
                                }
                            }

                            // Insert answer record
                            await InsertAnswer(connection, transaction, id, userId.Value, questionId, score, fullAnswer);
                        }

                        transaction.Commit();
                        return RedirectToAction("UserPage", new { examId = id });
                    }
                    catch (Exception ex)
                    {
                        transaction.Rollback();
                        TempData["ErrorMessage"] = $"Error submitting exam: {ex.Message}";
                        return RedirectToAction("TakeExam", new { examId = id });
                    }
                }
            }
        }
        // New method to get single question
        [Authorize(Roles = "User")]
        private Questions GetQuestion(SqlConnection connection, SqlTransaction transaction, int questionId)
        {
            string query = @"
        SELECT question_id, question_text, question_points, question_type 
        FROM [Questions] 
        WHERE question_id = @QuestionId";

            using (var command = new SqlCommand(query, connection, transaction))
            {
                command.Parameters.AddWithValue("@QuestionId", questionId);
                using (var reader = command.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        return new Questions
                        {
                            QuestionId = reader.GetInt32(0),
                            QuestionText = reader.GetString(1),
                            QuestionPoints = reader.GetInt32(2),
                            QuestionType = reader.GetString(3)
                        };
                    }
                }
            }
            return null;
        }

        private Exam GetExam(int examId)
        {
            string connectionString = configuration.GetConnectionString("DefaultConnection");
            using (SqlConnection connection = new SqlConnection(connectionString))
            {
                connection.Open();
                string query = "SELECT exam_id, name, description FROM [Exam] WHERE exam_id = @ExamId";
                using (var command = new SqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@ExamId", examId);
                    using (var reader = command.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            return new Exam
                            {
                                ExamId = reader.GetInt32(0),
                                Name = reader.GetString(1),
                                description = reader.IsDBNull(2) ? null : reader.GetString(2)
                            };
                        }
                    }
                }
            }
            return null;
        }
        [Authorize(Roles = "User")]

        private List<Questions> GetExamQuestions(int examId)
        {
            var questions = new List<Questions>();
            string connectionString = configuration.GetConnectionString("DefaultConnection");

            using (SqlConnection connection = new SqlConnection(connectionString))
            {
                connection.Open();

                // Get questions
                string questionQuery = @"
            SELECT question_id, question_text, question_points, question_type, image_path 
            FROM [Questions] 
            WHERE exam_id = @ExamId
            ORDER BY question_id";

                using (var questionCommand = new SqlCommand(questionQuery, connection))
                {
                    questionCommand.Parameters.AddWithValue("@ExamId", examId);
                    using (var questionReader = questionCommand.ExecuteReader())
                    {
                        while (questionReader.Read())
                        {
                            var question = new Questions
                            {
                                QuestionId = questionReader.GetInt32(0),
                                QuestionText = questionReader.GetString(1),
                                QuestionPoints = questionReader.GetInt32(2),
                                QuestionType = questionReader.GetString(3),
                                ImagePath = questionReader.IsDBNull(4) ? null : questionReader.GetString(4),
                                Options = new List<Options>()
                            };
                            questions.Add(question);
                        }
                    }
                }

                // Get options for MCQ/TrueFalse questions
                var mcqQuestionIds = questions.Where(q => q.QuestionType != "Short Answer")
                                             .Select(q => q.QuestionId).ToList();

                if (mcqQuestionIds.Any())
                {
                    string optionsQuery = @"
                SELECT options_id, question_id, option_text, correct_answer 
                FROM [Options] 
                WHERE question_id IN (" + string.Join(",", mcqQuestionIds) + @")
                ORDER BY question_id, options_id";

                    using (var optionsCommand = new SqlCommand(optionsQuery, connection))
                    {
                        using (var optionsReader = optionsCommand.ExecuteReader())
                        {
                            var optionsDict = questions.ToDictionary(q => q.QuestionId, q => q.Options);
                            while (optionsReader.Read())
                            {
                                var questionId = optionsReader.GetInt32(1);
                                if (optionsDict.TryGetValue(questionId, out var options))
                                {
                                    options.Add(new Options
                                    {
                                        OptionId = optionsReader.GetInt32(0),
                                        OptionText = optionsReader.GetString(2),
                                        CorrectAnswer = optionsReader.GetBoolean(3),
                                        QuestionId = questionId
                                    });
                                }
                            }
                        }
                    }
                }
            }
            return questions;
        }

        private async Task<bool> CheckOptionCorrectness(SqlConnection connection, SqlTransaction transaction, int optionId)
        {
            string query = "SELECT correct_answer FROM [Options] WHERE options_id = @OptionId";
            using (var command = new SqlCommand(query, connection, transaction))
            {
                command.Parameters.AddWithValue("@OptionId", optionId);
                var result = await command.ExecuteScalarAsync();
                return result != null && (bool)result;
            }
        }
        [Authorize(Roles = "User")]
        private async Task InsertAnswer(SqlConnection connection, SqlTransaction transaction,
     int examId, int userId, int questionId, int score, string userAnswer)
        {
            string query = @"
        INSERT INTO [Answer] (exam_id, user_id, question_id, user_score, user_answer)
        VALUES (@ExamId, @UserId, @QuestionId, @UserScore, @UserAnswer)";

            using (var command = new SqlCommand(query, connection, transaction))
            {
                command.Parameters.AddWithValue("@ExamId", examId);
                command.Parameters.AddWithValue("@UserId", userId);
                command.Parameters.AddWithValue("@QuestionId", questionId);
                command.Parameters.AddWithValue("@UserScore", score);
                command.Parameters.AddWithValue("@UserAnswer", userAnswer);
                await command.ExecuteNonQueryAsync();
            }
        }

    }
}
