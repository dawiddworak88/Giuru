using Foundation.Account.Definitions;
using Foundation.ApiExtensions.Controllers;
using Foundation.ApiExtensions.Definitions;
using Foundation.Extensions.Helpers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Seller.Web.Areas.Clients.Services.PricePreview;
using Seller.Web.Shared.Configurations;
using System;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Security.Claims;
using System.Threading.Tasks;

namespace Seller.Web.Areas.Clients.ApiControllers
{
    // The Price Preview exists only while Grula is configured, so it answers 404 without it.
    [Area("Clients")]
    public class PricePreviewApiController : BaseApiController
    {
        private readonly IPricePreviewService _pricePreviewService;
        private readonly IOptions<AppSettings> _options;

        public PricePreviewApiController(
            IPricePreviewService pricePreviewService,
            IOptions<AppSettings> options)
        {
            _pricePreviewService = pricePreviewService;
            _options = options;
        }

        [HttpGet]
        public async Task<IActionResult> Get(
            Guid? clientId,
            string searchTerm,
            Guid? categoryId,
            bool isOutlet,
            DateOnly? pricingDate,
            int pageIndex,
            int itemsPerPage)
        {
            if (!_options.Value.IsGrulaConfigured)
            {
                return StatusCode((int)HttpStatusCode.NotFound);
            }

            // Without the ModelState check an unreadable pricing date would bind to null and price for now.
            if (!clientId.HasValue || !ModelState.IsValid)
            {
                return StatusCode((int)HttpStatusCode.BadRequest);
            }

            var pricePreview = await _pricePreviewService.GetAsync(
                await HttpContext.GetTokenAsync(ApiExtensionsConstants.TokenName),
                CultureInfo.CurrentUICulture.Name,
                GuidHelper.ParseNullable((User.Identity as ClaimsIdentity).Claims.FirstOrDefault(x => x.Type == AccountConstants.Claims.OrganisationIdClaim)?.Value),
                clientId.Value,
                searchTerm,
                categoryId,
                isOutlet,
                pricingDate,
                pageIndex,
                itemsPerPage);

            return StatusCode((int)HttpStatusCode.OK, pricePreview);
        }
    }
}
