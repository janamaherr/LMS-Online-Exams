namespace examss.Models
{
    public class QuestionAnswerViewModel
    {
        public int AnswerId { get; set; }
        public int QuestionId { get; set; }
        public string QuestionText { get; set; }
        public int QuestionPoints { get; set; }
        public string UserAnswer { get; set; }
        public int UserScore { get; set; }
        public string CorrectAnswer { get; set; }
    }
}
