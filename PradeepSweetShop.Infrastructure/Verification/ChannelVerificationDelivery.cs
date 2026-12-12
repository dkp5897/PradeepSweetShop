using PradeepSweetShop.Application.Verification;

namespace PradeepSweetShop.Infrastructure.Verification;

public sealed class ChannelVerificationDelivery : IVerificationDelivery
{
    private readonly IReadOnlyDictionary<VerificationChannel, IVerificationDelivery> deliveries;

    public ChannelVerificationDelivery(IReadOnlyDictionary<VerificationChannel, IVerificationDelivery> deliveries)
        => this.deliveries = new Dictionary<VerificationChannel, IVerificationDelivery>(deliveries);

    public Task SendAsync(VerificationMessage message, CancellationToken cancellationToken)
        => deliveries.TryGetValue(message.Channel, out var delivery)
            ? delivery.SendAsync(message, cancellationToken)
            : throw new InvalidOperationException("Verification delivery is not configured for this channel.");
}
