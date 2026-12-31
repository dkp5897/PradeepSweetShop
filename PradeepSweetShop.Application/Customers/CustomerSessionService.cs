using System.Security.Cryptography;
using PradeepSweetShop.Application.Common;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Application.Security;
using PradeepSweetShop.Application.Verification;
using PradeepSweetShop.Domain.Models;
using PradeepSweetShop.Domain.Rules;
using static PradeepSweetShop.Application.Common.AppResult;

namespace PradeepSweetShop.Application.Customers;
public sealed class CustomerSessionService(ICustomerSessionStore store, ICustomerSessionTransport transport, TimeProvider clock) : ICustomerSessionService
{
    public async Task<AppResult> Logout(CustomerActor actor)
    {
        var id = actor.SessionId;
        await store.RevokeAsync(actor.Id, id, clock.GetUtcNow().UtcDateTime);
        transport.ClearSession(); return NoContent();
    }

    public async Task<AppResult> LogoutAll(CustomerActor actor)
    {
        await store.RevokeOthersAsync(actor.Id, null, clock.GetUtcNow().UtcDateTime);
        transport.ClearSession(); return NoContent();
    }


}
