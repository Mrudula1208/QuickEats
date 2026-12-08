using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using QuickEats.API.Exceptions;
using QuickEats.API.Middleware;
using Xunit;

namespace QuickEats.API.Tests.Middleware
{
    public class ExceptionMiddlewareTests
    {
        private sealed class StartedResponseFeature : IHttpResponseFeature
        {
            public int StatusCode { get; set; } = StatusCodes.Status200OK;
            public string? ReasonPhrase { get; set; }
            public IHeaderDictionary Headers { get; set; } = new HeaderDictionary();
            public Stream Body { get; set; } = new MemoryStream();
            public bool HasStarted => true;
            public void OnStarting(Func<object, Task> callback, object state) { }
            public void OnCompleted(Func<object, Task> callback, object state) { }
        }

        [Fact]
        public void MapException_DbUpdateConcurrencyException_Returns409Conflict()
        {
            var (statusCode, message) = ExceptionMiddleware.MapException(new DbUpdateConcurrencyException("Row changed"));

            Assert.Equal(HttpStatusCode.Conflict, statusCode);
            Assert.DoesNotContain("Row changed", message);
        }

        [Fact]
        public void MapException_GenericDbUpdateException_Returns500WithoutLeakingDetails()
        {
            var ex = new DbUpdateException(
                "An error occurred while saving entity changes.",
                new InvalidOperationException("Cannot insert the value NULL into column 'TotalAmount'"));

            var (statusCode, message) = ExceptionMiddleware.MapException(ex);

            Assert.Equal(HttpStatusCode.InternalServerError, statusCode);
            Assert.DoesNotContain("TotalAmount", message);
            Assert.DoesNotContain("NULL", message);
        }

        [Theory]
        [InlineData(2601)]
        [InlineData(2627)]
        [InlineData(547)]
        public void ClassifySqlErrorNumber_UniqueOrReferenceViolation_Returns409Conflict(int sqlErrorNumber)
        {
            var result = ExceptionMiddleware.ClassifySqlErrorNumber(sqlErrorNumber);

            Assert.NotNull(result);
            Assert.Equal(HttpStatusCode.Conflict, result.Value.StatusCode);
        }

        [Theory]
        [InlineData(515)]
        [InlineData(2628)]
        [InlineData(8152)]
        [InlineData(1205)]
        public void ClassifySqlErrorNumber_OtherSqlErrors_ReturnsNullFor500Fallback(int sqlErrorNumber)
        {
            var result = ExceptionMiddleware.ClassifySqlErrorNumber(sqlErrorNumber);

            Assert.Null(result);
        }

        public static IEnumerable<object[]> KnownExceptionCases()
        {
            yield return new object[] { new BadRequestException("Invalid order payload"), 400, "Invalid order payload" };
            yield return new object[] { new UnauthorizedAppException("Invalid session token"), 401, "Invalid session token" };
            yield return new object[] { new ForbiddenException("Access denied"), 403, "Access denied" };
            yield return new object[] { new NotFoundException("Order #12 not found"), 404, "Order #12 not found" };
            yield return new object[] { new InvalidOperationException("Internal SQL constraint detail"), 409, "conflict" };
        }

        [Theory]
        [MemberData(nameof(KnownExceptionCases))]
        public async Task InvokeAsync_MapsDomainExceptionsToExpectedHttpStatusAndJsonBody(
            Exception thrownException,
            int expectedStatusCode,
            string expectedMessageFragment)
        {
            var ctx = new DefaultHttpContext();
            ctx.Response.Body = new MemoryStream();
            var middleware = new ExceptionMiddleware(
                _ => throw thrownException,
                NullLogger<ExceptionMiddleware>.Instance);

            await middleware.InvokeAsync(ctx);

            ctx.Response.Body.Seek(0, SeekOrigin.Begin);
            var body = await new StreamReader(ctx.Response.Body).ReadToEndAsync();
            using var json = JsonDocument.Parse(body);

            Assert.Equal(expectedStatusCode, ctx.Response.StatusCode);
            Assert.Equal("application/json", ctx.Response.ContentType);
            Assert.Contains(expectedMessageFragment, json.RootElement.GetProperty("message").GetString(), StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Internal SQL constraint detail", body);
        }

        [Fact]
        public async Task InvokeAsync_UnhandledException_ReturnsSanitized500WithoutInternalDetails()
        {
            var ctx = new DefaultHttpContext();
            ctx.Response.Body = new MemoryStream();
            var middleware = new ExceptionMiddleware(
                _ => throw new Exception("ConnectionString=Server=secret-prod-sql;Password=123"),
                NullLogger<ExceptionMiddleware>.Instance);

            await middleware.InvokeAsync(ctx);

            ctx.Response.Body.Seek(0, SeekOrigin.Begin);
            var body = await new StreamReader(ctx.Response.Body).ReadToEndAsync();
            Assert.Equal(500, ctx.Response.StatusCode);
            Assert.DoesNotContain("secret-prod-sql", body);
            Assert.Contains("unexpected error", body, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task InvokeAsync_WhenResponseAlreadyStarted_SkipsWritingErrorJson()
        {
            var ctx = new DefaultHttpContext();
            var startedFeature = new StartedResponseFeature();
            ctx.Features.Set<IHttpResponseFeature>(startedFeature);

            var middleware = new ExceptionMiddleware(
                _ => throw new NotFoundException("Too late to rewrite headers"),
                NullLogger<ExceptionMiddleware>.Instance);

            await middleware.InvokeAsync(ctx);

            Assert.Equal(StatusCodes.Status200OK, ctx.Response.StatusCode);
            Assert.Equal(0, startedFeature.Body.Length);
        }
    }
}
