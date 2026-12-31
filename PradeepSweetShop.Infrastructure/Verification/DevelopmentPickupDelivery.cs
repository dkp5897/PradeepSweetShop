using System.Text.Json;
using PradeepSweetShop.Application.Verification;

namespace PradeepSweetShop.Infrastructure.Verification;

public sealed class DevelopmentPickupDelivery(string directory, TimeProvider clock)
    : IVerificationDelivery, IVerificationArtifactCleanup
{
    public async Task SendAsync(VerificationMessage message, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(message.Channel)) throw new InvalidOperationException("Unsupported verification channel.");
        Directory.CreateDirectory(directory);
        await File.WriteAllTextAsync(PathFor(message.ChallengeId), JsonSerializer.Serialize(new
        {
            challengeId = message.ChallengeId, contactType = message.Channel.ToString(),
            destination = message.Destination, code = message.Code, expiresAtUtc = message.ExpiresAtUtc
        }), cancellationToken);
        foreach (var file in Directory.EnumerateFiles(directory, "*.json"))
            if (File.GetLastWriteTimeUtc(file) < clock.GetUtcNow().UtcDateTime.AddMinutes(-10)) TryDelete(file);
    }

    public Task ForgetAsync(Guid challengeId, CancellationToken cancellationToken)
    {
        // Cleanup must not turn a successful verification into an HTTP failure.
        TryDelete(PathFor(challengeId));
        return Task.CompletedTask;
    }

    private string PathFor(Guid id) => Path.Combine(directory, id.ToString("D") + ".json");
    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

internal sealed class NoVerificationArtifacts : IVerificationArtifactCleanup
{
    public Task ForgetAsync(Guid challengeId, CancellationToken cancellationToken) => Task.CompletedTask;
}
