namespace PradeepSweetShop.Application.Verification;

public enum VerificationChannel { Mobile, Email }

// A transient message: implementations must not log or persist the code except
// for the explicitly enabled local development pickup adapter.
public sealed record VerificationMessage(Guid ChallengeId, VerificationChannel Channel,
    string Destination, string Code, DateTimeOffset ExpiresAtUtc);

public interface IVerificationDelivery
{
    Task SendAsync(VerificationMessage message, CancellationToken cancellationToken);
}

// Separate from delivery because external providers cannot retract a sent OTP.
public interface IVerificationArtifactCleanup
{
    Task ForgetAsync(Guid challengeId, CancellationToken cancellationToken);
}
