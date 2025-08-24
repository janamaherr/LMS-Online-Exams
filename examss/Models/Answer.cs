namespace examss.Models
{
    public class Answer
    {
        public int AnswersId { get; set; }
        public int UserId { get; set; }
        public int ExamId { get; set; }
        public int QuestionId { get; set; }
        public string UserAnswerText { get; set; }
        public int UserScore { get; set; }

        public User User { get; set; }
        public Exam Exam { get; set; }
        public Questions Questions { get; set; }
    }
}
