using Foundation.GenericRepository.Paginations;
using System.Collections.Generic;

namespace Seller.Web.Areas.Clients.ApiResponseModels
{
    public class PricePreviewResponseModel
    {
        public bool PricesHidden { get; set; }
        public PagedResults<IEnumerable<PricePreviewItemResponseModel>> PagedItems { get; set; }
    }
}
