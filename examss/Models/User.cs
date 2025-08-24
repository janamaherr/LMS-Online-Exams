using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace examss.Models
{
    public class User : IdentityUser<int>
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        [Column("user_id")]
        public int UserId { get; set; }
        [Required]
        [Column("email")]  // Must match table column name
        [MaxLength(50)]
        public string Email { get; set; }
        [Required]
        [Column("password")]
        [MaxLength(50)]
        public string Password { get; set; }

        public ICollection<Takes> Takes { get; set; }
        public ICollection<Answer> UserAnswers { get; set; }
    }
}
