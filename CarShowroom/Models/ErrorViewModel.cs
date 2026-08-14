namespace CarShowroom.Models
{
    /// <summary>Request id shown on the error page in Development.</summary>
    /// <summary>MVC error page payload.</summary>
    public class ErrorViewModel
    {
        public string? RequestId { get; set; }

        public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
    }
}