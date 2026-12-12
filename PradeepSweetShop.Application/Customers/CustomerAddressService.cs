using System.Security.Cryptography;
using PradeepSweetShop.Application.Common;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Application.Security;
using PradeepSweetShop.Application.Verification;
using PradeepSweetShop.Domain.Models;
using PradeepSweetShop.Domain.Rules;
using static PradeepSweetShop.Application.Common.AppResult;

namespace PradeepSweetShop.Application.Customers;
public sealed class CustomerAddressService(ICustomerAddressStore store, IUnitOfWork unit, TimeProvider clock) : ICustomerAddressService
{
    private static bool MatchesVersion(string? supplied, byte[] actual) => supplied == Convert.ToBase64String(actual);
    public async Task<AppResult> Addresses(CustomerActor actor) => Ok(await store.ListAsync(actor.Id));

    public Task<AppResult> AddAddress(CustomerActor actor, CustomerAddressRequest request) => SaveAddress(actor, null, request);
    public Task<AppResult> UpdateAddress(CustomerActor actor, Guid id, CustomerAddressRequest request) => SaveAddress(actor, id, request);

    private async Task<AppResult> SaveAddress(CustomerActor actor, Guid? id, CustomerAddressRequest request)
    {
        await using var transaction = await unit.BeginAsync();
        await unit.LockAsync("customer:" + actor.Id);
        if (id is null && request.ClientId is { } draftId)
        {
            if (draftId == Guid.Empty) return BadRequest();
            var existing = await store.FindAsync(draftId);
            if (existing is not null)
            {
                if (existing.CustomerId != actor.Id) return NotFound();
                if (existing.RecipientName != request.RecipientName.Trim() || existing.RecipientPhone != "+91" + PhoneNumbers.Normalize(request.RecipientPhone) ||
                    existing.AddressLine1 != request.AddressLine1.Trim() || existing.AddressLine2 != request.AddressLine2?.Trim() ||
                    existing.Landmark != request.Landmark?.Trim() || existing.City != request.City.Trim() || existing.District != request.District?.Trim() ||
                    existing.State != request.State.Trim() || existing.Pincode != request.Pincode || existing.Label != request.Label?.Trim())
                    return Conflict(new { message = "This address request was already used for different details. Start a new address." });
                return Ok(existing);
            }
        }
        var address = id is null ? new CustomerAddress { Id = request.ClientId ?? Guid.NewGuid(), CustomerId = actor.Id } :
            await store.OwnedAsync(id.Value, actor.Id);
        if (address is null) return NotFound();
        if (id is not null && !MatchesVersion(request.RowVersion, address.RowVersion))
            return Conflict(new { message = "This address changed. Refresh and try again." });
        if (id is null && await store.CountAsync(actor.Id) >= 10)
            return BadRequest(new { message = "You can save up to 10 delivery addresses." });
        if (request.IsDefault)
            await store.ClearDefaultsAsync(actor.Id, address.Id);
        address.Label = request.Label?.Trim(); address.RecipientName = request.RecipientName.Trim();
        address.RecipientPhone = "+91" + PhoneNumbers.Normalize(request.RecipientPhone);
        address.AddressLine1 = request.AddressLine1.Trim(); address.AddressLine2 = request.AddressLine2?.Trim();
        address.Landmark = request.Landmark?.Trim(); address.City = request.City.Trim(); address.District = request.District?.Trim();
        address.State = request.State.Trim(); address.Pincode = request.Pincode; address.IsDefault = request.IsDefault;
        address.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
        if (id is null) store.Add(address);
        await unit.SaveAsync(); await transaction.CommitAsync();
        return Ok(address);
    }

    public async Task<AppResult> DeleteAddress(CustomerActor actor, Guid id)
    {
        // Deleting an address removes only this customer's saved copy. SQL sets
        // SourceAddressId to null; the permanent order snapshot is unchanged.
        await using var transaction = await unit.BeginAsync();
        await unit.LockAsync("customer:" + actor.Id);
        var removed = await store.DeleteAsync(id, actor.Id);
        await transaction.CommitAsync();
        return !removed ? NotFound() : NoContent();
    }


}
