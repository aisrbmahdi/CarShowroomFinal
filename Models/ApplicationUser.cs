using Microsoft.AspNetCore.Identity;

namespace CarShowroom.Models
{
    /// <summary>Identity user for showroom staff (no extra profile fields).</summary>
    /// <summary>Showroom staff account. Extra profile fields can be added here later.</summary>
    public class ApplicationUser : IdentityUser
    {
        // اگر می‌خواهید فیلد دیگری مثل نام و نام خانوادگی اضافه کنید اینجا بیاورید
    }
}