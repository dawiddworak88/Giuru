using Foundation.ApiExtensions.Definitions;
using Foundation.Extensions.Controllers;
using Foundation.Extensions.ModelBuilders;
using Foundation.PageContent.ComponentModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Seller.Web.Areas.Clients.ViewModels;
using Seller.Web.Shared.Configurations;
using System.Globalization;
using System.Threading.Tasks;

namespace Seller.Web.Areas.Clients.Controllers
{
    // The Price Preview exists only while Grula is configured, so the page answers 404 without it.
    [Area("Clients")]
    public class PricePreviewController : BaseController
    {
        private readonly IAsyncComponentModelBuilder<ComponentModelBase, PricePreviewPageViewModel> _pricePreviewPageModelBuilder;
        private readonly IOptions<AppSettings> _options;

        public PricePreviewController(
            IAsyncComponentModelBuilder<ComponentModelBase, PricePreviewPageViewModel> pricePreviewPageModelBuilder,
            IOptions<AppSettings> options)
        {
            _pricePreviewPageModelBuilder = pricePreviewPageModelBuilder;
            _options = options;
        }

        public async Task<IActionResult> Index()
        {
            if (!_options.Value.IsGrulaConfigured)
            {
                return NotFound();
            }

            var componentModel = new ComponentModelBase
            {
                Language = CultureInfo.CurrentUICulture.Name,
                Name = User.Identity.Name,
                IsAuthenticated = User.Identity.IsAuthenticated,
                Token = await HttpContext.GetTokenAsync(ApiExtensionsConstants.TokenName)
            };

            var viewModel = await _pricePreviewPageModelBuilder.BuildModelAsync(componentModel);

            return View(viewModel);
        }
    }
}
