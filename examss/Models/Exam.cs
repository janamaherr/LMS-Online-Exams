using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;

namespace examss.Models
{
    public class Exam
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int ExamId { get; set; }
        public int AdminId { get; set; }
        public string Name { get; set; }
        public string ExamType { get; set; }
        public int NoOfQuestions { get; set; }
        public string description { get; set; }
        public DateTime date { get; set; }
        public int exam_grade { get; set; }
        public Admin Admin { get; set; }
        public ICollection<Questions> Questions { get; set; }
        public ICollection<Takes> Takes { get; set; }
    }
}
