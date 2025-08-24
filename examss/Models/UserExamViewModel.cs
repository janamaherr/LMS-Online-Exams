namespace examss.Models
{
    public class UserExamViewModel
    {
        public int TakesId { get; set; }
        public int ExamId { get; set; }
        public string ExamName { get; set; }
        public string ExamDescription { get; set; }
        public int TotalGrade { get; set; }
        public string UserEmail { get; set; }
        public DateTime ExamDate { get; set; }
        public int TotalExamGrade { get; set; }
        public int UserGrade { get; set; }
    }
}
