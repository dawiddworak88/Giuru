using Foundation.Extensions.ModelBuilders;
using Foundation.GenericRepository.Definitions;
using Foundation.Localization;
using Foundation.PageContent.ComponentModels;
using Foundation.PageContent.Components.ListItems.ViewModels;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Localization;
using Seller.Web.Areas.Clients.ViewModels;
using Seller.Web.Areas.Products.DomainModels;
using Seller.Web.Areas.Products.Repositories;
using Seller.Web.Shared.Repositories.Clients;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace Seller.Web.Areas.Clients.ModelBuilders
{
    public class PricePreviewModelBuilder : IAsyncComponentModelBuilder<ComponentModelBase, PricePreviewViewModel>
    {
        private readonly IStringLocalizer<GlobalResources> _globalLocalizer;
        private readonly IStringLocalizer<ClientResources> _clientLocalizer;
        private readonly IClientsRepository _clientsRepository;
        private readonly ICategoriesRepository _categoriesRepository;
        private readonly LinkGenerator _linkGenerator;

        public PricePreviewModelBuilder(
            IStringLocalizer<GlobalResources> globalLocalizer,
            IStringLocalizer<ClientResources> clientLocalizer,
            IClientsRepository clientsRepository,
            ICategoriesRepository categoriesRepository,
            LinkGenerator linkGenerator)
        {
            _globalLocalizer = globalLocalizer;
            _clientLocalizer = clientLocalizer;
            _clientsRepository = clientsRepository;
            _categoriesRepository = categoriesRepository;
            _linkGenerator = linkGenerator;
        }

        public async Task<PricePreviewViewModel> BuildModelAsync(ComponentModelBase componentModel)
        {
            var viewModel = new PricePreviewViewModel
            {
                Title = _clientLocalizer.GetString("PricePreview"),
                SearchApiUrl = _linkGenerator.GetPathByAction("Get", "PricePreviewApi", new { Area = "Clients", culture = CultureInfo.CurrentUICulture.Name }),
                DefaultItemsPerPage = Constants.DefaultItemsPerPage,
                ClientLabel = _globalLocalizer.GetString("Client"),
                SelectClientLabel = _clientLocalizer.GetString("SelectClient"),
                SearchLabel = _globalLocalizer.GetString("Search"),
                PriceTypeLabel = _clientLocalizer.GetString("PriceType"),
                RegularLabel = _clientLocalizer.GetString("Regular"),
                OutletLabel = _globalLocalizer.GetString("Outlet"),
                PricingDateLabel = _clientLocalizer.GetString("PricingDate"),
                PricingDateHelperText = _clientLocalizer.GetString("PricingDateHelperText"),
                CategoryLabel = _globalLocalizer.GetString("Category"),
                AllCategoriesLabel = _clientLocalizer.GetString("AllCategories"),
                ImageLabel = _clientLocalizer.GetString("Image"),
                NameLabel = _globalLocalizer.GetString("Name"),
                SkuLabel = _globalLocalizer.GetString("Sku"),
                PriceLabel = _globalLocalizer.GetString("Price"),
                NoPriceLabel = _clientLocalizer.GetString("NoPrice"),
                SelectClientToPreviewPricesLabel = _clientLocalizer.GetString("SelectClientToPreviewPrices"),
                PricesHiddenForClientLabel = _clientLocalizer.GetString("PricesHiddenForClient"),
                NoResultsLabel = _globalLocalizer.GetString("NoResultsLabel"),
                RowsPerPageLabel = _globalLocalizer.GetString("RowsPerPage"),
                DisplayedRowsLabel = _globalLocalizer.GetString("DisplayedRows"),
                GeneralErrorMessage = _globalLocalizer.GetString("AnErrorOccurred")
            };

            // Disabled Clients are not offered, the same as on the order form.
            var clients = await _clientsRepository.GetAllClientsAsync(componentModel.Token, componentModel.Language);

            if (clients is not null)
            {
                viewModel.Clients = clients
                    .Where(x => !x.IsDisabled)
                    .OrderBy(x => x.Name)
                    .Select(x => new ListItemViewModel { Id = x.Id, Name = x.Name })
                    .ToList();
            }

            // Leaf categories only, the same list the product form offers: a product belongs to exactly one of them.
            var categories = await _categoriesRepository.GetAllCategoriesAsync(
                componentModel.Token, componentModel.Language, true, nameof(Category.Level));

            if (categories is not null)
            {
                viewModel.Categories = categories
                    .OrderBy(x => x.Level)
                    .ThenBy(x => x.Name)
                    .Select(x => new ListItemViewModel { Id = x.Id, Name = x.Name })
                    .ToList();
            }

            return viewModel;
        }
    }
}
