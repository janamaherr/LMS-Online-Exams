namespace examss.Models
{
    public class Admin
    {
        public int AdminId { get; set; }
        public string Email { get; set; }
        public string Password { get; set; }

        public ICollection<Exam> Exams { get; set; }
    }
}
