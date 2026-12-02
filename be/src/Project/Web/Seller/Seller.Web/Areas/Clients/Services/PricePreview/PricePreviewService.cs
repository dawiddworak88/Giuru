using Foundation.Extensions.ExtensionMethods;
using Foundation.GenericRepository.Definitions;
using Foundation.GenericRepository.Paginations;
using Foundation.Media.Services.MediaServices;
using Foundation.Pricing.Services;
using Seller.Web.Areas.Clients.ApiResponseModels;
using Seller.Web.Areas.Orders.Definitions;
using Seller.Web.Areas.Products.DomainModels;
using Seller.Web.Areas.Shared.Repositories.Products;
using Seller.Web.Shared.Services.Prices;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Seller.Web.Areas.Clients.Services.PricePreview
{
    public class PricePreviewService : IPricePreviewService
    {
        private readonly IProductsRepository _productsRepository;
        private readonly IPriceService _priceService;
        private readonly IPriceClientResolver _priceClientResolver;
        private readonly IPriceProductFactory _priceProductFactory;
        private readonly IProductPricingService _productPricingService;
        private readonly IMediaService _mediaService;

        public PricePreviewService(
            IProductsRepository productsRepository,
            IPriceService priceService,
            IPriceClientResolver priceClientResolver,
            IPriceProductFactory priceProductFactory,
            IProductPricingService productPricingService,
            IMediaService mediaService)
        {
            _productsRepository = productsRepository;
            _priceService = priceService;
            _priceClientResolver = priceClientResolver;
            _priceProductFactory = priceProductFactory;
            _productPricingService = productPricingService;
            _mediaService = mediaService;
        }

        public async Task<PricePreviewResponseModel> GetAsync(
            string token,
            string language,
            Guid? organisationId,
            Guid clientId,
            string searchTerm,
            Guid? categoryId,
            bool isOutlet,
            DateOnly? pricingDate,
            int pageIndex,
            int itemsPerPage)
        {
            pageIndex = pageIndex <= 0 ? Constants.DefaultPageIndex : pageIndex;
            itemsPerPage = itemsPerPage <= 0 ? Constants.DefaultItemsPerPage : Math.Min(itemsPerPage, Constants.MaxItemsPerPage);

            // Asked up front so that "hidden" is told apart from "Grula has no price", and nothing is loaded for it.
            if (!_priceService.CanSeePrices(clientId))
            {
                return new PricePreviewResponseModel
                {
                    PricesHidden = true,
                    PagedItems = CreatePage(0, itemsPerPage, Enumerable.Empty<PricePreviewItemResponseModel>())
                };
            }

            // Variants only, the same items the order form offers: a primary product has no primary product SKU,
            // so Grula is never asked to price it and it could only ever show "No price".
            var products = await _productsRepository.GetProductsAsync(
                token,
                language,
                searchTerm,
                hasPrimaryProduct: true,
                sellerId: organisationId,
                pageIndex,
                itemsPerPage,
                orderBy: null,
                categoryId: categoryId);

            var productsList = (products?.Data).OrEmptyIfNull().ToList();

            if (productsList.Count is 0)
            {
                return new PricePreviewResponseModel
                {
                    PagedItems = CreatePage(products?.Total ?? 0, itemsPerPage, Enumerable.Empty<PricePreviewItemResponseModel>())
                };
            }

            // A Price Preview never applies a Discount Code.
            var prices = await _productPricingService.GetPricesAsync(
                () => _priceProductFactory.CreateAsync(productsList, isOutletPurchase: isOutlet),
                () => _priceClientResolver.ResolveAsync(clientId, discountCode: null, token),
                pricingDate?.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));

            var items = productsList.Select((product, index) => CreateItem(product, prices.ElementAtOrDefault(index))).ToList();

            return new PricePreviewResponseModel
            {
                PagedItems = CreatePage(products.Total, itemsPerPage, items)
            };
        }

        private PricePreviewItemResponseModel CreateItem(Product product, Foundation.Pricing.DomainModels.Price price)
        {
            var firstImage = product.Images.OrEmptyIfNull().FirstOrDefault();

            return new PricePreviewItemResponseModel
            {
                Id = product.Id,
                Sku = product.Sku,
                Name = product.Name,
                CategoryName = product.CategoryName,
                ImageUrl = firstImage != Guid.Empty
                    ? _mediaService.GetMediaUrl(firstImage, OrdersConstants.Basket.BasketProductImageMaxWidth)
                    : null,
                Price = price?.CurrentPrice,
                CurrencyCode = price?.CurrencyCode
            };
        }

        private static PagedResults<IEnumerable<PricePreviewItemResponseModel>> CreatePage(
            long total, int itemsPerPage, IEnumerable<PricePreviewItemResponseModel> items)
        {
            return new PagedResults<IEnumerable<PricePreviewItemResponseModel>>(total, itemsPerPage)
            {
                Data = items
            };
        }
    }
}
