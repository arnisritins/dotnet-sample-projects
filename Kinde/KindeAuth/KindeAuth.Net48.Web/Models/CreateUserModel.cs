using System.ComponentModel.DataAnnotations;

namespace KindeAuth.Net48.Web.Models
{
    public class CreateUserModel
    {
        [Required]
        public string UserName { get; set; }
    }
}
