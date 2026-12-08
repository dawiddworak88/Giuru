using Foundation.GenericRepository.Definitions;
using Foundation.GenericRepository.Paginations;
using Foundation.Media.Services.MediaServices;
using Foundation.Pricing.DomainModels;
using Foundation.Pricing.Services;
using NSubstitute;
using Seller.Web.Areas.Clients.Services.PricePreview;
using Seller.Web.Areas.Products.DomainModels;
using Seller.Web.Areas.Shared.Repositories.Products;
using Seller.Web.Shared.Services.Prices;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Giuru.UnitTests.Clients.PricePreview
{
    public class PricePreviewServiceTests
    {
        private const string Token = "token";
        private const string Language = "en";

        private static readonly Guid OrganisationId = Guid.NewGuid();
        private static readonly Guid ClientId = Guid.NewGuid();

        private readonly IProductsRepository _productsRepository = Substitute.For<IProductsRepository>();
        private readonly IPriceService _priceService = Substitute.For<IPriceService>();
        private readonly IPriceClientResolver _priceClientResolver = Substitute.For<IPriceClientResolver>();
        private readonly IPriceProductFactory _priceProductFactory = Substitute.For<IPriceProductFactory>();
        private readonly IProductPricingService _productPricingService = Substitute.For<IProductPricingService>();
        private readonly IMediaService _mediaService = Substitute.For<IMediaService>();

        public PricePreviewServiceTests()
        {
            _priceService.CanSeePrices(ClientId).Returns(true);
        }

        [Fact]
        public async Task GetAsync_WhenPricesAreHidden_ReturnsAnEmptyHiddenPageWithoutLoadingProductsOrPricing()
        {
            _priceService.CanSeePrices(ClientId).Returns(false);

            var result = await GetAsync();

            Assert.True(result.PricesHidden);
            Assert.Empty(result.PagedItems.Data);
            Assert.Equal(0, result.PagedItems.Total);
            Assert.Equal(Constants.DefaultItemsPerPage, result.PagedItems.PageSize);
            Assert.Equal(0, result.PagedItems.PageCount);
            Assert.Empty(_productsRepository.ReceivedCalls());
            Assert.Empty(_priceClientResolver.ReceivedCalls());
            Assert.Empty(_productPricingService.ReceivedCalls());
        }

        [Fact]
        public async Task GetAsync_WhenThePageHasNoProducts_ReturnsAnEmptyPageWithoutResolvingTheClientOrPricing()
        {
            SetUpProducts(total: 30);

            var result = await GetAsync(pageIndex: 5);

            Assert.False(result.PricesHidden);
            Assert.Empty(result.PagedItems.Data);
            Assert.Equal(30, result.PagedItems.Total);
            Assert.Equal(Constants.DefaultItemsPerPage, result.PagedItems.PageSize);
            Assert.Empty(_priceClientResolver.ReceivedCalls());
            Assert.Empty(_productPricingService.ReceivedCalls());
        }

        [Fact]
        public async Task GetAsync_WhenTheCatalogReturnsNothing_ReturnsAnEmptyPage()
        {
            var result = await GetAsync();

            Assert.False(result.PricesHidden);
            Assert.Empty(result.PagedItems.Data);
            Assert.Equal(0, result.PagedItems.Total);
            Assert.Equal(0, result.PagedItems.PageCount);
            Assert.Empty(_productPricingService.ReceivedCalls());
        }

        [Theory]
        [InlineData(0, 0, 1, 25)]
        [InlineData(-1, -1, 1, 25)]
        [InlineData(3, 1, 3, 1)]
        [InlineData(2, 100, 2, 100)]
        [InlineData(2, 101, 2, 100)]
        public async Task GetAsync_NormalizesPaging(int pageIndex, int itemsPerPage, int expectedPageIndex, int expectedItemsPerPage)
        {
            var result = await GetAsync(pageIndex: pageIndex, itemsPerPage: itemsPerPage);

            await _productsRepository.Received(1).GetProductsAsync(
                Token, Language, null, true, OrganisationId, expectedPageIndex, expectedItemsPerPage, null, null);
            Assert.Equal(expectedItemsPerPage, result.PagedItems.PageSize);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task GetAsync_PricesThePageWithTheRequestedPriceTypeAndNoDiscountCode(bool isOutlet)
        {
            var product = CreateProduct();
            SetUpProducts(total: 1, product);
            SetUpPrices(new Price { CurrentPrice = 10, CurrencyCode = "EUR" });

            await GetAsync(isOutlet: isOutlet);

            await _priceProductFactory.Received(1).CreateAsync(
                Arg.Is<IEnumerable<Product>>(x => x.Single() == product), isOutlet);
            await _priceClientResolver.Received(1).ResolveAsync(ClientId, null, Token);
        }

        [Fact]
        public async Task GetAsync_PricesAsOfTheStartOfThePricingDateInUtc()
        {
            SetUpProducts(total: 1, CreateProduct());
            var pricingDates = SetUpPrices();

            await GetAsync(pricingDate: new DateOnly(2026, 12, 1));

            var pricingDate = Assert.Single(pricingDates);
            Assert.Equal(new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc), pricingDate);
            Assert.Equal(DateTimeKind.Utc, pricingDate.Value.Kind);
        }

        [Fact]
        public async Task GetAsync_WithoutAPricingDate_LeavesTheDateToThePricingService()
        {
            SetUpProducts(total: 1, CreateProduct());
            var pricingDates = SetUpPrices();

            await GetAsync(pricingDate: null);

            Assert.Null(Assert.Single(pricingDates));
        }

        [Fact]
        public async Task GetAsync_MapsProductsAndPricesByPosition()
        {
            var imageId = Guid.NewGuid();
            var first = CreateProduct("FIRST", imageId, Guid.NewGuid());
            var second = CreateProduct("SECOND");
            var third = CreateProduct("THIRD");
            third.Images = new[] { Guid.Empty };
            SetUpProducts(total: 3, first, second, third);
            SetUpPrices(
                new Price { CurrentPrice = 10.5m, CurrencyCode = "EUR" },
                null,
                new Price { CurrentPrice = 0, CurrencyCode = "PLN" });
            _mediaService.GetMediaUrl(imageId, 250).Returns("https://media/first");

            var result = await GetAsync();

            var items = result.PagedItems.Data.ToList();
            Assert.False(result.PricesHidden);
            Assert.Equal(new[] { first.Id, second.Id, third.Id }, items.Select(x => x.Id));
            Assert.Equal(new[] { "FIRST", "SECOND", "THIRD" }, items.Select(x => x.Sku));
            Assert.Equal(first.Name, items[0].Name);
            Assert.Equal(new decimal?[] { 10.5m, null, 0 }, items.Select(x => x.Price));
            Assert.Equal(new[] { "EUR", null, "PLN" }, items.Select(x => x.CurrencyCode));
            Assert.Equal(new[] { "https://media/first", null, null }, items.Select(x => x.ImageUrl));
            Assert.Single(_mediaService.ReceivedCalls());
        }

        [Fact]
        public async Task GetAsync_WhenNothingCanBePriced_ReturnsEveryProductWithoutAPrice()
        {
            SetUpProducts(total: 2, CreateProduct("FIRST"), CreateProduct("SECOND"));

            var result = await GetAsync();

            var items = result.PagedItems.Data.ToList();
            Assert.Equal(2, items.Count);
            Assert.All(items, item =>
            {
                Assert.Null(item.Price);
                Assert.Null(item.CurrencyCode);
                Assert.Null(item.ImageUrl);
            });
            Assert.Empty(_mediaService.ReceivedCalls());
        }

        [Fact]
        public async Task GetAsync_ListsVariantsOnlyAndPassesSearchPagingAndTotalThrough()
        {
            SetUpProducts(total: 51, CreateProduct());

            var result = await GetAsync(searchTerm: "sofa", pageIndex: 2);

            await _productsRepository.Received(1).GetProductsAsync(
                Token, Language, "sofa", true, OrganisationId, 2, Constants.DefaultItemsPerPage, null, null);
            Assert.Equal(51, result.PagedItems.Total);
            Assert.Equal(Constants.DefaultItemsPerPage, result.PagedItems.PageSize);
            Assert.Equal(3, result.PagedItems.PageCount);
        }

        [Fact]
        public async Task GetAsync_PassesTheCategoryToTheCatalog()
        {
            var categoryId = Guid.NewGuid();

            await GetAsync(categoryId: categoryId);

            await _productsRepository.Received(1).GetProductsAsync(
                Token, Language, null, true, OrganisationId, 1, 25, null, categoryId);
        }

        [Fact]
        public async Task GetAsync_WhenPricesAreHidden_DoesNotLoadProductsForACategory()
        {
            _priceService.CanSeePrices(ClientId).Returns(false);

            var result = await GetAsync(categoryId: Guid.NewGuid());

            Assert.True(result.PricesHidden);
            Assert.Empty(_productsRepository.ReceivedCalls());
        }

        [Fact]
        public async Task GetAsync_MapsTheCategoryNameOntoEachItem()
        {
            var first = CreateProduct("FIRST");
            first.CategoryName = "Sofas";
            var second = CreateProduct("SECOND");
            SetUpProducts(total: 2, first, second);

            var result = await GetAsync();

            Assert.Equal(new[] { "Sofas", null }, result.PagedItems.Data.Select(x => x.CategoryName));
        }

        private Task<Seller.Web.Areas.Clients.ApiResponseModels.PricePreviewResponseModel> GetAsync(
            string searchTerm = null,
            Guid? categoryId = null,
            bool isOutlet = false,
            DateOnly? pricingDate = null,
            int pageIndex = 1,
            int itemsPerPage = 25)
        {
            var service = new PricePreviewService(
                _productsRepository,
                _priceService,
                _priceClientResolver,
                _priceProductFactory,
                _productPricingService,
                _mediaService);

            return service.GetAsync(
                Token, Language, OrganisationId, ClientId, searchTerm, categoryId, isOutlet, pricingDate, pageIndex, itemsPerPage);
        }

        private static Product CreateProduct(string sku = "SKU", params Guid[] images)
        {
            return new Product { Id = Guid.NewGuid(), Sku = sku, Name = $"Product {sku}", Images = images.Length > 0 ? images : null };
        }

        private void SetUpProducts(long total, params Product[] products)
        {
            _productsRepository.GetProductsAsync(default, default, default, default, default, default, default, default, default)
                .ReturnsForAnyArgs(new PagedResults<IEnumerable<Product>>(total, Constants.DefaultItemsPerPage)
                {
                    Data = products
                });
        }

        // Runs both factories, as the real pricing service does, and records the pricing date it was given.
        private List<DateTime?> SetUpPrices(params Price[] prices)
        {
            var pricingDates = new List<DateTime?>();

            _productPricingService.GetPricesAsync(default, default, default)
                .ReturnsForAnyArgs(async call =>
                {
                    await call.Arg<Func<Task<PriceClient>>>()();
                    await call.Arg<Func<Task<IEnumerable<PriceProduct>>>>()();
                    pricingDates.Add((DateTime?)call[2]);

                    return new PricedProducts(prices);
                });

            return pricingDates;
        }
    }
}
