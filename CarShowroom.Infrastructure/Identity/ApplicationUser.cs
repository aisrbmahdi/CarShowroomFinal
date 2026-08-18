using Microsoft.AspNetCore.Identity;

namespace CarShowroom.Models
{
    /// <summary>Showroom staff account. Lives in Infrastructure because it depends on ASP.NET Identity.</summary>
    public class ApplicationUser : IdentityUser
    {
    }
}
