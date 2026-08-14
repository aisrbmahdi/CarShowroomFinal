using System;
using System.ComponentModel.DataAnnotations;

namespace CarShowroom.Models
{
    /// <summary>Staff reminder with a due date. The browser polls for due items.</summary>
    /// <summary>Staff reminder with a due date/time (stored as Gregorian DateTime).</summary>
    public class Note
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "عنوان یادداشت الزامی است")]
        [Display(Name = "عنوان")]
        public string Title { get; set; } = string.Empty;

        [Display(Name = "متن یادداشت")]
        public string Content { get; set; } = string.Empty;

        [Required(ErrorMessage = "تاریخ و زمان سررسید الزامی است")]
        [Display(Name = "تاریخ و زمان سررسید")]
        public DateTime DueDateTime { get; set; }

        [Display(Name = "تاریخ ایجاد")]
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        [Display(Name = "آیا اعلان ارسال شد؟")]
        public bool IsNotified { get; set; } = false;

        [Display(Name = "انجام شده")]
        public bool IsCompleted { get; set; } = false;
    }
}