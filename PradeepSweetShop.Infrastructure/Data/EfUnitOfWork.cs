using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using PradeepSweetShop.Application.Common;

namespace PradeepSweetShop.Infrastructure.Data;

public sealed class EfUnitOfWork(ApplicationDbContext database) : IUnitOfWork
{
    public async Task<ITransaction> BeginAsync() => new Transaction(await database.Database.BeginTransactionAsync());
    public async Task SaveAsync() => await database.SaveChangesAsync();
    public Task LockAsync(string resource) => database.Database.ExecuteSqlInterpolatedAsync($@"
        DECLARE @result int;
        EXEC @result = sp_getapplock @Resource={resource}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000;
        IF @result < 0 THROW 50001, 'Please retry shortly.', 1;");
    private sealed class Transaction(IDbContextTransaction transaction) : ITransaction
    {
        public Task CommitAsync() => transaction.CommitAsync();
        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
