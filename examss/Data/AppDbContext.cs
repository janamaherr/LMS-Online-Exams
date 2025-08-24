using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using examss.Models;
namespace examss.Data
{
    public class AppDbContext : IdentityDbContext<Users>
    {
        public AppDbContext(DbContextOptions options) : base(options)
        {
        }
         public DbSet<Admin> Admin { get; set; }
        public DbSet<User> User { get; set; }
        public DbSet<Exam> Exam { get; set; }
        public DbSet<Questions> Questions { get; set; }
        public DbSet<Options> Options { get; set; }
        public DbSet<Takes> Takes { get; set; }
        public DbSet<Answer> Answers { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder); // Important for Identity



            modelBuilder.Entity<Options>(entity =>
            {
                entity.HasKey(e => e.OptionId); // Or whatever your key property is
            }); 
            // Composite key for Takes
            modelBuilder.Entity<Takes>()
                .HasKey(t => new { t.UserId, t.ExamId });

            // Composite key for UserAnswer (optional, use AnswersId instead if preferred)
            modelBuilder.Entity<Answer>()
                .HasKey(ua => ua.AnswersId);
        }
        
    }
}
