using System.Security.Cryptography;
using PradeepSweetShop.Application.Common;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Application.Security;
using PradeepSweetShop.Application.Verification;
using PradeepSweetShop.Domain.Models;
using PradeepSweetShop.Domain.Rules;
using static PradeepSweetShop.Application.Common.AppResult;

namespace PradeepSweetShop.Application.Customers;
public sealed class CustomerProfileService(ICustomerProfileStore store, ICustomerSessionStore sessions, IUnitOfWork unit, TimeProvider clock) : ICustomerProfileService
{
    private static bool MatchesVersion(string? supplied, byte[] actual) => supplied == Convert.ToBase64String(actual);
    public async Task<AppResult> Me(CustomerActor actor)
    {
        var customer = await store.CustomerAsync(actor.Id);
        var contacts = (await store.ContactsAsync(actor.Id)).Select(c => new { c.Id, c.ContactType, c.NormalizedValue, c.IsPrimary, c.VerifiedAtUtc }).ToList();
        return Ok(new { customer.Id, customer.FullName, role = "Customer", customer.RowVersion, contacts });
    }

    public async Task<AppResult> UpdateMe(CustomerActor actor, CustomerProfileRequest request)
    {
        var customer = await store.CustomerAsync(actor.Id);
        if (!MatchesVersion(request.RowVersion, customer.RowVersion)) return Conflict(new { message = "Your profile changed. Refresh and try again." });
        if (request.FullName.Trim().Length < 2) return BadRequest(new { message = "Please provide your full name." });
        customer.FullName = request.FullName.Trim(); customer.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
        await unit.SaveAsync();
        return await Me(actor);
    }

    public async Task<AppResult> RemoveContact(CustomerActor actor, Guid id)
    {
        if (!actor.RecentlyVerified(clock.GetUtcNow().UtcDateTime)) return Forbidden( new { message = "Sign in again before changing login contacts." });
        await using var transaction = await unit.BeginAsync();
        await unit.LockAsync("customer:" + actor.Id);
        var contact = await store.OwnedContactAsync(id, actor.Id);
        if (contact is null) return NotFound();
        if (contact.ContactType == "Mobile" && (await store.ContactsAsync(actor.Id)).Count(c => c.ContactType == "Mobile") <= 1)
            return BadRequest(new { message = "Keep at least one verified mobile number for checkout." });
        store.Remove(contact);
        await unit.SaveAsync();
        if (contact.IsPrimary)
        {
            var replacement = (await store.ContactsAsync(actor.Id)).FirstOrDefault(c => c.ContactType == contact.ContactType);
            if (replacement is not null) replacement.IsPrimary = true;
        }
        var currentSession = actor.SessionId;
        await sessions.RevokeOthersAsync(actor.Id, currentSession, clock.GetUtcNow().UtcDateTime);
        await unit.SaveAsync(); await transaction.CommitAsync();
        return NoContent();
    }


}
