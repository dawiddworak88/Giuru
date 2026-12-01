using Foundation.ApiExtensions.Definitions;
using Foundation.Extensions.ModelBuilders;
using Foundation.GenericRepository.Definitions;
using Foundation.Localization;
using Foundation.PageContent.ComponentModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using NSubstitute;
using Seller.Web.Areas.Clients.Controllers;
using Seller.Web.Areas.Clients.ModelBuilders;
using Seller.Web.Areas.Clients.ViewModels;
using Seller.Web.Areas.Products.DomainModels;
using Seller.Web.Areas.Products.Repositories;
using Seller.Web.Shared.Configurations;
using Seller.Web.Shared.ModelBuilders.DrawerMenu;
using Seller.Web.Shared.ModelBuilders.MenuTiles;
using Seller.Web.Shared.Repositories.Clients;
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using SellerClient = Seller.Web.Areas.Clients.DomainModels.Client;

namespace Giuru.UnitTests.Clients.PricePreview
{
    // The Seller portal's Price Preview page is behind the Grula gate: without Grula the page answers 404
    // and the "Price preview" entry is absent from the tiles and the drawer. With Grula it sits right after Discount codes.
    public class PricePreviewPageTests
    {
        private static readonly AppSettings GrulaConfigured = new AppSettings { GrulaAccessToken = "test-token", GrulaEnvironmentId = Guid.NewGuid().ToString() };

        [Fact]
        public async Task Index_WhenGrulaIsNotConfigured_Returns404WithoutBuildingThePage()
        {
            var pageModelBuilder = Substitute.For<IAsyncComponentModelBuilder<ComponentModelBase, PricePreviewPageViewModel>>();
            var controller = new PricePreviewController(pageModelBuilder, Options.Create(new AppSettings()));

            var result = await controller.Index();

            Assert.IsType<NotFoundResult>(result);
            Assert.Empty(pageModelBuilder.ReceivedCalls());
        }

        [Fact]
        public async Task Index_WhenGrulaIsConfigured_ReturnsThePage()
        {
            var pageModelBuilder = Substitute.For<IAsyncComponentModelBuilder<ComponentModelBase, PricePreviewPageViewModel>>();
            var viewModel = new PricePreviewPageViewModel();
            pageModelBuilder.BuildModelAsync(Arg.Any<ComponentModelBase>()).Returns(viewModel);
            var controller = new PricePreviewController(pageModelBuilder, Options.Create(GrulaConfigured))
            {
                ControllerContext = new ControllerContext { HttpContext = CreateHttpContext() },
                TempData = Substitute.For<ITempDataDictionary>()
            };

            var result = await controller.Index();

            Assert.Same(viewModel, Assert.IsType<ViewResult>(result).Model);
        }

        [Fact]
        public void Tiles_WhenGrulaIsConfigured_ListPricePreviewRightAfterDiscountCodes()
        {
            var titles = BuildTileTitles(GrulaConfigured);

            Assert.Equal(new[] { "Orders", "Discount codes", "Price preview" }, titles.Take(3));
        }

        [Fact]
        public void Tiles_WhenGrulaIsNotConfigured_OmitPricePreview()
        {
            Assert.DoesNotContain("Price preview", BuildTileTitles(new AppSettings()));
        }

        [Fact]
        public void Drawer_WhenGrulaIsConfigured_ListsPricePreviewRightAfterDiscountCodes()
        {
            var titles = BuildDrawerOrdersGroupTitles(GrulaConfigured);

            Assert.Equal(new[] { "Orders", "Discount codes", "Price preview" }, titles);
        }

        [Fact]
        public void Drawer_WhenGrulaIsNotConfigured_OmitsPricePreview()
        {
            Assert.DoesNotContain("Price preview", BuildDrawerOrdersGroupTitles(new AppSettings()));
        }

        [Fact]
        public async Task PricePreview_ListsEnabledClientsOnlySortedByName()
        {
            var clientsRepository = Substitute.For<IClientsRepository>();
            clientsRepository.GetAllClientsAsync("token", "en").Returns(new[]
            {
                new SellerClient { Id = Guid.NewGuid(), Name = "Charlie" },
                new SellerClient { Id = Guid.NewGuid(), Name = "Bravo", IsDisabled = true },
                new SellerClient { Id = Guid.NewGuid(), Name = "Alpha" }
            });

            var viewModel = await BuildPricePreviewAsync(clientsRepository, Substitute.For<LinkGenerator>());

            Assert.Equal(new[] { "Alpha", "Charlie" }, viewModel.Clients.Select(x => x.Name));
            Assert.Equal(Constants.DefaultItemsPerPage, viewModel.DefaultItemsPerPage);
        }

        [Fact]
        public async Task PricePreview_OffersLeafCategoriesOrderedByLevelThenName()
        {
            var categoriesRepository = Substitute.For<ICategoriesRepository>();
            categoriesRepository.GetAllCategoriesAsync("token", "en", true, nameof(Category.Level)).Returns(new[]
            {
                new Category { Id = Guid.NewGuid(), Name = "Zebra", Level = 1 },
                new Category { Id = Guid.NewGuid(), Name = "Beta", Level = 2 },
                new Category { Id = Guid.NewGuid(), Name = "Alpha", Level = 2 },
                new Category { Id = Guid.NewGuid(), Name = "Root", Level = 0 }
            });

            var viewModel = await BuildPricePreviewAsync(Substitute.For<IClientsRepository>(), Substitute.For<LinkGenerator>(), categoriesRepository);

            Assert.Equal(new[] { "Root", "Zebra", "Alpha", "Beta" }, viewModel.Categories.Select(x => x.Name));
            await categoriesRepository.Received(1).GetAllCategoriesAsync("token", "en", true, nameof(Category.Level));
        }

        [Fact]
        public async Task PricePreview_WhenThereAreNoCategories_OffersNone()
        {
            var viewModel = await BuildPricePreviewAsync(Substitute.For<IClientsRepository>(), Substitute.For<LinkGenerator>());

            Assert.Empty(viewModel.Categories);
        }

        [Fact]
        public async Task PricePreview_CarriesTheFilterLabels()
        {
            var viewModel = await BuildPricePreviewAsync(Substitute.For<IClientsRepository>(), Substitute.For<LinkGenerator>());

            Assert.Equal("Price type", viewModel.PriceTypeLabel);
            Assert.Equal("Regular", viewModel.RegularLabel);
            Assert.Equal("Outlet", viewModel.OutletLabel);
            Assert.Equal("Pricing date", viewModel.PricingDateLabel);
            Assert.Equal("Leave empty for the current price", viewModel.PricingDateHelperText);
            Assert.Equal("Category", viewModel.CategoryLabel);
            Assert.Equal("All categories", viewModel.AllCategoriesLabel);
        }

        [Fact]
        public async Task PricePreview_SearchesThroughThePricePreviewApi()
        {
            var linkGenerator = Substitute.For<LinkGenerator>();
            linkGenerator.GetPathByAddress(
                    Arg.Is<RouteValuesAddress>(x => IsPricePreviewApiGet(x)),
                    Arg.Any<RouteValueDictionary>(),
                    Arg.Any<PathString>(),
                    Arg.Any<FragmentString>(),
                    Arg.Any<LinkOptions>())
                .Returns("/en/Clients/PricePreviewApi/Get");

            var viewModel = await BuildPricePreviewAsync(Substitute.For<IClientsRepository>(), linkGenerator);

            Assert.Equal("/en/Clients/PricePreviewApi/Get", viewModel.SearchApiUrl);
        }

        private static bool IsPricePreviewApiGet(RouteValuesAddress address)
        {
            return Equals(address.ExplicitValues["controller"], "PricePreviewApi")
                && Equals(address.ExplicitValues["action"], "Get")
                && Equals(address.ExplicitValues["Area"], "Clients");
        }

        private static Task<PricePreviewViewModel> BuildPricePreviewAsync(
            IClientsRepository clientsRepository, LinkGenerator linkGenerator, ICategoriesRepository categoriesRepository = null)
        {
            var builder = new PricePreviewModelBuilder(
                GlobalLocalizer(),
                ClientLocalizer(),
                clientsRepository,
                categoriesRepository ?? Substitute.For<ICategoriesRepository>(),
                linkGenerator);

            return builder.BuildModelAsync(new ComponentModelBase { Token = "token", Language = "en" });
        }

        private static DefaultHttpContext CreateHttpContext()
        {
            var context = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity())
            };
            var authentication = Substitute.For<IAuthenticationService>();
            var properties = new AuthenticationProperties();
            properties.StoreTokens(new[] { new AuthenticationToken { Name = ApiExtensionsConstants.TokenName, Value = "token" } });
            authentication.AuthenticateAsync(Arg.Any<HttpContext>(), Arg.Any<string>())
                .Returns(Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(context.User, properties, "test"))));
            context.RequestServices = new ServiceCollection().AddSingleton(authentication).BuildServiceProvider();
            return context;
        }

        private static string[] BuildTileTitles(AppSettings settings)
        {
            var builder = new MenuTilesModelBuilder(
                GlobalLocalizer(),
                Substitute.For<IStringLocalizer<DashboardResources>>(),
                ClientLocalizer(),
                Substitute.For<IStringLocalizer<TeamMembersResources>>(),
                Options.Create(settings),
                Substitute.For<LinkGenerator>());

            return builder.BuildModel().Tiles.Select(x => x.Title).ToArray();
        }

        private static string[] BuildDrawerOrdersGroupTitles(AppSettings settings)
        {
            var builder = new DrawerMenuModelBuilder(
                GlobalLocalizer(),
                Substitute.For<IStringLocalizer<DashboardResources>>(),
                ClientLocalizer(),
                Substitute.For<IStringLocalizer<TeamMembersResources>>(),
                Options.Create(settings),
                Substitute.For<LinkGenerator>());

            return builder.BuildModel().First().Items.Select(x => x.Title).ToArray();
        }

        private static IStringLocalizer<GlobalResources> GlobalLocalizer()
        {
            var localizer = Substitute.For<IStringLocalizer<GlobalResources>>();
            localizer["Orders"].Returns(new LocalizedString("Orders", "Orders"));
            localizer["Outlet"].Returns(new LocalizedString("Outlet", "Outlet"));
            localizer["Category"].Returns(new LocalizedString("Category", "Category"));
            return localizer;
        }

        private static IStringLocalizer<ClientResources> ClientLocalizer()
        {
            var localizer = Substitute.For<IStringLocalizer<ClientResources>>();
            localizer["DiscountCodes"].Returns(new LocalizedString("DiscountCodes", "Discount codes"));
            localizer["PricePreview"].Returns(new LocalizedString("PricePreview", "Price preview"));
            localizer["PriceType"].Returns(new LocalizedString("PriceType", "Price type"));
            localizer["Regular"].Returns(new LocalizedString("Regular", "Regular"));
            localizer["PricingDate"].Returns(new LocalizedString("PricingDate", "Pricing date"));
            localizer["PricingDateHelperText"].Returns(new LocalizedString("PricingDateHelperText", "Leave empty for the current price"));
            localizer["AllCategories"].Returns(new LocalizedString("AllCategories", "All categories"));
            return localizer;
        }
    }
}
