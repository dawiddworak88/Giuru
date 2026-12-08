using Seller.Web.Areas.Clients.ApiResponseModels;
using System;
using System.Threading.Tasks;

namespace Seller.Web.Areas.Clients.Services.PricePreview
{
    public interface IPricePreviewService
    {
        Task<PricePreviewResponseModel> GetAsync(
            string token,
            string language,
            Guid? organisationId,
            Guid clientId,
            string searchTerm,
            Guid? categoryId,
            bool isOutlet,
            DateOnly? pricingDate,
            int pageIndex,
            int itemsPerPage);
    }
}
