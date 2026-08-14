using System.ComponentModel.DataAnnotations;

namespace CarShowroom.Models
{
    /// <summary>Forms for creating and editing staff users.</summary>
    public class UserListItemViewModel
    {
        public string Id { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string Role { get; set; } = string.Empty;
        public string RoleDisplay { get; set; } = string.Empty;
        public bool IsProtectedAdmin { get; set; }
    }

    public class CreateUserViewModel
    {
        [Required(ErrorMessage = "نام کاربری الزامی است")]
        [Display(Name = "نام کاربری")]
        [StringLength(50, MinimumLength = 3, ErrorMessage = "نام کاربری باید بین ۳ تا ۵۰ کاراکتر باشد")]
        public string UserName { get; set; } = string.Empty;

        [EmailAddress(ErrorMessage = "ایمیل معتبر نیست")]
        [Display(Name = "ایمیل")]
        public string? Email { get; set; }

        [Required(ErrorMessage = "رمز عبور الزامی است")]
        [Display(Name = "رمز عبور")]
        [StringLength(100, MinimumLength = 4, ErrorMessage = "رمز عبور حداقل ۴ کاراکتر باشد")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "تکرار رمز عبور الزامی است")]
        [Display(Name = "تکرار رمز عبور")]
        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "رمز عبور و تکرار آن یکسان نیستند")]
        public string ConfirmPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "انتخاب نقش الزامی است")]
        [Display(Name = "سطح دسترسی")]
        public string Role { get; set; } = "User";
    }

    public class EditUserViewModel
    {
        public string Id { get; set; } = string.Empty;

        [Display(Name = "نام کاربری")]
        public string UserName { get; set; } = string.Empty;

        [EmailAddress(ErrorMessage = "ایمیل معتبر نیست")]
        [Display(Name = "ایمیل")]
        public string? Email { get; set; }

        [Required(ErrorMessage = "انتخاب نقش الزامی است")]
        [Display(Name = "سطح دسترسی")]
        public string Role { get; set; } = "User";

        [Display(Name = "رمز عبور جدید (اختیاری)")]
        [StringLength(100, MinimumLength = 4, ErrorMessage = "رمز عبور حداقل ۴ کاراکتر باشد")]
        [DataType(DataType.Password)]
        public string? NewPassword { get; set; }

        [Display(Name = "تکرار رمز عبور جدید")]
        [DataType(DataType.Password)]
        [Compare(nameof(NewPassword), ErrorMessage = "رمز عبور و تکرار آن یکسان نیستند")]
        public string? ConfirmNewPassword { get; set; }

        public bool IsProtectedAdmin { get; set; }
    }
}
