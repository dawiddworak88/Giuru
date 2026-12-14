using Buyer.Web.Areas.Products.Repositories.Products;
using Buyer.Web.Areas.Products.ViewModels.Products;
using Buyer.Web.Shared.ComponentModels.Files;
using Buyer.Web.Shared.ViewModels.Files;
using Foundation.Extensions.ExtensionMethods;
using Foundation.Extensions.ModelBuilders;
using Foundation.Localization;
using Foundation.PageContent.ComponentModels;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Localization;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Buyer.Web.Shared.ViewModels.Sidebar;
using Foundation.PageContent.Components.CarouselGrids.ViewModels;
using Foundation.GenericRepository.Paginations;
using Buyer.Web.Areas.Products.DomainModels;
using Foundation.PageContent.Components.CarouselGrids.Definitions;
using Buyer.Web.Shared.Services.Baskets;
using Buyer.Web.Shared.ViewModels.Modals;
using Foundation.PageContent.Components.Images;
using Foundation.PageContent.Definitions;
using Foundation.Media.Services.MediaServices;
using Buyer.Web.Shared.Definitions.Files;
using Buyer.Web.Shared.Repositories.Media;
using Buyer.Web.Shared.Services.Prices;
using System;
using Foundation.Pricing.Services;
using Microsoft.Extensions.Options;
using Buyer.Web.Shared.Configurations;
using Buyer.Web.Areas.Products.ComponentModels;
using Buyer.Web.Areas.Products.Services.Products;
using Buyer.Web.Areas.Products.Repositories;
using Buyer.Web.Areas.Products.Services.ProductColors;
using Buyer.Web.Areas.Products.Services.DeliveryMessages;
using Buyer.Web.Shared.ViewModels.Toasts;
using Buyer.Web.Shared.Repositories.LeadTime;
using Buyer.Web.Shared.Services.DeliveryDates;

namespace Buyer.Web.Areas.Products.ModelBuilders.Products
{
    public class ProductDetailModelBuilder : IAsyncComponentModelBuilder<PriceComponentModel, ProductDetailViewModel>
    {
        private readonly IAsyncComponentModelBuilder<FilesComponentModel, FilesViewModel> _filesModelBuilder;
        private readonly IAsyncComponentModelBuilder<ComponentModelBase, SidebarViewModel> _sidebarModelBuilder;
        private readonly IAsyncComponentModelBuilder<ComponentModelBase, ModalViewModel> _modalModelBuilder;
        private readonly IModelBuilder<SuccessAddProductToBasketViewModel> _toastSuccessAddProductToBasket;
        private readonly IProductsRepository _productsRepository;
        private readonly IOutletRepository _outletRepository;
        private readonly IStringLocalizer<InventoryResources> _inventoryResources;
        private readonly IStringLocalizer<GlobalResources> _globalLocalizer;
        private readonly IStringLocalizer<OrderResources> _orderResources;
        private readonly IStringLocalizer<ProductResources> _productLocalizer;
        private readonly IMediaService _mediaService;
        private readonly LinkGenerator _linkGenerator;
        private readonly IBasketService _basketService;
        private readonly IMediaItemsRepository _mediaItemsRepository;
        private readonly IOptions<AppSettings> _options;
        private readonly IProductsService _productsService;
        private readonly IProductColorsService _productColorsService;
        private readonly ILeadTimeRepository _leadTimeRepository;
        private readonly IDeliveryMessageHelper _deliveryMessageHelper;
        private readonly IExpectedDeliveryDateService _expectedDeliveryDateService;
        private readonly IPriceProductFactory _priceProductFactory;
        private readonly IProductPricingService _productPricingService;
        private readonly IPriceClientResolver _priceClientResolver;
        private readonly IApplicableDiscountCodeService _applicableDiscountCodeService;

        public ProductDetailModelBuilder(
            IAsyncComponentModelBuilder<FilesComponentModel, FilesViewModel> filesModelBuilder,
            IAsyncComponentModelBuilder<ComponentModelBase, SidebarViewModel> sidebarModelBuilder,
            IAsyncComponentModelBuilder<ComponentModelBase, ModalViewModel> modalModelBuilder,
            IModelBuilder<SuccessAddProductToBasketViewModel> toastSuccessAddProductToBasket,
            IProductsRepository productsRepository,
            IOutletRepository outletRepository,
            IStringLocalizer<GlobalResources> globalLocalizer,
            IStringLocalizer<ProductResources> productLocalizer,
            IStringLocalizer<InventoryResources> inventoryResources,
            IStringLocalizer<OrderResources> orderResources,
            IMediaService mediaService,
            IBasketService basketService,
            LinkGenerator linkGenerator,
            IMediaItemsRepository mediaItemsRepository,
            IOptions<AppSettings> options,
            IProductsService productsService,
            IProductColorsService productColorsService,
            ILeadTimeRepository leadTimeRepository,
            IDeliveryMessageHelper deliveryMessageHelper,
            IExpectedDeliveryDateService expectedDeliveryDateService,
            IPriceProductFactory priceProductFactory,
            IProductPricingService productPricingService,
            IPriceClientResolver priceClientResolver,
            IApplicableDiscountCodeService applicableDiscountCodeService)
        {
            _filesModelBuilder = filesModelBuilder;
            _productsRepository = productsRepository;
            _globalLocalizer = globalLocalizer;
            _productLocalizer = productLocalizer;
            _outletRepository = outletRepository;
            _mediaService = mediaService;
            _sidebarModelBuilder = sidebarModelBuilder;
            _inventoryResources = inventoryResources;
            _linkGenerator = linkGenerator;
            _basketService = basketService;
            _orderResources = orderResources;
            _modalModelBuilder = modalModelBuilder;
            _toastSuccessAddProductToBasket = toastSuccessAddProductToBasket;
            _mediaItemsRepository = mediaItemsRepository;
            _options = options;
            _productsService = productsService;
            _productColorsService = productColorsService;
            _leadTimeRepository = leadTimeRepository;
            _deliveryMessageHelper = deliveryMessageHelper;
            _expectedDeliveryDateService = expectedDeliveryDateService;
            _priceProductFactory = priceProductFactory;
            _productPricingService = productPricingService;
            _priceClientResolver = priceClientResolver;
            _applicableDiscountCodeService = applicableDiscountCodeService;
        }

        public async Task<ProductDetailViewModel> BuildModelAsync(PriceComponentModel componentModel)
        {
            var viewModel = new ProductDetailViewModel
            {
                ByLabel = _globalLocalizer.GetString("By"),
                DescriptionLabel = _globalLocalizer.GetString("Description"),
                IsAuthenticated = componentModel.IsAuthenticated,
                ProductInformationLabel = _productLocalizer.GetString("ProductInformation"),
                PricesLabel = _globalLocalizer.GetString("Prices"),
                QuantityErrorMessage = _globalLocalizer.GetString("QuantityErrorMessage"),
                SignInToSeePricesLabel = _globalLocalizer.GetString("SignInToSeePrices"),
                SignInUrl = "#",
                UpdateBasketUrl = _linkGenerator.GetPathByAction("Index", "BasketsApi", new { Area = "Orders", culture = CultureInfo.CurrentUICulture.Name }),
                BasketLabel = _globalLocalizer.GetString("BasketLabel"),
                SkuLabel = _productLocalizer.GetString("Sku"),
                InStockLabel = _globalLocalizer.GetString("InStock"),
                InOutletLabel = _globalLocalizer.GetString("InOutlet"),
                BasketId = componentModel.BasketId,
                AddedProduct = _orderResources.GetString("AddedProduct"),
                Sidebar = await _sidebarModelBuilder.BuildModelAsync(componentModel),
                Modal = await _modalModelBuilder.BuildModelAsync(componentModel),
                EanLabel = _globalLocalizer.GetString("Ean"),
                OutletTitleLabel = _globalLocalizer.GetString("Discount"),
                ReadMoreText = _globalLocalizer.GetString("ReadMore"),
                ReadLessText = _globalLocalizer.GetString("ReadLess"),
                SeeMoreText = _globalLocalizer.GetString("SeeMoreText"),
                SeeLessText = _globalLocalizer.GetString("SeeLessText"),
                MaxAllowedOrderQuantity = _options.Value.MaxAllowedOrderQuantity,
                MaxAllowedOrderQuantityErrorMessage = _globalLocalizer.GetString("MaxAllowedOrderQuantity"),
                CopiedText = _globalLocalizer.GetString("CopiedText"),
                CopyTextError = _globalLocalizer.GetString("CopyTextError"),
                CopyToClipboardText = _globalLocalizer.GetString("CopyToClipboardText"),
                Visualization3dText = _productLocalizer.GetString("Visualization3d"),
                CloseLabel = _globalLocalizer.GetString("Close"),
                LoadingLabel = _globalLocalizer.GetString("LoadingLabel"),
                Model3dLoadErrorText = _productLocalizer.GetString("Model3dLoadError"),
                GetProductPriceUrl = _linkGenerator.GetPathByAction("GetPrice", "ProductsApi", new { Area = "Products", culture = CultureInfo.CurrentUICulture.Name }),
                MinOrderQuantityErrorMessage = _globalLocalizer.GetString("MinOrderQuantity"),
                IsDiscountCodeEnabled = _options.Value.IsGrulaConfigured
            };

            var product = await _productsRepository.GetProductAsync(componentModel.Id, componentModel.Language, null);

            if (product != null)
            {
                var basket = componentModel.IsAuthenticated && componentModel.BasketId.HasValue
                    ? await _basketService.GetBasketAsync(componentModel.BasketId, componentModel.Token, componentModel.Language)
                    : null;
                var discountCode = await _applicableDiscountCodeService.GetApplicableAsync(componentModel.Token, basket?.DiscountCode);

                if (basket is not null)
                {
                    viewModel.OrderItems = basket.Items;
                    viewModel.DiscountCode = discountCode;
                }

                viewModel.Ean = product.Ean;
                viewModel.ProductId = product.Id;
                viewModel.Title = product.Name;
                viewModel.BrandName = product.BrandName;
                viewModel.BrandUrl = _linkGenerator.GetPathByAction("Index", "Brand", new { Area = "Products", culture = CultureInfo.CurrentUICulture.Name, Id = product.SellerId });
                viewModel.Description = product.Description;
                viewModel.Sku = product.Sku;
                viewModel.Images = product.Images;
                viewModel.IsProductVariant = product.PrimaryProductId.HasValue;
                viewModel.Features = product.ProductAttributes?.Select(x => new ProductFeatureViewModel { Key = x.Name, Value = string.Join(", ", x.Values.OrEmptyIfNull()) });
                viewModel.ToastSuccessAddProductToBasket = _toastSuccessAddProductToBasket.BuildModel();

                var outlet = await _productsRepository.GetProductOutletAsync(componentModel.Id);

                if (outlet is not null && outlet.AvailableQuantity.HasValue && outlet.AvailableQuantity.Value > 0)
                {
                    viewModel.InOutlet = true;
                    viewModel.OutletTitle = outlet.Title;
                    viewModel.AvailableOutletQuantity = outlet.AvailableQuantity;
                    viewModel.ExpectedOutletDelivery = outlet.ExpectedDelivery;
                }

                if (product.PrimaryProductId.HasValue &&
                    _options.Value.IsGrulaConfigured)
                {
                    var price = await _productPricingService.GetPriceAsync(
                        () => _priceProductFactory.CreateAsync(product, isOutletPurchase: false),
                        () => _priceClientResolver.ResolveAsync(null, discountCode, componentModel.Token));

                    if (price is not null)
                    {
                        viewModel.Price = new ProductPriceViewModel
                        {
                            Current = price.CurrentPrice,
                            Currency = price.CurrencyCode,
                        };
                    }

                    var leadTime = await _leadTimeRepository.GetLeadTimesAsync(
                        accessToken: componentModel.Token,
                        skus: [product.Sku]);

                    var leadTimeDays = leadTime?.FirstOrDefault()?.LeadTimeDays ?? 0;
                   
                    viewModel.ExpectedLeadTime = leadTimeDays > 0
                        ? _expectedDeliveryDateService.CalculateExpectedDeliveryDate(leadTimeDays)
                        : null;
                }

                var mediaItems = new List<ProductMediaItemViewModel>();

                if (product.Images.OrEmptyIfNull().Any())
                {
                    var imagesMediaItems = await _mediaItemsRepository.GetMediaItemsAsync(
                        componentModel.Token,
                        componentModel.Language,
                        product.Images,
                        PaginationConstants.DefaultPageIndex,
                        PaginationConstants.DefaultPageSize);

                    foreach (var mediaItemId in product.Images)
                    {
                        var mediaItem = imagesMediaItems.FirstOrDefault(x => x.Id == mediaItemId);

                        if (mediaItem is not null)
                        {
                            var mediaItemViewModel = new ProductMediaItemViewModel
                            {
                                MediaSrc = _mediaService.GetMediaUrl(mediaItemId),
                                MediaAlt = mediaItem.Description,
                                MimeType = mediaItem.MimeType,
                                Sources = new List<SourceViewModel>
                                {
                                    new SourceViewModel { Media = MediaConstants.FullHdMediaQuery, Srcset = _mediaService.GetMediaUrl(mediaItemId, 1366) },
                                    new SourceViewModel { Media = MediaConstants.DesktopMediaQuery, Srcset = _mediaService.GetMediaUrl(mediaItemId, 470) },
                                    new SourceViewModel { Media = MediaConstants.TabletMediaQuery, Srcset = _mediaService.GetMediaUrl(mediaItemId, 342) },
                                    new SourceViewModel { Media = MediaConstants.MobileMediaQuery, Srcset = _mediaService.GetMediaUrl(mediaItemId, 768) }
                                }
                            };

                            mediaItems.Add(mediaItemViewModel);
                        }
                    }
                }

                viewModel.MediaItems = mediaItems;

                var model3DItems = new List<ProductMediaItemViewModel>();

                if (product.Models3D.OrEmptyIfNull().Any())
                {
                    var modelsMediaItems = await _mediaItemsRepository.GetMediaItemsAsync(
                        componentModel.Token,
                        componentModel.Language,
                        product.Models3D,
                        PaginationConstants.DefaultPageIndex,
                        PaginationConstants.DefaultPageSize);

                    foreach (var model3DId in product.Models3D)
                    {
                        var model3D = modelsMediaItems.FirstOrDefault(x => x.Id == model3DId);

                        if (model3D is not null)
                        {
                            var model3DViewModel = new ProductMediaItemViewModel
                            {
                                // The .glb file must reach the browser unchanged; the CDN applies image transformations (q_auto/f_auto) that break it.
                                MediaSrc = _mediaService.GetNonCdnMediaUrl(model3DId),
                                MediaAlt = model3D.Description,
                                MimeType = model3D.MimeType,
                            };

                            model3DItems.Add(model3DViewModel);
                        }
                    }
                }

                viewModel.Models3D = model3DItems;

                var productFiles = await _productsRepository.GetProductFilesAsync(componentModel.Token, componentModel.Language, componentModel.Id, FilesConstants.DefaultPageIndex, FilesConstants.DefaultPageSize, null, $"{nameof(ProductFile.CreatedDate)} desc");

                if (productFiles is not null)
                {
                    var fileComponentModel = new FilesComponentModel
                    {
                        Id = componentModel.Id,
                        IsAuthenticated = componentModel.IsAuthenticated,
                        Language = componentModel.Language,
                        Token = componentModel.Token,
                        SearchApiUrl = _linkGenerator.GetPathByAction("GetFiles", "ProductsApi", new { Area = "Products", culture = CultureInfo.CurrentUICulture.Name }),
                        Files = productFiles.Data.OrEmptyIfNull().Select(x => x.Id)
                    };

                    viewModel.Files = await _filesModelBuilder.BuildModelAsync(fileComponentModel);
                }

                var inventory = await _productsRepository.GetProductStockAsync(componentModel.Id);

                if (inventory is not null && inventory.AvailableQuantity.HasValue && inventory.AvailableQuantity.Value > 0)
                {
                    viewModel.InStock = true;
                    viewModel.AvailableQuantity = inventory.AvailableQuantity;
                    viewModel.ExpectedDelivery = inventory.ExpectedDelivery;
                    viewModel.ExpectedDeliveryLabel = _inventoryResources.GetString("ExpectedDeliveryLabel");
                    viewModel.RestockableInDays = inventory.RestockableInDays;
                    viewModel.RestockableInDaysLabel = _inventoryResources.GetString("RestockableInDaysLabel");
                }

                viewModel.LeadTimeDeliveryMessage = _deliveryMessageHelper.GetDeliveryMessage(componentModel.DeliveryType, viewModel.InStock, viewModel.ExpectedDelivery ?? viewModel.ExpectedOutletDelivery);

                if (product.ProductVariants is not null)
                {
                    var productVariants = await _productsRepository.GetProductsAsync(product.ProductVariants, null, null, componentModel.Language, null, false, PaginationConstants.DefaultPageIndex, PaginationConstants.DefaultPageSize, componentModel.Token, nameof(Product.CreatedDate));

                    if (productVariants != null)
                    {
                        var outletProductVariants = await _outletRepository.GetOutletProductsByProductsIdAsync(componentModel.Token, componentModel.Language, productVariants.Data.Select(x => x.Id));

                        var carouselItems = new List<CarouselGridCarouselItemViewModel>();

                        var prices = await _productPricingService.GetPricesAsync(
                            () => _priceProductFactory.CreateAsync(productVariants.Data, isOutletPurchase: false),
                            () => _priceClientResolver.ResolveAsync(null, discountCode, componentModel.Token));

                        var leadTimes = await _leadTimeRepository.GetLeadTimesAsync(
                           accessToken: componentModel.Token,
                           skus: [.. productVariants.Data.Select(x => x.Sku)]);

                        for (var i = 0; i < productVariants.Data.Count(); i++) 
                        {
                            var productVariant = productVariants.Data.ElementAtOrDefault(i);

                            if (productVariant is null)
                            {
                                continue;
                            }  

                            var carouselItem = new CarouselGridCarouselItemViewModel
                            {
                                Id = productVariant.Id,
                                Title = productVariant.Name,
                                Subtitle = productVariant.Sku,
                                ImageAlt = productVariant.Name,
                                Url = _linkGenerator.GetPathByAction("Index", "Product", new { Area = "Products", culture = CultureInfo.CurrentUICulture.Name, productVariant.Id })
                            };

                            var productVariantPrice = prices.ElementAtOrDefault(i);

                            if (productVariantPrice is not null)
                            {
                                carouselItem.Price = new CarouselGridPriceViewModel
                                {
                                    Current = productVariantPrice.CurrentPrice,
                                    Currency = productVariantPrice.CurrencyCode
                                };
                            }

                            if (productVariant.Images != null && productVariant.Images.Any())
                            {
                                carouselItem.ImageUrl = _mediaService.GetMediaUrl(productVariant.Images.FirstOrDefault(), CarouselGridConstants.CarouselItemImageMaxWidth);
                                carouselItem.Sources = new List<SourceViewModel>
                                {
                                    new SourceViewModel { Media = MediaConstants.FullHdMediaQuery, Srcset = _mediaService.GetMediaUrl(productVariant.Images.FirstOrDefault(), 1366) },
                                    new SourceViewModel { Media = MediaConstants.DesktopMediaQuery, Srcset = _mediaService.GetMediaUrl(productVariant.Images.FirstOrDefault(), 470) },
                                    new SourceViewModel { Media = MediaConstants.TabletMediaQuery, Srcset = _mediaService.GetMediaUrl(productVariant.Images.FirstOrDefault(), 342) },
                                    new SourceViewModel { Media = MediaConstants.MobileMediaQuery, Srcset = _mediaService.GetMediaUrl(productVariant.Images.FirstOrDefault(), 768) },
                                    new SourceViewModel { Media = MediaConstants.FullHdMediaQuery, Srcset = _mediaService.GetMediaUrl(productVariant.Images.FirstOrDefault(), 1366) },
                                    new SourceViewModel { Media = MediaConstants.DesktopMediaQuery, Srcset = _mediaService.GetMediaUrl(productVariant.Images.FirstOrDefault(), 470) },
                                    new SourceViewModel { Media = MediaConstants.TabletMediaQuery, Srcset = _mediaService.GetMediaUrl(productVariant.Images.FirstOrDefault(), 342) },
                                    new SourceViewModel { Media = MediaConstants.MobileMediaQuery, Srcset = _mediaService.GetMediaUrl(productVariant.Images.FirstOrDefault(), 768) }
                                };
                            }

                            var variantLeadTimeDays = leadTimes?.FirstOrDefault(x => x.Sku == productVariant.Sku)?.LeadTimeDays ?? 0;
                            
                            carouselItem.ExpectedLeadTime = variantLeadTimeDays > 0
                                ? _expectedDeliveryDateService.CalculateExpectedDeliveryDate(variantLeadTimeDays)
                                : null;
                            
                            carouselItems.Add(carouselItem);
                        }

                        viewModel.ProductVariants = new List<CarouselGridItemViewModel>
                        {
                            new CarouselGridItemViewModel
                            {
                                Id = product.Id,
                                Title = _productLocalizer.GetString("ProductVariants"),
                                CarouselItems = carouselItems
                            }
                        };
                    }
                }

            }

            return viewModel;
        }
    }
}
