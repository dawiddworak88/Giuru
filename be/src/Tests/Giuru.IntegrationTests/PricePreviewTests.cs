using Catalog.Api.v1.Products.RequestModels;
using Giuru.IntegrationTests.Definitions;
using Giuru.IntegrationTests.Helpers;
using Seller.Web.Areas.Clients.ApiResponseModels;
using System;
using System.Linq;
using System.Net;
using System.Threading.Tasks;

namespace Giuru.IntegrationTests
{
    // Grula is configured but unreachable in the fixture, so every product comes back without a price.
    [Collection(nameof(ApiCollection))]
    public class PricePreviewTests
    {
        private readonly ApiFixture _apiFixture;

        public PricePreviewTests(ApiFixture apiFixture)
        {
            _apiFixture = apiFixture;
        }

        // Only variants are listed, the same items the order form offers: Grula never prices a primary product.
        [Fact]
        public async Task Get_SearchesTheSellersVariantsByNameOrSkuAndReturnsThemForTheClient()
        {
            // One lower-case word, so that search neither splits it nor misses it as a SKU prefix.
            var prefix = $"pp{Guid.NewGuid():N}"[..14];
            var firstSku = $"{prefix}a";
            var secondSku = $"{prefix}b";
            var clientId = await ClientHelper.CreateClientAsync(_apiFixture, "PricePreview");

            try
            {
                var primaryProductId = await CreateProductAsync($"{prefix}p", primaryProductId: null);
                var firstProductId = await CreateProductAsync(firstSku, primaryProductId);
                var secondProductId = await CreateProductAsync(secondSku, primaryProductId);

                var byPrefix = await GetAsync(clientId, prefix);

                Assert.False(byPrefix.PricesHidden);
                Assert.Equal(2, byPrefix.PagedItems.Total);
                Assert.Equal(
                    new[] { firstProductId, secondProductId }.OrderBy(x => x),
                    byPrefix.PagedItems.Data.Select(x => (Guid?)x.Id).OrderBy(x => x));
                Assert.All(byPrefix.PagedItems.Data, item =>
                {
                    Assert.Null(item.Price);
                    Assert.Null(item.CurrencyCode);
                });

                // The products' own category narrows the list as before and names each item; another one empties it.
                var byCategory = await GetAsync(clientId, prefix, Products.Lamica.CategoryId);

                Assert.Equal(2, byCategory.PagedItems.Total);
                Assert.All(byCategory.PagedItems.Data, item => Assert.False(string.IsNullOrWhiteSpace(item.CategoryName)));

                var byOtherCategory = await GetAsync(clientId, prefix, Guid.NewGuid());

                Assert.Equal(0, byOtherCategory.PagedItems.Total);
                Assert.Empty(byOtherCategory.PagedItems.Data);

                var bySku = await GetAsync(clientId, firstSku);

                Assert.Equal(1, bySku.PagedItems.Total);
                Assert.Equal(firstSku, Assert.Single(bySku.PagedItems.Data).Sku);
            }
            finally
            {
                await ClientHelper.DeleteClientAsync(_apiFixture, clientId);
            }
        }

        // The controller has no [ApiController], so only real query binding shows that an unreadable date is refused
        // rather than silently priced for now.
        [Theory]
        [InlineData("&pricingDate=2026-12-01", HttpStatusCode.OK)]
        [InlineData("&pricingDate=tomorrow", HttpStatusCode.BadRequest)]
        [InlineData("&pricingDate=2026-13-01", HttpStatusCode.BadRequest)]
        public async Task Get_BindsThePricingDateOrRefusesIt(string pricingDateQuery, HttpStatusCode expectedStatusCode)
        {
            var clientId = await ClientHelper.CreateClientAsync(_apiFixture, "PricePreview");

            try
            {
                var response = await _apiFixture.SellerWebClient.GetForResponseAsync(
                    $"{ApiEndpoints.GetPricePreviewApiEndpoint}?clientId={clientId}&searchTerm=pp-no-such-product{pricingDateQuery}");

                Assert.Equal(expectedStatusCode, response.StatusCode);
            }
            finally
            {
                await ClientHelper.DeleteClientAsync(_apiFixture, clientId);
            }
        }

        [Fact]
        public async Task Get_WithoutAClient_Returns400()
        {
            var response = await _apiFixture.SellerWebClient.GetForResponseAsync(
                $"{ApiEndpoints.GetPricePreviewApiEndpoint}?isOutlet=false");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        private async Task<Guid?> CreateProductAsync(string sku, Guid? primaryProductId)
        {
            return await InventoryHelper.CreateProductAndAddToStockAsync(_apiFixture, new ProductRequestModel
            {
                PrimaryProductId = primaryProductId,
                Name = $"Preview {sku}",
                Sku = sku,
                CategoryId = Products.Lamica.CategoryId,
                IsPublished = true
            });
        }

        private async Task<PricePreviewResponseModel> GetAsync(Guid clientId, string searchTerm, Guid? categoryId = null)
        {
            var categoryQuery = categoryId.HasValue ? $"&categoryId={categoryId}" : string.Empty;

            return await _apiFixture.SellerWebClient.GetAsync<PricePreviewResponseModel>(
                $"{ApiEndpoints.GetPricePreviewApiEndpoint}?clientId={clientId}&searchTerm={searchTerm}&isOutlet=false{categoryQuery}");
        }
    }
}
