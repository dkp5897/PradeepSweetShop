using System.ComponentModel.DataAnnotations;
using PradeepSweetShop.Domain.Rules;

namespace PradeepSweetShop.Application.DTOs;

public class ChallengeRequest
{
    [Required, RegularExpression("^(Mobile|Email)$")] public string ContactType { get; set; } = "Mobile";
    [Required, StringLength(254)] public string Destination { get; set; } = "";
}
public class VerifyChallengeRequest
{
    public Guid ChallengeId { get; set; }
    [Required, RegularExpression("^[0-9]{6}$")] public string Code { get; set; } = "";
    [StringLength(100, MinimumLength = 2)] public string? FullName { get; set; }
}
public class CustomerProfileRequest
{
    [Required, StringLength(100, MinimumLength = 2)] public string FullName { get; set; } = "";
    [Required, StringLength(100)] public string RowVersion { get; set; } = "";
}
public class CustomerAddressRequest : IValidatableObject
{
    public Guid? ClientId { get; set; }
    [StringLength(30)] public string? Label { get; set; }
    [Required, StringLength(100)] public string RecipientName { get; set; } = "";
    [Required, StringLength(25)] public string RecipientPhone { get; set; } = "";
    [Required, StringLength(200, MinimumLength = 5)] public string AddressLine1 { get; set; } = "";
    [StringLength(200)] public string? AddressLine2 { get; set; }
    [StringLength(150)] public string? Landmark { get; set; }
    [Required, StringLength(100)] public string City { get; set; } = "";
    [StringLength(100)] public string? District { get; set; }
    [Required, StringLength(100)] public string State { get; set; } = "";
    [Required, RegularExpression("^[0-9]{6}$")] public string Pincode { get; set; } = "";
    public bool IsDefault { get; set; }
    [StringLength(100)] public string? RowVersion { get; set; }
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (PhoneNumbers.Normalize(RecipientPhone) is null)
            yield return new ValidationResult("Enter a valid Indian delivery mobile number.", [nameof(RecipientPhone)]);
    }
}
