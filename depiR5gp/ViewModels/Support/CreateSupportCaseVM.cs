using System.ComponentModel.DataAnnotations;

namespace depiR5gp.ViewModels.Support
{
    public class CreateSupportCaseVM
    {
        [Required, StringLength(200, MinimumLength = 5)]
        public string Subject { get; set; } = string.Empty;

        [Required]
        public string Category { get; set; } = string.Empty;

        public int? OrderId { get; set; }

        [Required, StringLength(4000, MinimumLength = 10)]
        public string Message { get; set; } = string.Empty;
    }
}
