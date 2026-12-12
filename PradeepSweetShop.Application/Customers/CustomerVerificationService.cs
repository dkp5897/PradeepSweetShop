using System.Security.Cryptography;
using PradeepSweetShop.Application.Common;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Application.Security;
using PradeepSweetShop.Application.Verification;
using PradeepSweetShop.Domain.Models;
using PradeepSweetShop.Domain.Rules;
using static PradeepSweetShop.Application.Common.AppResult;

namespace PradeepSweetShop.Application.Customers;
public sealed class CustomerVerificationService(IVerificationStore store, ICustomerSessionStore sessions, IUnitOfWork unit, IVerificationSecurity security, IVerificationDelivery sender, IVerificationArtifactCleanup verificationArtifacts, ICustomerSessionTransport transport, TimeProvider clock) : ICustomerVerificationService
{
    public async Task<AppResult> RequestChallenge(CustomerActor actor, ChallengeRequest request, bool linking, CancellationToken cancellationToken = default)
    {
        if (linking && !actor.RecentlyVerified(clock.GetUtcNow().UtcDateTime)) return Forbidden( new { message = "Sign in again to verify your identity before changing login contacts." });
        var destination = CustomerContacts.Normalize(request.ContactType, request.Destination);
        if (destination is null) return BadRequest(new { message = "Enter a valid Indian mobile number or email address." });
        var now = clock.GetUtcNow().UtcDateTime;
        var contactKey = "contact:" + Convert.ToHexString(security.Hash(request.ContactType + ":" + destination));
        await using var transaction = await unit.BeginAsync();
        await unit.LockAsync(contactKey);
        var recent = await store.RecentAsync(request.ContactType, destination, now);
        if (recent.Daily >= 10 || recent.Hourly >= 5 || recent.CoolingDown)
        {

            return RateLimited( new { message = "Please wait before requesting another verification code." });
        }
        await store.SupersedeAsync(request.ContactType, destination, now);
        var code = security.RandomCode();
        var browserToken = security.RandomToken();
        var challenge = new VerificationChallenge
        {
            CustomerId = linking ? actor.Id : null, Purpose = linking ? "LinkContact" : "Login",
            ContactType = request.ContactType, NormalizedDestination = destination,
            BrowserTokenHash = security.Hash(browserToken), ExpiresAtUtc = now.AddMinutes(5)
        };
        challenge.CodeVerifier = security.Verifier(challenge.Id, code);
        store.Add(challenge);
        await unit.SaveAsync();
        // Reserve the challenge before contacting the provider, keeping sends
        // throttled even when a provider fails or a caller retries concurrently.
        await transaction.CommitAsync();
        try { await sender.SendAsync(new VerificationMessage(challenge.Id,
            Enum.Parse<VerificationChannel>(request.ContactType), destination, code,
            new DateTimeOffset(challenge.ExpiresAtUtc, TimeSpan.Zero)), cancellationToken); }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            await store.ConsumeAsync(challenge.Id, clock.GetUtcNow().UtcDateTime);
            
            return Unavailable( new { message = "Verification delivery is unavailable. Please try again later." });
        }
        transport.SetChallenge(browserToken, challenge.ExpiresAtUtc);
        // Retain a short rolling window for delivery limits; remove old secrets.
        await store.PruneAsync(now);
        return Ok(new { challengeId = challenge.Id, expiresInSeconds = 300, resendAfterSeconds = 60,
            message = "If this contact can be used, a verification code has been sent. Email login requires a previously linked email." });
    }

    public async Task<AppResult> Verify(CustomerActor actor, VerifyChallengeRequest request, CancellationToken cancellationToken = default)
    {
        var browserToken = transport.ChallengeToken;
        if (browserToken?.Length != 64) return InvalidCode();
        var now = clock.GetUtcNow().UtcDateTime;
        await using var transaction = await unit.BeginAsync();
        var challenge = await store.FindForUpdateAsync(request.ChallengeId);
        if (challenge is null || challenge.ExpiresAtUtc <= now || challenge.ConsumedAtUtc != null || challenge.FailedAttempts >= 5 ||
            !CryptographicOperations.FixedTimeEquals(challenge.BrowserTokenHash, security.Hash(browserToken))) return InvalidCode();
        if (!CryptographicOperations.FixedTimeEquals(challenge.CodeVerifier, security.Verifier(challenge.Id, request.Code)))
        {
            challenge.FailedAttempts++;
            if (challenge.FailedAttempts >= 5) challenge.ConsumedAtUtc = now;
            await unit.SaveAsync(); await transaction.CommitAsync();
            return InvalidCode();
        }
        var linking = challenge.Purpose == "LinkContact";
        if (linking && (actor.Id == Guid.Empty || challenge.CustomerId != actor.Id || !actor.RecentlyVerified(clock.GetUtcNow().UtcDateTime))) return InvalidCode();
        await unit.LockAsync("contact:" + Convert.ToHexString(security.Hash(challenge.ContactType + ":" + challenge.NormalizedDestination)));
        var contact = await store.ContactAsync(challenge.ContactType, challenge.NormalizedDestination);
        Customer? customer;
        if (linking)
        {
            if (contact is not null && contact.CustomerId != actor.Id)
            {
                challenge.ConsumedAtUtc = now; await unit.SaveAsync(); await transaction.CommitAsync();
                return Conflict(new { message = "This contact cannot be linked to this account. Accounts are never merged automatically." });
            }
            customer = await store.CustomerAsync(actor.Id);
        }
        else if (contact is not null) customer = await store.CustomerAsync(contact.CustomerId);
        else
        {
            if (challenge.ContactType != "Mobile")
            {
                challenge.ConsumedAtUtc = now; await unit.SaveAsync(); await transaction.CommitAsync();
                return BadRequest(new { message = "Create your account using mobile verification, then link this email from My account." });
            }
            if (string.IsNullOrWhiteSpace(request.FullName) || request.FullName.Trim().Length < 2) return BadRequest(new { message = "Please provide your full name for your new account.", needsName = true });
            customer = new Customer { FullName = request.FullName.Trim() };
            store.Add(customer);
        }
        if (customer.Status != "Active") return Forbidden( new { message = "This account is unavailable. Contact the shop." });
        await unit.LockAsync("customer:" + customer.Id);
        if (contact is null)
        {
            // An unverified email/name supplied during checkout is never added here.
            await store.DemoteAsync(customer.Id, challenge.ContactType);
            store.Add(new CustomerContact { CustomerId = customer.Id, ContactType = challenge.ContactType,
                NormalizedValue = challenge.NormalizedDestination, VerifiedAtUtc = now });
        }
        challenge.ConsumedAtUtc = now;
        challenge.CodeVerifier = new byte[32];
        if (!linking)
        {
            var oldToken = transport.SessionToken;
            if (oldToken is { Length: 64 })
            {
                var hash = security.Hash(oldToken);
                await sessions.RevokeTokenAsync(hash, now);
            }
            var activeSessions = await sessions.ActiveAsync(customer.Id, now);
            foreach (var session in activeSessions.Take(Math.Max(0, activeSessions.Count - 4))) session.RevokedAtUtc = now;
            var token = security.RandomToken();
            var expires = now.AddDays(30);
            sessions.Add(new CustomerSession { CustomerId = customer.Id, TokenHash = security.Hash(token), ExpiresAtUtc = expires });
            await unit.SaveAsync(); await transaction.CommitAsync();
            transport.SetSession(token, expires);
        }
        else
        {
            // A changed login contact invalidates other sessions. The freshly
            // verified browser stays signed in; previous contact remains usable
            // until explicitly removed so customers are not silently locked out.
            var sessionId = actor.SessionId;
            await sessions.RevokeOthersAsync(customer.Id, sessionId, now);
            await unit.SaveAsync(); await transaction.CommitAsync();
        }
        transport.ClearChallenge();
        await verificationArtifacts.ForgetAsync(challenge.Id, cancellationToken);
        return Ok(new { customer.Id, customer.FullName, role = "Customer" });
    }

    private AppResult InvalidCode() => BadRequest(new { message = "The verification code is invalid, expired, or already used. Request a new code if needed." });


}
