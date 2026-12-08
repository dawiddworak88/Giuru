using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Seller.Web.Areas.Clients.ApiControllers;
using Seller.Web.Areas.Clients.Services.PricePreview;
using Seller.Web.Shared.Configurations;
using System;
using System.Threading.Tasks;

namespace Giuru.UnitTests.Clients.PricePreview
{
    // Only the requests the controller turns away; the happy path is covered by the integration tests.
    public class PricePreviewApiControllerTests
    {
        private readonly IPricePreviewService _pricePreviewService = Substitute.For<IPricePreviewService>();

        [Fact]
        public async Task Get_WhenGrulaIsNotConfigured_Returns404WithoutCallingTheService()
        {
            var controller = CreateController(new AppSettings());

            var result = await controller.Get(Guid.NewGuid(), null, null, false, null, 1, 25);

            Assert.Equal(StatusCodes.Status404NotFound, Assert.IsType<StatusCodeResult>(result).StatusCode);
            Assert.Empty(_pricePreviewService.ReceivedCalls());
        }

        [Fact]
        public async Task Get_WithoutAClient_Returns400WithoutCallingTheService()
        {
            var controller = CreateController(GrulaSettings());

            var result = await controller.Get(null, null, null, false, null, 1, 25);

            Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<StatusCodeResult>(result).StatusCode);
            Assert.Empty(_pricePreviewService.ReceivedCalls());
        }

        [Fact]
        public async Task Get_WithAnUnreadableQueryValue_Returns400WithoutCallingTheService()
        {
            var controller = CreateController(GrulaSettings());
            controller.ModelState.AddModelError("pricingDate", "The value 'tomorrow' is not valid.");

            var result = await controller.Get(Guid.NewGuid(), null, null, false, null, 1, 25);

            Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<StatusCodeResult>(result).StatusCode);
            Assert.Empty(_pricePreviewService.ReceivedCalls());
        }

        [Fact]
        public async Task Get_PassesTheFiltersThroughToTheService()
        {
            var clientId = Guid.NewGuid();
            var categoryId = Guid.NewGuid();
            var pricingDate = new DateOnly(2026, 12, 1);
            var controller = CreateController(GrulaSettings());

            var result = await controller.Get(clientId, "sofa", categoryId, true, pricingDate, 2, 10);

            Assert.Equal(StatusCodes.Status200OK, Assert.IsType<ObjectResult>(result).StatusCode);
            await _pricePreviewService.Received(1).GetAsync(
                Arg.Any<string>(), Arg.Any<string>(), Arg.Any<Guid?>(), clientId, "sofa", categoryId, true, pricingDate, 2, 10);
        }

        private static AppSettings GrulaSettings()
        {
            return new AppSettings { GrulaAccessToken = "test-token", GrulaEnvironmentId = Guid.NewGuid().ToString() };
        }

        private PricePreviewApiController CreateController(AppSettings settings)
        {
            // Reading the access token needs an authentication service, even when nobody is signed in.
            var authentication = Substitute.For<IAuthenticationService>();
            authentication.AuthenticateAsync(Arg.Any<HttpContext>(), Arg.Any<string>())
                .Returns(Task.FromResult(AuthenticateResult.NoResult()));

            return new PricePreviewApiController(_pricePreviewService, Options.Create(settings))
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        RequestServices = new ServiceCollection().AddSingleton(authentication).BuildServiceProvider()
                    }
                }
            };
        }
    }
}
