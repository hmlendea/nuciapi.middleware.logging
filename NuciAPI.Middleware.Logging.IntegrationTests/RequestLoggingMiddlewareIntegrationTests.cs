using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Moq;

using NuciAPI.Middleware;
using NuciAPI.Middleware.Logging;
using NuciLog.Core;

using NUnit.Framework;

namespace NuciAPI.Middleware.Logging.IntegrationTests
{
    [TestFixture]
    public sealed class RequestLoggingMiddlewareIntegrationTests
    {
        private Mock<ILogger> logger = null!;
        private IHost host = null!;
        private HttpClient client = null!;

        [SetUp]
        public async Task SetUp()
        {
            logger = new Mock<ILogger>();
            host = CreateHost(async context => await context.Response.WriteAsync("OK"));
            await host.StartAsync();
            client = host.GetTestClient();
        }

        [TearDown]
        public async Task TearDown()
        {
            client.Dispose();
            await host.StopAsync();
            host.Dispose();
        }

        [Test]
        public async Task GivenARequestThroughTheApplicationPipeline_WhenEndpointReturnsSuccess_ThenResponseAndTerminalLogsAreProduced()
        {
            using HttpResponseMessage response = await SendRequestAsync(HttpMethod.Get, "/orders?page=1");
            string responseBody = await response.Content.ReadAsStringAsync();
            IReadOnlyList<LogInfo> terminalLogInfos = GetTerminalLogInfos();

            Assert.Multiple(() =>
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(responseBody, Is.EqualTo("OK"));
                Assert.That(GetInfoInvocationCount(), Is.EqualTo(2));
                Assert.That(GetErrorInvocationCount(), Is.EqualTo(0));
                Assert.That(terminalLogInfos.Select(logInfo => logInfo.Key.Name), Does.Contain("StatusCode"));
                Assert.That(terminalLogInfos.Select(logInfo => logInfo.Key.Name), Does.Contain("ElapsedMilliseconds"));
            });
        }

        [Test]
        public async Task GivenARequestWithHttpMetadata_WhenApplicationPipelineRuns_ThenMetadataIsIncludedInStartedLog()
        {
            using HttpRequestMessage request = new(HttpMethod.Post, "/orders?status=pending")
            {
                Content = new StringContent("{}", Encoding.UTF8, "application/json")
            };
            request.Headers.Accept.ParseAdd("application/json");
            request.Headers.UserAgent.ParseAdd("IntegrationTestClient/1.0");
            request.Headers.Add("X-Forwarded-For", "203.0.113.50");
            request.Headers.Add(NuciApiHeaderNames.ClientId, "DummyUser");
            request.Headers.Add(NuciApiHeaderNames.RequestId, "request-42");
            request.Headers.Add(NuciApiHeaderNames.Timestamp, "2026-12-08T00:00:00Z");
            request.Headers.Add(NuciApiHeaderNames.HmacToken, "dummy-token");

            using HttpResponseMessage response = await client.SendAsync(request);
            IReadOnlyList<LogInfo> startedLogInfos = GetStartedLogInfos();
            IEnumerable<string> names = startedLogInfos.Select(logInfo => logInfo.Key.Name);

            Assert.Multiple(() =>
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(names, Does.Contain("Accept"));
                Assert.That(names, Does.Contain("ClientId"));
                Assert.That(names, Does.Contain("ContentLength"));
                Assert.That(names, Does.Contain("ContentType"));
                Assert.That(names, Does.Contain("HmacToken"));
                Assert.That(names, Does.Contain("IpAddress"));
                Assert.That(names, Does.Contain("Path"));
                Assert.That(names, Does.Contain("QueryString"));
                Assert.That(names, Does.Contain("RequestId"));
                Assert.That(names, Does.Contain("Timestamp"));
                Assert.That(names, Does.Contain("UserAgent"));
            });
        }

        [TestCase(200)]
        [TestCase(201)]
        [TestCase(204)]
        [TestCase(299)]
        public async Task GivenA2xxEndpointResponse_WhenApplicationPipelineRuns_ThenSuccessIsLogged(int statusCode)
        {
            await ReplaceHostAsync(async context =>
            {
                context.Response.StatusCode = statusCode;
                await context.Response.WriteAsync("Success");
            });

            using HttpResponseMessage response = await SendRequestAsync(HttpMethod.Get, "/status");

            Assert.Multiple(() =>
            {
                Assert.That((int)response.StatusCode, Is.EqualTo(statusCode));
                Assert.That(GetInfoInvocationCount(), Is.EqualTo(2));
                Assert.That(GetErrorInvocationCount(), Is.EqualTo(0));
            });
        }

        [TestCase(100)]
        [TestCase(199)]
        [TestCase(300)]
        [TestCase(404)]
        [TestCase(500)]
        [TestCase(503)]
        public async Task GivenANon2xxEndpointResponse_WhenApplicationPipelineRuns_ThenFailureIsLogged(int statusCode)
        {
            await ReplaceHostAsync(async context =>
            {
                context.Response.StatusCode = statusCode;
                await context.Response.WriteAsync("Failure");
            });

            using HttpResponseMessage response = await SendRequestAsync(HttpMethod.Get, "/status");

            Assert.Multiple(() =>
            {
                Assert.That((int)response.StatusCode, Is.EqualTo(statusCode));
                Assert.That(GetInfoInvocationCount(), Is.EqualTo(1));
                Assert.That(GetErrorInvocationCount(), Is.EqualTo(1));
            });
        }

        [Test]
        public async Task GivenAnEndpointException_WhenApplicationPipelineRuns_ThenExceptionIsRethrownAndFailureIsLogged()
        {
            await ReplaceHostAsync(_ => throw new InvalidOperationException("endpoint failure"));

            InvalidOperationException exception = (await Assert.ThrowsAsync<InvalidOperationException>(
                async () => await SendRequestAsync(HttpMethod.Get, "/failure")))!;

            Assert.Multiple(() =>
            {
                Assert.That(exception.Message, Is.EqualTo("endpoint failure"));
                Assert.That(GetInfoInvocationCount(), Is.EqualTo(1));
                Assert.That(GetErrorInvocationCount(), Is.EqualTo(1));
            });
        }

        private IHost CreateHost(RequestDelegate endpoint)
            => Host.CreateDefaultBuilder()
                .ConfigureWebHostDefaults(webBuilder =>
                {
                    webBuilder.UseTestServer()
                        .ConfigureServices(services => services.AddSingleton(logger.Object))
                        .Configure(app =>
                        {
                            app.UseNuciApiRequestLogging();
                            app.Run(endpoint);
                        });
                })
                .Build();

        private async Task ReplaceHostAsync(RequestDelegate endpoint)
        {
            await host.StopAsync();
            host.Dispose();
            client.Dispose();
            host = CreateHost(endpoint);
            await host.StartAsync();
            client = host.GetTestClient();
        }

        private async Task<HttpResponseMessage> SendRequestAsync(HttpMethod method, string path)
        {
            using HttpRequestMessage request = new(method, path);
            request.Headers.Add("X-Forwarded-For", "203.0.113.50");
            return await client.SendAsync(request);
        }

        private int GetInfoInvocationCount()
            => logger.Invocations.Count(invocation => invocation.Method.Name == nameof(ILogger.Info));

        private int GetErrorInvocationCount()
            => logger.Invocations.Count(invocation => invocation.Method.Name == nameof(ILogger.Error));

        private IReadOnlyList<LogInfo> GetStartedLogInfos()
            => GetLogInfos(nameof(ILogger.Info), 0);

        private IReadOnlyList<LogInfo> GetTerminalLogInfos()
            => GetLogInfos(nameof(ILogger.Info), 1);

        private IReadOnlyList<LogInfo> GetLogInfos(string methodName, int invocationIndex)
            => ((IEnumerable<LogInfo>)logger.Invocations
                .Where(invocation => invocation.Method.Name == methodName)
                .ElementAt(invocationIndex)
                .Arguments[2]!)
                .ToList();
    }
}
