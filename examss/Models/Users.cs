using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace examss.Models
{
    public class Users: IdentityUser
    {
       
        public string FullName {  get; set; }
       
    }
}
