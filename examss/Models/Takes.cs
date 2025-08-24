namespace examss.Models
{
    public class Takes
    {
        public int TakesId { get; set; }
        public int UserId { get; set; }
        public int ExamId { get; set; }
        public int TotalGrade { get; set; }

        public User User { get; set; }
        public Exam Exam { get; set; }
    }
}
