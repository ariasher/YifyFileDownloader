namespace YifyApi.Models.Validations
{
    public class ValidationResult
    {
        public required bool Status { get; set; }
        public required List<string>? Errors { get; set; }

        public static ValidationResult GetDefaultResult() 
            => new ValidationResult { Errors = new List<string>(), Status = true };
    }
}
