using Microsoft.Extensions.Options;
using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;

namespace examss.Models
{
    public class Questions
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int QuestionId { get; set; }
        public int ExamId { get; set; }
        public string QuestionText { get; set; }
        public int QuestionPoints { get; set; }
        public string QuestionType { get; set; }
        public Exam Exam { get; set; }
        public string ImagePath { get; set; }

        public ICollection<Options> Options { get; set; }
    }
}
