
using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Wusool.Infrastructure.Payments;
using Xunit;

namespace Wusool.UnitTests;

public sealed class PisPaymentGatewayClientTests
{
    [Fact]
    public async Task DisabledGateway_DoesNotSendPaymentRequest()
    {
        // إعدادات اختبار: بوابة الدفع معطّلة
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["PisPaymentGateway:Enabled"] = "false"
                })
            .Build();

        // معالج HTTP وهمي للاختبار فقط
        var handler = new CountingHttpHandler();

        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://example.invalid/")
        };

        var gateway = new PisPaymentGatewayClient(
            httpClient,
            configuration);

        // محاولة إنشاء طلب دفع
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => gateway.InitiatePaymentAsync(
                requestJson: "{}",
                accessToken: "test-token",
                apiKey: "test-key",
                jwsSignature: "test-signature",
                idempotencyKey: "test-idempotency-key"));

        // التأكد من عدم إرسال أي طلب HTTP
        Assert.Equal(0, handler.RequestCount);
    }

    private sealed class CountingHttpHandler : HttpMessageHandler
    {
        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestCount++;

            return Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
