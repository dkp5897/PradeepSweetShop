using System.Net;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using PradeepSweetShop.Application.Catalog;
using PradeepSweetShop.Application.Verification;
using PradeepSweetShop.Infrastructure.Storage;
using PradeepSweetShop.Infrastructure.Verification;

var root = Path.GetFullPath(args.Length > 0 ? args[0] : Directory.GetCurrentDirectory());
var passed = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new Exception("FAIL: " + name);
    Console.WriteLine("PASS: " + name); passed++;
}
async Task Reject(Func<Task> action, string name)
{
    try { await action(); }
    catch (InvalidOperationException) { Check(true, name); return; }
    throw new Exception("FAIL: " + name);
}
var applicationProject = XDocument.Load(Path.Combine(root, "PradeepSweetShop.Application", "PradeepSweetShop.Application.csproj"));
Check(!applicationProject.Descendants().Any(e => e.Name.LocalName is "PackageReference" or "FrameworkReference") &&
    applicationProject.Descendants("ProjectReference").All(e => e.Attribute("Include")!.Value == "../PradeepSweetShop.Domain/PradeepSweetShop.Domain.csproj"),
    "Application depends only on Domain, without framework or persistence packages");
var domainProject = XDocument.Load(Path.Combine(root, "PradeepSweetShop.Domain", "PradeepSweetShop.Domain.csproj"));
Check(!domainProject.Descendants().Any(e => e.Name.LocalName is "ProjectReference" or "PackageReference" or "FrameworkReference"),
    "Domain has no outward dependencies");
var infrastructureProject = XDocument.Load(Path.Combine(root, "PradeepSweetShop.Infrastructure", "PradeepSweetShop.Infrastructure.csproj"));
Check(infrastructureProject.Descendants("ProjectReference").All(e =>
    e.Attribute("Include")!.Value == "../PradeepSweetShop.Application/PradeepSweetShop.Application.csproj"),
    "Infrastructure references Application and never the API");
foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "PradeepSweetShop.Api", "Controllers"), "*.cs"))
{
    var source = File.ReadAllText(file);
    Check(!System.Text.RegularExpressions.Regex.IsMatch(source,
        "ApplicationDbContext|EntityFrameworkCore|PradeepSweetShop.Infrastructure|IQueryable|ExecuteSql|SaveChanges|SqlConnection|I[A-Za-z]+Store|I[A-Za-z]+Queries"),
        Path.GetFileName(file) + " has no database or repository access");
}
foreach (var layer in new[] { "Domain", "Application" })
{
    var files = Directory.EnumerateFiles(Path.Combine(root, "PradeepSweetShop." + layer), "*.cs", SearchOption.AllDirectories)
        .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar));
    Check(files.All(f => !System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(f),
        "Microsoft.EntityFrameworkCore|Microsoft.AspNetCore|PradeepSweetShop.Infrastructure|PradeepSweetShop.Api|IQueryable|HttpContext|IActionResult|FromSql|ExecuteSql")),
        layer + " code is independent of HTTP, SQL and EF Core");
}

var email = new RecordingDelivery(); var sms = new RecordingDelivery();
var router = new ChannelVerificationDelivery(new Dictionary<VerificationChannel, IVerificationDelivery>
{
    [VerificationChannel.Email] = email, [VerificationChannel.Mobile] = sms
});
var message = new VerificationMessage(Guid.NewGuid(), VerificationChannel.Email,
    "customer@example.test", "123456", DateTimeOffset.UtcNow.AddMinutes(5));
using var cancellation = new CancellationTokenSource();
await router.SendAsync(message, cancellation.Token);
Check(email.Message == message && email.CancellationToken == cancellation.Token && sms.Message is null,
    "Email routing passes the unchanged message and cancellation token only to email");
await router.SendAsync(message with { Channel = VerificationChannel.Mobile }, CancellationToken.None);
Check(sms.Message?.Channel == VerificationChannel.Mobile, "Mobile routing uses only SMS delivery");
await Reject(() => router.SendAsync(message with { Channel = (VerificationChannel)99 }, CancellationToken.None),
    "Unknown channels fail closed");

var directory = Path.Combine(root, ".local", "architecture-checks", Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(directory);
try
{
    IConfiguration Config(string mode) => new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?> { ["CustomerAuth:DeliveryMode"] = mode }).Build();
    var production = new TestEnvironment(root, Environments.Production);
    await Reject(() => { new ServiceCollection().AddVerificationDelivery(Config("DevelopmentPickup"), production); return Task.CompletedTask; },
        "Production cannot register development OTP pickup");
    await Reject(() => { new ServiceCollection().AddVerificationDelivery(Config("Typo"), production); return Task.CompletedTask; },
        "Invalid delivery configuration fails closed");
    var invalidMobileConfig = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["CustomerAuth:DeliveryMode"] = "Providers",
        ["CustomerAuth:MobileProvider"] = "InvalidProvider"
    }).Build();
    await Reject(() => { new ServiceCollection().AddVerificationDelivery(invalidMobileConfig, production); return Task.CompletedTask; },
        "Unknown mobile provider fails closed");
    var whatsappConfig = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["CustomerAuth:DeliveryMode"] = "Providers",
        ["CustomerAuth:MobileProvider"] = "WhatsApp"
    }).Build();
    using (var whatsappProviders = new ServiceCollection().AddLogging().AddVerificationDelivery(whatsappConfig, production).BuildServiceProvider())
    {
        await Reject(() => whatsappProviders.GetRequiredService<IVerificationDelivery>()
            .SendAsync(message with { Channel = VerificationChannel.Mobile, Destination = "+919876543210" }, CancellationToken.None),
            "Missing WhatsApp Cloud API settings reject mobile delivery");
    }
    var twoFactorConfig = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["CustomerAuth:DeliveryMode"] = "Providers",
        ["CustomerAuth:MobileProvider"] = "TwoFactor"
    }).Build();
    using (var twoFactorProviders = new ServiceCollection().AddLogging().AddVerificationDelivery(twoFactorConfig, production).BuildServiceProvider())
    {
        await Reject(() => twoFactorProviders.GetRequiredService<IVerificationDelivery>()
            .SendAsync(message with { Channel = VerificationChannel.Mobile, Destination = "+919876543210" }, CancellationToken.None),
            "Missing 2Factor settings reject mobile delivery");
    }
    using (var providers = new ServiceCollection().AddLogging().AddVerificationDelivery(Config("Providers"), production).BuildServiceProvider())
    {
        Check(providers.GetRequiredService<IVerificationDelivery>() is ChannelVerificationDelivery,
            "Production composition resolves provider routing");
        await Reject(() => providers.GetRequiredService<IVerificationDelivery>().SendAsync(message, CancellationToken.None),
            "Missing SMTP settings reject email delivery");
    }
    using (var pickupServices = new ServiceCollection().AddVerificationDelivery(Config("DevelopmentPickup"),
        new TestEnvironment(directory, Environments.Development)).BuildServiceProvider())
        Check(ReferenceEquals(pickupServices.GetRequiredService<IVerificationDelivery>(), pickupServices.GetRequiredService<IVerificationArtifactCleanup>()),
            "Development delivery and cleanup share the pickup adapter");

    var pickup = new DevelopmentPickupDelivery(directory, TimeProvider.System);
    var stale = Path.Combine(directory, "old.json");
    await File.WriteAllTextAsync(stale, "{}"); File.SetLastWriteTimeUtc(stale, DateTime.UtcNow.AddMinutes(-11));
    await pickup.SendAsync(message, CancellationToken.None);
    var pickupPath = Path.Combine(directory, message.ChallengeId.ToString("D") + ".json");
    using (var stored = JsonDocument.Parse(await File.ReadAllTextAsync(pickupPath)))
        Check(stored.RootElement.GetProperty("code").GetString() == message.Code &&
            stored.RootElement.GetProperty("expiresAtUtc").GetDateTimeOffset() == message.ExpiresAtUtc,
            "Development pickup preserves the challenge's actual expiry");
    Check(!File.Exists(stale), "Development pickup clears stale artifacts");
    await pickup.ForgetAsync(message.ChallengeId, CancellationToken.None);
    await pickup.ForgetAsync(message.ChallengeId, CancellationToken.None);
    Check(!File.Exists(pickupPath), "Consumed pickup cleanup is idempotent");
}
finally
{
    // Only files created in the unique test directory are removed.
    foreach (var file in Directory.EnumerateFiles(directory)) File.Delete(file);
    Directory.Delete(directory);
}

var handler = new RecordingHandler();
using var client = new HttpClient(handler);
var smsAdapter = new SmsVerificationDelivery(client, new SmsDeliveryOptions { Endpoint = "https://gateway.example.test/send", ApiKey = "test-only-key" });
await smsAdapter.SendAsync(message with { Channel = VerificationChannel.Mobile, Destination = "+919876543210" }, CancellationToken.None);
using (var payload = JsonDocument.Parse(handler.Body!))
    Check(handler.Uri == "https://gateway.example.test/send" && handler.Authorization == "Bearer test-only-key" &&
        payload.RootElement.GetProperty("destination").GetString() == "+919876543210",
        "SMS adapter uses the gateway contract without real network calls");
handler.Status = HttpStatusCode.ServiceUnavailable;
await Reject(() => smsAdapter.SendAsync(message with { Channel = VerificationChannel.Mobile }, CancellationToken.None),
    "Gateway failures propagate to the caller");
await Reject(() => new SmsVerificationDelivery(client, new SmsDeliveryOptions { Endpoint = "http://gateway.example.test", ApiKey = "test" })
    .SendAsync(message with { Channel = VerificationChannel.Mobile }, CancellationToken.None), "SMS rejects insecure endpoints");
await Reject(() => smsAdapter.SendAsync(message, CancellationToken.None), "SMS adapter rejects email messages");

var waHandler = new RecordingHandler();
using var waClient = new HttpClient(waHandler);
var waAdapter = new WhatsAppVerificationDelivery(waClient, new WhatsAppDeliveryOptions
{
    ApiVersion = "v22.0",
    PhoneNumberId = "123456789012345",
    AccessToken = "test-wa-token",
    TemplateName = "login_verification_otp",
    LanguageCode = "en_US",
    IncludeCopyCodeButton = true
});
await waAdapter.SendAsync(message with { Channel = VerificationChannel.Mobile, Destination = "+919876543210" }, CancellationToken.None);
using (var payload = JsonDocument.Parse(waHandler.Body!))
{
    var rootElement = payload.RootElement;
    var template = rootElement.GetProperty("template");
    var components = template.GetProperty("components");
    Check(waHandler.Uri == "https://graph.facebook.com/v22.0/123456789012345/messages" &&
        waHandler.Authorization == "Bearer test-wa-token" &&
        rootElement.GetProperty("messaging_product").GetString() == "whatsapp" &&
        rootElement.GetProperty("to").GetString() == "919876543210" &&
        template.GetProperty("name").GetString() == "login_verification_otp" &&
        template.GetProperty("language").GetProperty("code").GetString() == "en_US" &&
        components.GetArrayLength() == 2 &&
        components[0].GetProperty("parameters")[0].GetProperty("text").GetString() == "123456" &&
        components[1].GetProperty("type").GetString() == "button" &&
        components[1].GetProperty("parameters")[0].GetProperty("text").GetString() == "123456",
        "WhatsApp Cloud API adapter sends Meta authentication template payload with copy-code button");
}
var waNoButton = new WhatsAppVerificationDelivery(waClient, new WhatsAppDeliveryOptions
{
    PhoneNumberId = "123456789012345", AccessToken = "test-wa-token",
    TemplateName = "login_verification_otp", IncludeCopyCodeButton = false
});
await waNoButton.SendAsync(message with { Channel = VerificationChannel.Mobile, Destination = "+919876543210" }, CancellationToken.None);
using (var payload = JsonDocument.Parse(waHandler.Body!))
    Check(payload.RootElement.GetProperty("template").GetProperty("components").GetArrayLength() == 1,
        "WhatsApp Cloud API adapter omits copy-code button when disabled");
waHandler.Status = HttpStatusCode.BadRequest;
await Reject(() => waAdapter.SendAsync(message with { Channel = VerificationChannel.Mobile, Destination = "+919876543210" }, CancellationToken.None),
    "WhatsApp gateway failures propagate to the caller");
await Reject(() => new WhatsAppVerificationDelivery(waClient, new WhatsAppDeliveryOptions
    { ApiBaseUrl = "http://graph.facebook.com", PhoneNumberId = "123456789012345", AccessToken = "test", TemplateName = "login_otp" })
    .SendAsync(message with { Channel = VerificationChannel.Mobile, Destination = "+919876543210" }, CancellationToken.None),
    "WhatsApp adapter rejects insecure endpoints");
await Reject(() => waAdapter.SendAsync(message, CancellationToken.None), "WhatsApp adapter rejects email messages");

var tfHandler = new RecordingHandler { ResponseBody = """{"Status":"Success","Details":"session-1"}""" };
using var tfClient = new HttpClient(tfHandler);
var tfSms = new TwoFactorVerificationDelivery(tfClient, new TwoFactorDeliveryOptions { ApiKey = "abcd1234-ef56-7890" });
await tfSms.SendAsync(message with { Channel = VerificationChannel.Mobile, Destination = "+919876543210" }, CancellationToken.None);
Check(tfHandler.Uri == "https://2factor.in/API/V1/abcd1234-ef56-7890/SMS/919876543210/123456",
    "2Factor SMS adapter calls the expected V1 SMS endpoint");
var tfTemplate = new TwoFactorVerificationDelivery(tfClient, new TwoFactorDeliveryOptions
    { ApiKey = "abcd1234-ef56-7890", TemplateName = "PradeepOTP" });
await tfTemplate.SendAsync(message with { Channel = VerificationChannel.Mobile, Destination = "+919876543210" }, CancellationToken.None);
Check(tfHandler.Uri == "https://2factor.in/API/V1/abcd1234-ef56-7890/SMS/919876543210/123456/PradeepOTP",
    "2Factor SMS adapter appends template name when configured");
var tfVoice = new TwoFactorVerificationDelivery(tfClient, new TwoFactorDeliveryOptions
    { ApiKey = "abcd1234-ef56-7890", Channel = "VOICE" });
await tfVoice.SendAsync(message with { Channel = VerificationChannel.Mobile, Destination = "+919876543210" }, CancellationToken.None);
Check(tfHandler.Uri == "https://2factor.in/API/V1/abcd1234-ef56-7890/VOICE/919876543210/123456",
    "2Factor VOICE adapter calls the expected V1 VOICE endpoint");
tfHandler.ResponseBody = """{"Status":"Error","Details":"Invalid API Key"}""";
await Reject(() => tfSms.SendAsync(message with { Channel = VerificationChannel.Mobile, Destination = "+919876543210" }, CancellationToken.None),
    "2Factor JSON error status propagates to the caller");
tfHandler.ResponseBody = """{"Status":"Success"}""";
tfHandler.Status = HttpStatusCode.ServiceUnavailable;
await Reject(() => tfSms.SendAsync(message with { Channel = VerificationChannel.Mobile, Destination = "+919876543210" }, CancellationToken.None),
    "2Factor HTTP failures propagate to the caller");
await Reject(() => new TwoFactorVerificationDelivery(tfClient, new TwoFactorDeliveryOptions
    { ApiBaseUrl = "http://2factor.in", ApiKey = "abcd1234-ef56-7890" })
    .SendAsync(message with { Channel = VerificationChannel.Mobile, Destination = "+919876543210" }, CancellationToken.None),
    "2Factor adapter rejects insecure endpoints");
await Reject(() => tfSms.SendAsync(message, CancellationToken.None), "2Factor adapter rejects email messages");

var imgProdEnv = new TestEnvironment(root, Environments.Production);
var invalidImgConfig = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
{
    ["ImageStorage:Provider"] = "UnknownStorage"
}).Build();
await Reject(() => { new ServiceCollection().AddProductImageStorage(invalidImgConfig, imgProdEnv); return Task.CompletedTask; },
    "Unknown image storage provider fails closed");
var cloudinaryConfig = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
{
    ["ImageStorage:Provider"] = "Cloudinary"
}).Build();
using (var cloudServices = new ServiceCollection().AddProductImageStorage(cloudinaryConfig, imgProdEnv).BuildServiceProvider())
{
    await Reject(async () =>
    {
        using var sample = new MemoryStream([1, 2, 3]);
        await cloudServices.GetRequiredService<IProductImageStorage>().UploadAsync(sample, "test.webp", "image/webp", ".webp", CancellationToken.None);
    }, "Missing Cloudinary credentials reject image upload");
}
var cloudHandler = new RecordingHandler
{
    ResponseBody = """{"secure_url":"https://res.cloudinary.com/demo-shop/image/upload/v1234/pradeep-sweets/products/abc.jpg"}"""
};
using var cloudClient = new HttpClient(cloudHandler);
var cloudStorage = new CloudinaryProductImageStorage(cloudClient, new CloudinaryStorageOptions
{
    CloudName = "demo-shop",
    ApiKey = "test-api-key",
    ApiSecret = "test-api-secret",
    Folder = "pradeep-sweets/products",
    Transformation = "f_auto,q_auto,w_800,h_400,c_fill"
}, TimeProvider.System);
using (var sample = new MemoryStream([1, 2, 3]))
{
    var uploadedUrl = await cloudStorage.UploadAsync(
        sample,
        "sweet.jpg",
        "image/jpeg",
        ".jpg",
        CancellationToken.None,
        new ProductImageMetadata(7, "Kaju Katli"));
    Check(cloudHandler.Uri == "https://api.cloudinary.com/v1_1/demo-shop/image/upload" &&
        cloudHandler.Body is not null &&
        cloudHandler.Body.Contains("test-api-key", StringComparison.Ordinal) &&
        cloudHandler.Body.Contains("signature", StringComparison.Ordinal) &&
        cloudHandler.Body.Contains("product-7,kaju-katli", StringComparison.Ordinal) &&
        cloudHandler.Body.Contains("product_id=7|product_name=Kaju Katli", StringComparison.Ordinal) &&
        !cloudHandler.Body.Contains("test-api-secret", StringComparison.Ordinal) &&
        uploadedUrl == "https://res.cloudinary.com/demo-shop/image/upload/f_auto,q_auto,w_800,h_400,c_fill/v1234/pradeep-sweets/products/abc.jpg",
        "Cloudinary adapter uploads with signature, tags, and context without exposing secret and injects WebP/resize transform");
}
cloudHandler.Status = HttpStatusCode.BadRequest;
await Reject(async () =>
{
    using var sample = new MemoryStream([1, 2, 3]);
    await cloudStorage.UploadAsync(sample, "sweet.jpg", "image/jpeg", ".jpg", CancellationToken.None);
}, "Cloudinary upload failures propagate to the caller");
cloudHandler.Status = HttpStatusCode.OK;
cloudHandler.ResponseBody = """{"result":"ok"}""";
Check(CloudinaryProductImageStorage.ExtractPublicId(
    "https://res.cloudinary.com/demo-shop/image/upload/f_auto,q_auto,w_800,h_400,c_fill/v1234/PradeepSweetShop/abc123.jpg",
    "demo-shop") == "PradeepSweetShop/abc123" &&
    CloudinaryProductImageStorage.ExtractPublicId("https://images.unsplash.com/photo-123.jpg", "demo-shop") is null,
    "Cloudinary public_id extraction skips transforms and version and ignores external URLs");
await cloudStorage.DeleteAsync(
    "https://res.cloudinary.com/demo-shop/image/upload/f_auto,q_auto,w_800,h_400,c_fill/v1234/PradeepSweetShop/abc123.jpg",
    CancellationToken.None);
Check(cloudHandler.Uri == "https://api.cloudinary.com/v1_1/demo-shop/image/destroy" &&
    cloudHandler.Body is not null &&
    cloudHandler.Body.Contains("public_id=PradeepSweetShop%2Fabc123", StringComparison.Ordinal) &&
    cloudHandler.Body.Contains("invalidate=true", StringComparison.Ordinal) &&
    !cloudHandler.Body.Contains("test-api-secret", StringComparison.Ordinal),
    "Cloudinary delete calls signed destroy endpoint with invalidate=true and without exposing secret");
var skipHandler = new RecordingHandler();
using var skipClient = new HttpClient(skipHandler);
var skipStorage = new CloudinaryProductImageStorage(skipClient, new CloudinaryStorageOptions
{
    CloudName = "demo-shop", ApiKey = "test-api-key", ApiSecret = "test-api-secret"
}, TimeProvider.System);
await skipStorage.DeleteAsync("https://images.unsplash.com/photo-123.jpg", CancellationToken.None);
Check(skipHandler.Uri is null, "Cloudinary delete safely skips non-Cloudinary URLs");
Console.WriteLine($"Completed {passed} architecture/provider checks.");

sealed class RecordingDelivery : IVerificationDelivery
{
    public VerificationMessage? Message { get; private set; }
    public CancellationToken CancellationToken { get; private set; }
    public Task SendAsync(VerificationMessage message, CancellationToken cancellationToken)
    { Message = message; CancellationToken = cancellationToken; return Task.CompletedTask; }
}
sealed class RecordingHandler : HttpMessageHandler
{
    public string? Uri { get; private set; }
    public string? Authorization { get; private set; }
    public string? Body { get; private set; }
    public string ResponseBody { get; set; } = "";
    public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Uri = request.RequestUri!.ToString(); Authorization = request.Headers.Authorization?.ToString();
        Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        return new HttpResponseMessage(Status) { Content = new StringContent(ResponseBody) };
    }
}
sealed class TestEnvironment(string path, string name) : IHostEnvironment
{
    public string EnvironmentName { get; set; } = name;
    public string ApplicationName { get; set; } = "ArchitectureChecks";
    public string ContentRootPath { get; set; } = path;
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}
