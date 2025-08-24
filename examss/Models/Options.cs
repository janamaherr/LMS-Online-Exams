using System.ComponentModel.DataAnnotations;

namespace examss.Models
{
    public class Options
    {
        [Key]
        public int OptionId { get; set; }
        public int QuestionId { get; set; }
        public string OptionText { get; set; }
        public bool CorrectAnswer { get; set; }

        public Questions Questions { get; set; }
    }
}
